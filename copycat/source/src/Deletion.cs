using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static Copycat.Paths;

namespace Copycat;

sealed record RemovalError(string Name,string Reason);
sealed record RemovalResult(string[] Removed,RemovalError[] Errors,int Remaining);
sealed class Deletion {
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoNative {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
        public uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,nint security,uint disposition,uint flags,nint template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileInfoNative info);
    internal readonly record struct Fingerprint(uint Volume,uint High,uint Low,long Created,long Written,long Size,bool Folder);
    sealed record Selected(string Path,Fingerprint Id);
    public string Ticket {get;}=Guid.NewGuid().ToString("N");
    public string Parent {get;}
    public bool Permanent {get;}
    readonly Selected[] items;
    public UndoBatch Journal {get;}
    readonly HashSet<string> selected=new(Names);
    static long Time(System.Runtime.InteropServices.ComTypes.FILETIME time)=>((long)time.dwHighDateTime<<32)|(uint)time.dwLowDateTime;
    internal static Fingerprint Inspect(string path){
        // Do not follow a link substituted for a selected item while confirming.
        using var file=CreateFileW(Native(path),0x80,7,0,3,0x02200000,0);
        if(file.IsInvalid||!GetFileInformationByHandle(file,out var info))
            throw new IOException("항목이 없어졌거나 접근할 수 없습니다.");
        var flags=(FileAttributes)info.Attributes;
        if((flags&(FileAttributes.System|FileAttributes.ReparsePoint))!=0)
            throw new IOException("시스템 항목이나 연결 항목은 삭제할 수 없습니다.");
        return new(info.Volume,info.IndexHigh,info.IndexLow,Time(info.Created),Time(info.Written),
            ((long)info.SizeHigh<<32)|info.SizeLow,flags.HasFlag(FileAttributes.Directory));
    }
    static readonly string[] protectedFolders=[
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppContext.BaseDirectory.TrimEnd('\\'),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Kixha","Copycat")
    ];
    public Deletion(string parent,string[] paths,bool permanent){
        if(paths.Length==0)throw new IOException("삭제할 항목을 선택하세요.");
        Parent=Full(parent);Permanent=permanent;
        Check(Parent);
        if(!permanent&&(Parent.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(Parent)!).DriveType!=DriveType.Fixed))
            throw new IOException("이 위치는 휴지통 삭제를 지원하지 않습니다.");
        var list=new List<Selected>();
        foreach(var raw in paths){
            string path=Full(raw);
            if(!string.Equals(raw,path,StringComparison.Ordinal)||!Names.Equals(Path.GetDirectoryName(path),Parent)||
               path.EndsWith(' ')||path.EndsWith('.')||Path.GetFileName(path).IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new IOException("현재 폴더의 항목만 삭제할 수 있습니다.");
            if(protectedFolders.Any(p=>p.Length>0&&Inside(p,path))||
               path.Split('\\').Any(n=>Names.Equals(n,"$Recycle.Bin")))
                throw new IOException("보호된 폴더는 삭제할 수 없습니다.");
            if(!selected.Add(path))throw new IOException("중복된 경로가 있습니다.");
            try{list.Add(new(path,Inspect(path)));}
            catch(IOException e){throw new IOException(Path.GetFileName(path)+" · "+e.Message,e);}
        }
        items=list.ToArray();
        Journal=new(permanent?"영구 삭제":"삭제",Path.GetFileName(items[0].Path)+(items.Length>1?$" 외 {items.Length-1}개":""));
    }
    // Test the top-level child only. An ancestor of this folder is also busy.
    public bool Intersects(string path){
        path=Full(path);
        if(Inside(Parent,path))return true;
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p))
            if(selected.Contains(p))return true;
        return false;
    }
    // Keep ancestors open without FILE_SHARE_DELETE during traversal. A
    // junction is removed as a directory entry, never enumerated as a tree.
    static void DeleteFolder(string root){
        var stack=new Stack<(string Path,bool Finish)>();
        var guards=new Stack<SafeFileHandle>();
        stack.Push((root,false));
        try{
            while(stack.TryPop(out var frame)){
                if(frame.Finish){
                    guards.Pop().Dispose();
                    Directory.Delete(frame.Path,false);
                    continue;
                }
                if(!Inside(frame.Path,root))throw new IOException("폴더 밖의 경로입니다.");
                var handle=CreateFileW(Native(frame.Path),0x80,3,0,3,0x02200000,0);
                guards.Push(handle);
                if(handle.IsInvalid||!GetFileInformationByHandle(handle,out var info)||
                   ((FileAttributes)info.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("삭제 중 폴더를 열 수 없거나 폴더가 변경되었습니다.");
                stack.Push((frame.Path,true));
                foreach(var child in new DirectoryInfo(frame.Path).EnumerateFileSystemInfos()){
                    if(!Names.Equals(Path.GetDirectoryName(child.FullName),frame.Path))
                        throw new IOException("폴더 밖의 경로입니다.");
                    var attributes=child.Attributes;
                    if(!attributes.HasFlag(FileAttributes.Directory))File.Delete(child.FullName);
                    else if(attributes.HasFlag(FileAttributes.ReparsePoint))Directory.Delete(child.FullName,false);
                    else stack.Push((child.FullName,false));
                }
            }
        }finally{while(guards.TryPop(out var handle))handle.Dispose();}
    }
    public RemovalResult Execute(CancellationToken token,Action<int,int> progress){
        var removed=new List<string>();
        var errors=new List<RemovalError>();
        RecycleBin? bin=null;
        try{
            if(!Permanent)bin=new RecycleBin(Parent);
            int done=0;
            foreach(var item in items){
                if(token.IsCancellationRequested)break;
                try{
                    Check(Parent);
                    if(Inspect(item.Path)!=item.Id)
                        throw new IOException("확인 중 항목이 변경되었습니다. 다시 선택하세요.");
                    if(!Permanent){
                        Journal.Recycled(item.Path,bin!.Send(item.Path));
                    }else if(item.Id.Folder){
                        DeleteFolder(item.Path);
                    }else File.Delete(item.Path);
                    if(Permanent)Journal.Block("Shift+Delete로 영구 삭제한 항목은 복원할 수 없습니다.");
                    removed.Add(item.Path);
                }catch(Exception e) when(e is IOException or UnauthorizedAccessException or COMException){
                    string reason=e is COMException?("휴지통 이동 실패 (0x"+e.HResult.ToString("X8")+")"):Describe(e);
                    if(Permanent&&item.Id.Folder)reason+=" 일부 하위 항목은 이미 삭제됐을 수 있습니다.";
                    errors.Add(new(Path.GetFileName(item.Path),reason));
                }
                progress(++done,items.Length);
            }
        }finally{bin?.Dispose();}
        return new(removed.ToArray(),errors.ToArray(),items.Length-removed.Count-errors.Count);
    }
}
