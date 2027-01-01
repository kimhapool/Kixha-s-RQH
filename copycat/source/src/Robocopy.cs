using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static Copycat.Paths;

namespace Copycat;
sealed partial class Transfer {
    [StructLayout(LayoutKind.Sequential)]
    struct Counters {public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;}
    [DllImport("kernel32.dll")]
    static extern bool GetProcessIoCounters(IntPtr process,out Counters counters);
    static readonly string robocopy=Path.Combine(Environment.SystemDirectory,"robocopy.exe");
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateHardLinkW(string link,string file,nint security);
    bool PreferRobocopy=>Input.Mode is "robo" or "robo32";
    bool usbTarget,removable,canLink;
    int roboThreads;
    long pendingBytes;
    string devices="";
    static bool CanStage(Entry e){
        string n=Path.GetFileName(e.Src);
        return !e.Rename&&n.Length>0&&!n.EndsWith('.')&&!n.EndsWith(' ')&&
            n.IndexOfAny(Path.GetInvalidFileNameChars())<0;
    }
    // Only pass literal files that were included in the transfer plan. Never
    // give a partial selection recursive, mirror, deletion or move flags.
    void RunBatches(){
        if(roboThreads==0||plan.Count==0||!File.Exists(robocopy))return;
        var processed=new HashSet<Entry>();
        int configured=workers;
        bool fallback=false;
        foreach(var group in plan.Where(CanStage).GroupBy(e=>(Source:Path.GetDirectoryName(e.Src)!,Target:Path.GetDirectoryName(e.Dst)!))){
            Checkpoint();
            var items=group.ToArray();
            // Process startup and one rename per tiny file can cost more
            // than copying it directly. Avoid spawning one child per leaf.
            long groupBytes=items.Sum(e=>e.Size);
            bool smallSelection=PreferRobocopy&&plan.Count<=16;
            if(items.Length<8&&plan.Count!=items.Length&&!smallSelection&&groupBytes<(64L<<20))continue;
            if(!PreferRobocopy&&!(usbTarget&&items.Length>=8&&groupBytes>=(16L<<20))&&
                (groupBytes<(64L<<20)||groupBytes/items.Length<(8L<<20)))continue;
            int capacity=31000-group.Key.Source.Length-group.Key.Target.Length;
            if(capacity<512)continue;
            for(int i=0;i<items.Length;){
                int start=i,left=capacity;
                while(i<items.Length&&i-start<2048&&(left-=Path.GetFileName(items[i].Src).Length+3)>0)i++;
                if(i==start){i++;continue;}
                var batch=items[start..i];
                try{
                    workers=Math.Min(roboThreads,batch.Length);
                    route=devices+" · Robocopy /MT:"+roboThreads;
                    current=Path.GetFileName(batch[0].Src);
                    if(!StageBatch(group.Key.Source,group.Key.Target,batch)){
                        fallback=true;
                        break;
                    }
                    foreach(var e in batch)processed.Add(e);
                }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or Win32Exception){
                    fallback=true;
                    break;
                }finally{Interlocked.Exchange(ref pendingBytes,0);}
            }
            if(fallback)break;
        }
        plan.RemoveAll(processed.Contains);
        if(plan.Count!=0){
            workers=Math.Min(configured,plan.Count);
            maximum=Math.Min(maximum,plan.Count);
            if(fallback)route=devices+" · Windows 대체 복사";
            else if(processed.Count>0)route=devices+" · Robocopy + Windows";
        }
    }
    // When the user selected a new folder, preserve its layout in one
    // Robocopy job. Only publish the tree after full manifest reconciliation.
    readonly record struct Tree(int Start,int Count,int Folder,int Folders,long Size);
    readonly List<Tree> trees=[];
    void RunTrees(){
        if(roboThreads==0||trees.Count==0||!File.Exists(robocopy))return;
        var published=new HashSet<string>(Names);
        foreach(var tree in trees){
            Checkpoint();
            var files=plan.GetRange(tree.Start,tree.Count);
            var dirs=folders.GetRange(tree.Folder,tree.Folders);
            if(!TryTree(files,dirs,tree.Size))continue;
            foreach(var f in dirs)published.Add(f.Dest);
            foreach(var e in files)published.Add(e.Dst);
        }
        if(published.Count==0)return;
        folders.RemoveAll(f=>published.Contains(f.Dest));
        plan.RemoveAll(e=>published.Contains(e.Dst));
        if(plan.Count>0){
            maximum=Math.Min(maximum,plan.Count);
            workers=Math.Min(workers,maximum);
            route=devices+" · Robocopy + Windows";
        }
    }
    bool TryTree(List<Entry> plan,List<(string Source,string Dest,DateTime Date,bool Fresh)> folders,long total){
        var folder=folders[0];
        var stage=Path.Combine(Path.GetDirectoryName(folder.Dest)!,".copycat-"+Guid.NewGuid().ToString("N")+".part");
        if(!CreateDirectoryW(Native(stage),0))return false;
        int oldWorkers=workers;
        bool published=false;
        try{
            Check(folder.Source);Check(stage);
            using var pin=CreateFileW(Native(stage),0x80,3,0,3,0x02200000,0);
            if(pin.IsInvalid)return false;
            route=devices+" · Robocopy /MT:"+roboThreads;
            workers=Math.Min(roboThreads,plan.Count);
            current=Path.GetFileName(folder.Source);
            string InStage(string path)=>Names.Equals(folder.Dest,path)?stage:Path.Combine(stage,Path.GetRelativePath(folder.Dest,path));
            var expected=plan.ToDictionary(e=>InStage(e.Dst),Names);
            var dirs=folders.Select(f=>InStage(f.Dest)).ToHashSet(Names);
            if(!RunRobo(folder.Source,stage,null,total,expected))return false;
            current="폴더 및 파일 확인 중";
            var scan=new Stack<string>();scan.Push(stage);
            while(scan.TryPop(out var dir)){
                Checkpoint();
                if(!dirs.Remove(dir))return false;
                foreach(var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
                    if((item.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                    if(item is DirectoryInfo)scan.Push(item.FullName);
                    else if(!expected.Remove(item.FullName,out var e)||((FileInfo)item).Length!=e.Size)return false;
                }
            }
            if(expected.Count!=0||dirs.Count!=0)return false;
            Interlocked.Exchange(ref pendingBytes,total);
            if(Input.Verify){
                current="SHA-256";
                Parallel.ForEach(plan,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(workers,4),CancellationToken=cancel.Token},e=>{
                    Checkpoint();
                    using var original=OpenGuard(e.Src,false);
                    using var copy=File.OpenRead(InStage(e.Dst));
                    if(!Hash(original).SequenceEqual(Hash(copy)))throw new IOException("SHA-256 불일치 · "+Path.GetFileName(e.Src));
                });
            }
            Checkpoint();
            Check(Path.GetDirectoryName(stage)!);
            pin.Dispose();
            Directory.Move(stage,folder.Dest);
            published=true;
            current="실행 취소 기록 중";
            Interlocked.Add(ref bytes,total);
            // Keep folder steps ahead of file steps for bottom-up undo.
            foreach(var f in folders)Journal!.MadeFolder(f.Dest);
            Parallel.ForEach(plan,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(roboThreads,12)},e=>{
                Journal!.Transferred(e.Src,e.Dst,false);
                Interlocked.Increment(ref done);
            });
            return true;
        }catch(Exception ex) when(!published&&(ex is IOException or Win32Exception or UnauthorizedAccessException)){
            if(Exists(folder.Dest))throw;
            return false;
        }finally{
            Interlocked.Exchange(ref pendingBytes,0);
            if(!published){
                workers=oldWorkers;route=devices;
                try{
                    Check(stage);
                    // Delete only files listed in our transfer plan. Never
                    // recursively remove unknown files or follow junctions.
                    foreach(var f in folders.AsEnumerable().Reverse()){
                        string dir=Names.Equals(folder.Dest,f.Dest)?stage:Path.Combine(stage,Path.GetRelativePath(folder.Dest,f.Dest));
                        if(!Directory.Exists(dir))continue;
                        Check(dir);
                        foreach(string file in Directory.EnumerateFiles(dir)){
                            var final=Path.Combine(f.Dest,Path.GetFileName(file));
                            if(reserved.Contains(final))CleanStaged(file);
                        }
                        Directory.Delete(dir,false);
                    }
                }catch(Exception ex){Error(stage,ex);}
            }
        }
    }

    // A stopped process may leave a full-length but incomplete file. Keep
    // only byte-verified members on resume, and let Robocopy skip those.
    long CheckPartialFiles(IEnumerable<KeyValuePair<string,Entry>> files){
        long saved=0;
        string prior=current;
        current="이어서 복사할 항목 확인 중";
        try{
            foreach(var (path,e) in files){
                Checkpoint();
                if(!File.Exists(path))continue;
                Check(path);Check(e.Src);
                bool keep=false;
                if(new FileInfo(path).Length==e.Size){
                    using var original=OpenGuard(e.Src,false);
                    using var partial=File.OpenRead(path);
                    keep=Hash(original).SequenceEqual(Hash(partial));
                }
                if(keep)saved+=e.Size;
                else CleanStaged(path);
            }
            return saved;
        }finally{current=prior;}
    }
    bool RunRobo(string source,string stage,Entry[]? batch,long size,Dictionary<string,Entry>? tree=null){
        const long large=1L<<20;
        IEnumerable<Entry> entries=tree==null?batch!:tree.Values;
        int files=tree?.Count??batch!.Length;
        if(!removable||Input.Mode is "max" or "robo32"||size<(16L<<20))
            return CopyPass(0,size,files,roboThreads,null);

        // Keep large writes sequential on removable flash. Opening several
        // large streams can turn each write into random I/O. Tiny files
        // benefit from concurrent metadata requests and get a separate pass.
        long bigBytes=0;
        int bigFiles=0;
        foreach(var e in entries)if(e.Size>=large){bigFiles++;bigBytes+=e.Size;}
        int smallFiles=files-bigFiles;
        int smallThreads=Math.Min(roboThreads,4);
        const int largeThreads=1;
        if(bigFiles>0&&!CopyPass(0,bigBytes,bigFiles,largeThreads,
                smallFiles>0?"/MIN:1048576":null))return false;
        if(smallFiles>0&&!CopyPass(bigBytes,size-bigBytes,smallFiles,smallThreads,
                bigFiles>0?"/MAX:1048575":null))return false;
        if(bigFiles>0&&smallFiles>0)
            route=devices+" · Robocopy /MT:"+largeThreads+"→"+smallThreads;
        return true;

        bool CopyPass(long before,long length,int items,int threads,string? filter){
            workers=Math.Min(threads,items);
            route=devices+" · Robocopy /MT:"+threads;
            var start=new ProcessStartInfo(robocopy){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            start.ArgumentList.Add(source);
            start.ArgumentList.Add(stage);
            if(batch==null)start.ArgumentList.Add("/E");
            else foreach(var item in batch)start.ArgumentList.Add(Path.GetFileName(item.Src));
            if(filter!=null)start.ArgumentList.Add(filter);

            foreach(string option in new[]{"/MT:"+threads,"/COPY:DAT",batch==null?"/DCOPY:DAT":"/DCOPY:D","/R:0","/W:0","/XJ","/SL",
                    "/IS","/IT","/NJH","/NJS","/NDL","/NFL","/NP"})start.ArgumentList.Add(option);
            int code;
            bool resumed=false;
            long saved=0;
            while(true){
                Checkpoint();
                using var proc=Process.Start(start)??throw new IOException("Robocopy를 시작할 수 없습니다.");
                var output=proc.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
                var errors=proc.StandardError.BaseStream.CopyToAsync(Stream.Null);
                bool restart=false;
                try{
                    while(!proc.WaitForExit(45)){
                        if(cancel.IsCancellationRequested||!gate.IsSet){
                            restart=true;
                            break;
                        }
                        if(GetProcessIoCounters(proc.Handle,out var io))
                            Interlocked.Exchange(ref pendingBytes,before+Math.Min(Math.Max(0,length-1),saved+(long)io.WriteBytes));
                    }
                }finally{
                    if(!proc.HasExited){
                        try{proc.Kill();}catch(InvalidOperationException){}
                        proc.WaitForExit();
                    }
                    try{Task.WaitAll(output,errors);}
                    catch(AggregateException) when(restart){}
                }
                if(!restart){code=proc.ExitCode;break;}
                Checkpoint();
                var partial=tree??batch!.ToDictionary(e=>Path.Combine(stage,Path.GetFileName(e.Src)),Names);
                saved=CheckPartialFiles(partial.Where(p=>filter==null||
                    (before==0?p.Value.Size>=large:p.Value.Size<large)));
                Interlocked.Exchange(ref pendingBytes,before+saved);
                if(!resumed){
                    start.ArgumentList.Remove("/IS");start.ArgumentList.Remove("/IT");
                    start.ArgumentList.Add("/FFT");
                    resumed=true;
                }
            }
            Checkpoint();
            return code==1||resumed&&code==0||filter!=null&&code is 2 or 3;
        }
    }
    bool StageBatch(string source,string target,Entry[] batch){
        Check(source);Check(target);
        string stage=Path.Combine(target,".copycat-"+Guid.NewGuid().ToString("N")+".part");
        if(!CreateDirectoryW(Native(stage),0))return false;
        // Once publication starts, never replay an already committed entry.
        bool publishing=false;
        var outstanding=batch.ToDictionary(e=>Path.GetFileName(e.Src),Names);
        try{
            using var pin=CreateFileW(Native(stage),0x80,3,0,3,0x02200000,0);
            if(pin.IsInvalid)return false;
            Check(stage);
            long size=batch.Sum(e=>e.Size);
            if(!RunRobo(source,stage,batch,size))return false;
            foreach(var f in new DirectoryInfo(stage).EnumerateFiles()){
                if(!outstanding.Remove(f.Name,out var e)||f.Length!=e.Size||
                   (f.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            }
            if(outstanding.Count!=0)return false;
            Check(target);
            publishing=true;
            Interlocked.Exchange(ref pendingBytes,size);
            Parallel.ForEach(batch,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(12,roboThreads)},e=>{
                string tmp=Path.Combine(stage,Path.GetFileName(e.Src));
                bool committed=false;
                try{
                    Checkpoint();
                    if(Input.Verify){
                        using var original=OpenGuard(e.Src,false);
                        using var copy=File.OpenRead(tmp);
                        byte[] a=[],b=[];
                        if(batch.Length==1&&Environment.ProcessorCount>=4)
                            Parallel.Invoke(()=>a=Hash(original),()=>b=Hash(copy));
                        else {a=Hash(original);b=Hash(copy);}
                        if(!a.SequenceEqual(b))throw new IOException("SHA-256 불일치");
                    }
                    Checkpoint();
                    // Publish the independent STAGED COPY on NTFS by adding
                    // its final name, then dropping the temporary name. Never
                    // link to the source or replace an existing directory entry.
                    bool linked=canLink&&!e.Replace&&
                        !File.GetAttributes(tmp).HasFlag(FileAttributes.ReadOnly)&&
                        CreateHardLinkW(Native(e.Dst),Native(tmp),0);
                    if(!linked)Publish(tmp,e);
                    committed=true;
                    Journal!.Transferred(e.Src,e.Dst,false);
                    Interlocked.Increment(ref done);
                    Interlocked.Add(ref bytes,e.Size);
                    if(linked)File.Delete(tmp);
                }catch(OperationCanceledException){}
                catch(Exception ex){Error(e.Src,ex);}
                finally{
                    Interlocked.Add(ref pendingBytes,-e.Size);
                    if(!committed)try{CleanStaged(tmp);}catch(Exception ex){Error(tmp,ex);}
                }
            });
            return true;
        }finally{
            try{
                if(!publishing){
                    Check(stage);
                    foreach(var e in batch)CleanStaged(Path.Combine(stage,Path.GetFileName(e.Src)));
                }
                Directory.Delete(stage,false);
            }catch(Exception ex){Error(stage,ex);}
        }
    }
    static void CleanStaged(string path){
        if(!File.Exists(path))return;
        var flags=File.GetAttributes(path);
        if((flags&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))==FileAttributes.ReadOnly)
            File.SetAttributes(path,flags&~FileAttributes.ReadOnly);
        File.Delete(path);
    }
}
