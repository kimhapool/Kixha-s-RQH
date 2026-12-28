using System.Runtime.InteropServices;
using static Copycat.Paths;

namespace Copycat;

// Private, in-memory journal. Record commits, not the scan's predicted paths.
sealed class UndoBatch(string action,string name,string? transferId=null){
    enum Kind { Copy, Move, CreatedFolder, RemovedFolder, Recycle }
    sealed record Step(Kind Kind,string Path,string? Original=null,Deletion.Fingerprint? Id=null,byte[]? Key=null);
    readonly List<Step> steps=[];
    readonly object gate=new();
    public string Id {get;}=Guid.NewGuid().ToString("N");
    public string Action {get;}=action;
    public string Name {get;}=name;
    public string? TransferId {get;}=transferId;
    public string? Blocked {get;private set;}
    public int Count=>steps.Count;
    public bool Any=>Count>0||Blocked!=null;
    public void Block(string reason){lock(gate)Blocked=reason;}
    public void Recycled(string path,byte[] key){
        lock(gate)steps.Add(new(Kind.Recycle,path,Key:key));
    }
    public void MadeFolder(string path)=>Track(Kind.CreatedFolder,path,null);
    public void RemovedFolder(string path){lock(gate)steps.Add(new(Kind.RemovedFolder,path));}
    public void Transferred(string source,string actual,bool move)=>Track(move?Kind.Move:Kind.Copy,actual,source);
    void Track(Kind kind,string path,string? original){
        try{
            var stamp=Deletion.Inspect(path);
            lock(gate)steps.Add(new(kind,path,original,stamp));
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            Block("전송한 항목의 상태를 확인할 수 없어 실행 취소할 수 없습니다.");
        }
    }
    static void CheckItem(Step s){
        Check(Path.GetDirectoryName(s.Path)!);
        var now=Deletion.Inspect(s.Path);
        var expected=s.Id!.Value;
        if(s.Kind==Kind.CreatedFolder)now=now with {Written=expected.Written,Size=expected.Size};
        if(now!=expected)
            throw new IOException("작업 이후 변경된 항목은 되돌릴 수 없습니다.");
    }
    static void Vacant(string path){
        if(Exists(path))throw new IOException("원래 위치에 같은 이름의 항목이 있습니다.");
    }
    // Check the whole operation before the first reversal. Repeat immediately
    // before acting, since another application can change a path in between.
    void Validate(){
        var restoredFolders=new HashSet<string>(Names);
        var vacated=new HashSet<string>(Names);
        for(int i=steps.Count-1;i>=0;i--){
            var s=steps[i];
            try{
                if(s.Kind is Kind.Recycle or Kind.RemovedFolder){
                    if(!vacated.Contains(s.Path))Vacant(s.Path);
                    string parent=Path.GetDirectoryName(s.Path)!;
                    if(!restoredFolders.Contains(parent))Check(parent);
                    if(s.Kind==Kind.RemovedFolder)restoredFolders.Add(s.Path);
                    else RecycleBin.Validate(s.Key!);
                    continue;
                }
                CheckItem(s);
                vacated.Add(s.Path);
                if(s.Kind==Kind.Move){
                    Vacant(s.Original!);
                    string parent=Path.GetDirectoryName(s.Original!)!;
                    if(!restoredFolders.Contains(parent))Check(parent);
                }
                if(s.Kind==Kind.Copy)Check(s.Original!);
            }catch(Exception e){throw Problem(s,e);}
        }
    }
    static IOException Problem(Step s,Exception ex)=>new(Path.GetFileName(s.Path)+" · "+
        (ex is COMException?"휴지통에서 원래 항목을 확인할 수 없습니다.":Describe(ex)),ex);
    public void Run(Action<int,int>? progress=null){
        if(Blocked!=null)throw new IOException(Blocked);
        Validate();
        int total=Count;
        while(steps.Count>0){
            var s=steps[^1];
            try{
                switch(s.Kind){
                    case Kind.Recycle:
                        RecycleBin.Restore(s.Path,s.Key!);
                        break;
                    case Kind.RemovedFolder:
                        Check(Path.GetDirectoryName(s.Path)!);
                        Vacant(s.Path);
                        Directory.CreateDirectory(s.Path);
                        break;
                    case Kind.CreatedFolder:
                        CheckItem(s);
                        // A folder created by the copy can now contain other work.
                        if(!Directory.EnumerateFileSystemEntries(s.Path).Any())Directory.Delete(s.Path,false);
                        break;
                    case Kind.Copy:
                        CheckItem(s);
                        Transfer.RemoveUnchangedCopy(s.Original!,s.Path,s.Id!.Value);
                        break;
                    case Kind.Move:
                        CheckItem(s);
                        Check(Path.GetDirectoryName(s.Original!)!);
                        Vacant(s.Original!);
                        if(s.Id!.Value.Folder)Directory.Move(s.Path,s.Original!);
                        else Transfer.MoveBack(s.Path,s.Original!,s.Id.Value);
                        break;
                }
                steps.RemoveAt(steps.Count-1);
                progress?.Invoke(total-Count,total);
            }catch(Exception ex){throw Problem(s,ex);}
        }
    }
}

sealed class UndoHistory {
    readonly List<UndoBatch> stack=[];
    public UndoBatch? Latest=>stack.Count==0?null:stack[^1];
    public void Push(UndoBatch batch){
        if(!batch.Any)return;
        stack.Add(batch);
        // Keep the latest large operation intact, bounding older metadata.
        while(stack.Count>1&&(stack.Count>20||stack.Sum(b=>(long)b.Count)>200000))
            stack.RemoveAt(0);
    }
    public void Pop(string id){
        if(Latest?.Id!=id)throw new IOException("최근 작업이 바뀌었습니다.");
        stack.RemoveAt(stack.Count-1);
    }
    public void Clear()=>stack.Clear();
}
