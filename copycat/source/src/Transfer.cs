using System.Collections.Concurrent;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using static Copycat.Paths;

namespace Copycat;
record Request(string[] Sources,string Target,bool Move,string Conflict="keep",bool Verify=false,string Mode="auto",int Limit=0);
record Omission(string Path,string Reason);
record Report(string Id,string Name,string Target,bool Move,string State,long Total,long Bytes,int Files,int Done,int Skipped,int Failed,string[] Errors,string Current,int Workers,string Route,double Rate,double Elapsed,bool Paused,string Date,bool Checked,Omission[]? Omissions=null);
sealed partial class Transfer(Request request,Func<string,Device>? readDevice=null)
{
    record Entry(string Src,string Dst,long Size,bool Replace,bool Rename);
    readonly List<Entry> plan=[];
    readonly List<Omission> omissions=[];
    void Skip(string path,string reason){
        omissions.Add(new(path,reason));
        skipped++;
    }
    readonly HashSet<string> noStreams=new(Names);
    readonly List<(string Source,string Dest,DateTime Date,bool Fresh)> folders=[];
    readonly HashSet<string> reserved=new(Names);
    readonly ConcurrentQueue<string> errors=new();
    readonly ManualResetEventSlim gate=new(true);
    readonly CancellationTokenSource cancel=new();
    readonly Stopwatch timer=new();
    readonly object sync=new();
    readonly string date=DateTime.Now.ToString("yyyy.MM.dd HH:mm");
    public readonly string Id=Guid.NewGuid().ToString("N");
    public UndoBatch? Journal {get;private set;}
    public readonly Request Input=request;
    volatile string state="대기 중", current="",route="";
    volatile int workers=1;
    int count,done,skipped,failed,maximum=1;
    long bytes,total,lastBytes,limited;
    double lastTime,rate;
    bool verify;
    int lanes;
    bool direct;
    public bool Finished=>state is "완료" or "오류" or "취소됨" or "일부 건너뜀";
    public void Pause(bool pause){
        lock(sync){
            if(Finished||cancel.IsCancellationRequested)return;
            if(pause){gate.Reset();timer.Stop();}
            else {gate.Set(); if(state!="대기 중")timer.Start();}
        }
    }
    public void Cancel(){
        lock(sync){
            cancel.Cancel();gate.Set();
            if(state=="대기 중")state="취소됨";
        }
    }
    void Checkpoint(){
        cancel.Token.ThrowIfCancellationRequested();
        if(!gate.IsSet)gate.Wait(cancel.Token);
    }
    public Report Snapshot(){
        lock(sync){
            double now=timer.Elapsed.TotalSeconds;
            long b=Math.Min(total,Interlocked.Read(ref bytes)+Interlocked.Read(ref pendingBytes));
            if(b<lastBytes){lastBytes=b;lastTime=now;rate=0;}
            if(now-lastTime>=.35){
                double speed=Math.Max(0,b-lastBytes)/(now-lastTime);
                rate=rate==0?speed:rate*.4+speed*.6;
                lastBytes=b;lastTime=now;
            }
            return new(Id,Path.GetFileName(Input.Sources[0])+(Input.Sources.Length>1?$" 외 {Input.Sources.Length-1}개":""),Input.Target,Input.Move,
                state,total,b,count,done,skipped,failed,errors.ToArray(),current,workers,route,Finished?b/Math.Max(.001,now):gate.IsSet?rate:0,now,!gate.IsSet,date,verify,Finished&&skipped>0?omissions.ToArray():null);
        }
    }
    void Error(string path,Exception e){
        if(Interlocked.Increment(ref failed)<=40)errors.Enqueue(path+" · "+Describe(e));
    }
    public void Run(){
        lock(sync){ if(Finished)return;state="분석 중";if(gate.IsSet)timer.Start(); }
        try {
            Journal=new UndoBatch(Input.Move?"이동":"복사",Snapshot().Name,Id);
            Prepare(); Checkpoint(); state=Input.Move?"이동 중":"복사 중";
            RunTrees();
            if(plan.Count>1)plan.Sort((a,b)=>b.Size.CompareTo(a.Size));
            foreach(var f in folders){
                Checkpoint();
                if(f.Fresh){
                    if(!CreateDirectoryW(Native(f.Dest),0))throw new Win32Exception(Marshal.GetLastWin32Error());
                    Journal.MadeFolder(f.Dest);
                }else Check(f.Dest);
            }
            RunBatches();
            if(plan.Count>0)Execute();
            for(int i=folders.Count-1;i>=0;i--){
                Checkpoint(); var f=folders[i];
                try{
                    if(f.Fresh)Directory.SetLastWriteTimeUtc(f.Dest,f.Date);
                    if(Input.Move&&!Directory.EnumerateFileSystemEntries(f.Source).Any()){
                        Directory.Delete(f.Source,false);
                        Journal.RemovedFolder(f.Source);
                    }
                }catch(Exception e){Error(f.Source,e);}
            }
        }
        catch(OperationCanceledException){}
        catch(Exception e){Error(current,e);}
        finally{
            lock(sync){
                timer.Stop();gate.Set();current="";
                state=cancel.IsCancellationRequested?"취소됨":failed>0?"오류":skipped>0?"일부 건너뜀":"완료";
            }
        }
    }
    void Prepare(){
        Checkpoint();
        string target=Full(Input.Target);
        if(!Directory.Exists(target))throw new IOException("대상 폴더를 찾을 수 없습니다.");
        Check(target);
        string[] roots=Input.Sources.Select(Full).Distinct(Names).OrderBy(x=>x.Length).ToArray();
        var names=new HashSet<string>(roots,Names);
        var outputRoots=new HashSet<string>(Names);
        foreach(string original in roots){
            string path=original;
            string? parent=Path.GetDirectoryName(path);
            while(parent!=null){
                if(Names.Equals(parent,target)){outputRoots.Add(path);break;}
                path=parent;parent=Path.GetDirectoryName(parent);
            }
        }
        var drives=new Dictionary<string,Device>(Names);
        var dest=(readDevice??Device.Read)(target);
        bool slow=dest.Slow;
        List<string> top=[];
        var checkedParents=new HashSet<string>(Names);
        var cached=new Dictionary<string,FileSystemInfo>(Names);
        foreach(string src in roots){
            Checkpoint(); current=src;
            if(Path.GetDirectoryName(src)==null)throw new IOException("드라이브 전체는 선택할 수 없습니다.");
            bool nested=false;
            for(string? p=Path.GetDirectoryName(src);p!=null;p=Path.GetDirectoryName(p))if(names.Contains(p)){nested=true;break;}
            if(nested)continue;
            var parent=Path.GetDirectoryName(src)!;
            if(checkedParents.Add(parent))Check(parent);
            if(Inside(target,src))throw new IOException("원본 내부로 전송할 수 없습니다.");
            var root=Path.GetPathRoot(src)!;
            if(!drives.ContainsKey(root))drives[root]=(readDevice??Device.Read)(src);
            if(drives[root].Format is "FAT" or "FAT32" or "exFAT")noStreams.Add(root);
            top.Add(src);
        }
        slow|=drives.Values.Any(d=>d.Slow);
        route=string.Join(" + ",drives.Values.Select(d=>d.Type).Distinct())+" → "+dest.Type;
        // A bulk selection would otherwise repeat parent and file attribute
        // queries for every name. Bound enumeration of unrelated siblings.
        var existing=new HashSet<string>(Names);
        bool listed=false;
        if(top.Count>=64){
            foreach(var group in top.GroupBy(p=>Path.GetDirectoryName(p)!,Names).Where(g=>g.Count()>=64)){
                try{
                    foreach(var item in new DirectoryInfo(group.Key).EnumerateFileSystemInfos().Take(group.Count()*3)){
                        Checkpoint();
                        if(names.Contains(item.FullName))cached[item.FullName]=item;
                    }
                }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            }
            try{
                foreach(var item in Directory.EnumerateFileSystemEntries(target).Take(top.Count*3)){
                    Checkpoint();existing.Add(item);
                }
                listed=existing.Count<top.Count*3;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
        long needed=0;
        foreach(string src in top){
            string output=Path.Combine(target,Path.GetFileName(src));
            if(Names.Equals(src,output)&&(Input.Move||Input.Conflict!="keep"))throw new IOException("원본과 대상이 같습니다.");
            if(!Names.Equals(src,output)&&outputRoots.Contains(output))throw new IOException("대상에 다른 원본이 포함되어 있습니다.");
            bool local=Names.Equals(Path.GetPathRoot(src),dest.Root)&&!dest.Root.StartsWith(@"\\");
            cached.TryGetValue(src,out var metadata);
            int first=plan.Count,dir=folders.Count,priorSkipped=skipped;
            long before=total;
            Scan(src,output,local,dest,ref needed,metadata,listed&&!existing.Contains(output),true);
            if(!Input.Move&&skipped==priorSkipped&&folders.Count>dir&&folders[dir].Fresh&&plan.Count>first&&
               (plan.Count-first>=64||total-before>=(64L<<20)||PreferRobocopy&&top.Count==1))
                trees.Add(new(first,plan.Count-first,dir,folders.Count-dir,total-before));
        }
        if(dest.Free>=0&&needed>dest.Free)throw new IOException($"공간이 부족합니다. 추가 {(needed-dest.Free)/1048576d:N1} MB 필요");
        verify=(Input.Verify||Input.Move)&&plan.Any(e=>!e.Rename);
        count=plan.Count;
        long ram=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        int cores=Environment.ProcessorCount;
        bool big=plan.Count>0&&total/plan.Count>8*1024*1024;
        maximum=Math.Clamp(Math.Min(cores,(int)(ram/(512L<<20))),1,slow?2:big?3:12);
        if(Input.Mode=="quiet")maximum=1;
        if(Input.Mode=="max"&&!slow&&!big)maximum=Math.Min(12,cores);
        maximum=Math.Min(maximum,Math.Max(count,1));
        workers=Input.Mode=="max"?maximum:slow?1:Math.Min(maximum,big?2:12);
        // NVMe 단일 파일은 구간 병렬, USB는 파일 병렬로 처리한다.
        if(count==1&&(Input.Mode=="max"||!drives.ContainsKey(dest.Root))&&!slow&&dest.Type=="NVMe"&&drives.Values.All(d=>d.Type=="NVMe")&&
           Input.Mode!="quiet"&&Input.Limit==0&&cores>=4&&ram>=(4L<<30)&&plan[0].Size>=(128L<<20))
            lanes=cores>=8&&ram>=(8L<<30)?4:2;
        direct=lanes>1&&!Input.Move&&dest.Format=="NTFS"&&!PreferRobocopy&&
            (Input.Mode=="max"||plan[0].Size>=(3L<<30));
        if(direct&&cores>=12&&ram>=(12L<<30))lanes=8;
        devices=route;
        usbTarget=dest.Type=="USB";
        removable=usbTarget&&dest.Removable;
        canLink=dest.Format=="NTFS"&&!dest.Root.StartsWith(@"\\");
        if(usbTarget&&!Input.Move&&Input.Limit==0&&Input.Mode!="quiet"){
            maximum=Math.Clamp(Math.Min(cores,count),1,Input.Mode=="max"?12:8);
            workers=Math.Min(maximum,4);
        }
        if(!Input.Move&&!direct&&Input.Limit==0&&Input.Mode!="quiet"&&count>0){
            int cap=Input.Mode=="max"&&(!slow||usbTarget)?32:usbTarget?(removable?4:8):slow?4:16;
            roboThreads=Input.Mode=="robo32"?32:Math.Clamp(Math.Min(cores,(int)(ram/(512L<<20))),1,cap);
        }
    }
    void Scan(string src,string dst,bool local,Device dest,ref long needed,FileSystemInfo? info=null,bool fresh=false,bool root=false){
        Checkpoint();
        var attr=info?.Attributes??File.GetAttributes(src);
        // 원본 트리의 링크는 열거하거나 대상에 재생성하지 않는다.
        if(attr.HasFlag(FileAttributes.ReparsePoint)){
            if(root)throw new IOException("연결 폴더 및 온라인 전용 항목은 지원하지 않습니다. "+src);
            Skip(src,"연결 또는 재분석 지점");
            return;
        }
        bool dir=attr.HasFlag(FileAttributes.Directory);
        bool exists=!fresh&&Exists(dst),dup=reserved.Contains(dst);
        if(exists||dup){
            if(Input.Conflict=="skip"){Skip(src,"같은 이름");return;}
            if(Input.Conflict=="keep"){dst=Unique(dst,dir,reserved);exists=false;}
            else{
                if(dup||Names.Equals(src,dst)||dir!=Directory.Exists(dst))throw new IOException("이름 충돌 · "+dst);
                Check(dst);
            }
        }
        reserved.Add(dst);
        bool rename=Input.Move&&local;
        if(dir&&(!rename||exists)){
            folders.Add((src,dst,info?.LastWriteTimeUtc??Directory.GetLastWriteTimeUtc(src),!exists));
            foreach(var child in new DirectoryInfo(src).EnumerateFileSystemInfos()){

                Scan(child.FullName,Path.Combine(dst,child.Name),local,dest,ref needed,child,!exists);
            }
        }else{
            long size=dir?0:(info as FileInfo??new FileInfo(src)).Length;
            if(!rename){
                if(dest.Format=="FAT32"&&size>=4294967296L)throw new IOException("FAT32는 파일당 4 GB 미만만 지원합니다. "+src);
                if(attr.HasFlag(FileAttributes.Encrypted))throw new IOException("암호화된 파일은 전송하지 않습니다. "+src);
                needed+=size;total+=size;
            }
            plan.Add(new(src,dst,size,exists,rename));
            count=plan.Count;
        }
    }
    void Execute(){
        int next=-1;
        double sample=timer.Elapsed.TotalSeconds,previous=0;
        long before=0;
        int priorDone=0,direction=1;
        void Tune(){
            if(Input.Mode!="auto"||maximum<=1)return;
            lock(sync){
                double now=timer.Elapsed.TotalSeconds;
                if(now-sample<.75)return;
                long n=Interlocked.Read(ref bytes);
                double throughput=(n-before+65536d*(done-priorDone))/(now-sample);
                if(previous>0&&throughput<previous*.88)direction=-direction;
                if(workers==maximum)direction=-1;
                if(workers==1)direction=1;
                if(previous==0||throughput<previous*.88||throughput>previous*1.04||workers==1)
                    workers=Math.Clamp(workers+direction,1,maximum);
                previous=throughput;sample=now;before=n;priorDone=done;
            }
        }
        var tasks=Enumerable.Range(0,maximum).Select(i=>Task.Run(()=>{
            while(!cancel.IsCancellationRequested&&Volatile.Read(ref next)<plan.Count-1){
                if(i>=workers){Thread.Sleep(35);continue;}
                int index=Interlocked.Increment(ref next);
                if(index>=plan.Count)return;
                var e=plan[index];
                try{
                    Checkpoint();current=Path.GetFileName(e.Src);
                    if(e.Rename){
                        if(Directory.Exists(e.Src))Directory.Move(e.Src,e.Dst);
                        else Publish(e.Src,e);
                        Journal!.Transferred(e.Src,e.Dst,true);
                    }
                    else Copy(e);
                    Interlocked.Increment(ref done);
                }
                catch(OperationCanceledException){return;}
                catch(Exception ex){Error(e.Src,ex);}
                Tune();
            }
        })).ToArray();
        Task.WaitAll(tasks);
    }
    delegate uint Progress(long size,long transferred,long streamSize,long streamBytes,uint stream,uint reason,IntPtr src,IntPtr dst,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CopyFileExW(string source,string dest,Progress progress,IntPtr data,IntPtr cancel,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr FindFirstStreamW(string file,int level,out StreamData data,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool FindNextStreamW(IntPtr handle,out StreamData data);
    [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr handle);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct StreamData { public long Length; [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] public string Name; }
    static bool HasStreams(string path){
        var handle=FindFirstStreamW(Native(path),0,out var data,0);
        if(handle==-1){
            int error=Marshal.GetLastWin32Error();
            if(error is 38 or 1 or 50)return false;
            // exFAT may report ERROR_INVALID_PARAMETER instead of
            // ERROR_NOT_SUPPORTED for FindFirstStreamW. Fail closed on NTFS.
            if(error==87&&!path.StartsWith(@"\\")&&
                new DriveInfo(Path.GetPathRoot(path)!).DriveFormat is "FAT" or "FAT32" or "exFAT")return false;
            throw new Win32Exception(error);
        }
        try{
            do{
                if(data.Name!="::$DATA")return true;
            }while(FindNextStreamW(handle,out data));
            if(Marshal.GetLastWin32Error()!=38)throw new Win32Exception(Marshal.GetLastWin32Error());
            return false;
        }finally{FindClose(handle);}
    }
    byte[] Hash(Stream stream){
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buf=System.Buffers.ArrayPool<byte>.Shared.Rent(256*1024);
        try{
            int len;
            while((len=stream.Read(buf))>0){Checkpoint();hash.AppendData(buf,0,len);}
            return hash.GetHashAndReset();
        }finally{System.Buffers.ArrayPool<byte>.Shared.Return(buf);}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr attr,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,ref byte data,uint length);
    static FileStream OpenGuard(string path,bool move){
        if(!move)return File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var h=CreateFileW(Native(path),0x80010000,1,0,3,0x08000000,0);
        if(h.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
        return new FileStream(h,FileAccess.Read,65536);
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string path,nint security);
    void Publish(string from,Entry e){
        if(!e.Replace||!File.Exists(e.Dst)){File.Move(from,e.Dst,false);return;}
        Check(e.Dst);
        using var bin=new RecycleBin(Path.GetDirectoryName(e.Dst)!);
        byte[] key;
        try{key=bin.Send(e.Dst);}
        catch(Exception ex){throw new IOException("이전 파일을 휴지통에 보관할 수 없어 덮어쓰지 않았습니다.",ex);}
        try{File.Move(from,e.Dst,false);}
        catch{
            try{RecycleBin.Restore(e.Dst,key);}
            catch{
                Journal?.Recycled(e.Dst,key);
                throw new IOException("이전 파일은 휴지통에 보관했습니다. 실행 취소로 복원하세요.");
            }
            throw;
        }
        Journal?.Recycled(e.Dst,key);
    }
    internal static void MoveBack(string from,string original,Deletion.Fingerprint expected){
        if(Names.Equals(Path.GetPathRoot(from),Path.GetPathRoot(original))&&!from.StartsWith(@"\\")){
            File.Move(from,original,false);
            return;
        }
        var t=new Transfer(new Request([from],Path.GetDirectoryName(original)!,true));
        if(Device.Read(from).Format is "FAT" or "FAT32" or "exFAT")t.noStreams.Add(Path.GetPathRoot(from)!);
        t.Copy(new Entry(from,original,expected.Size,false,false),expected);
    }
    internal static void RemoveUnchangedCopy(string source,string path,Deletion.Fingerprint expected){
        Check(source);
        using var original=OpenGuard(source,false);
        bool streams;
        using(var file=OpenGuard(path,true)){
            if(Deletion.Inspect(path)!=expected||original.Length!=file.Length||
                !SHA256.HashData(original).SequenceEqual(SHA256.HashData(file)))
                throw new IOException("원본과 내용이 달라 복사본을 보존했습니다.");
            streams=File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)||HasStreams(path);
            if(!streams){
                byte remove=1;
                if(!SetFileInformationByHandle(file.SafeFileHandle,4,ref remove,1))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        if(streams){
            // Keep read-only copies and alternate data streams recoverable.
            using var bin=new RecycleBin(Path.GetDirectoryName(path)!);
            if(Deletion.Inspect(path)!=expected)throw new IOException("변경된 복사본을 보존했습니다.");
            bin.Send(path);
        }
    }
    // Large independent NVMe transfers can saturate the system write cache.
    // Read through Windows' cache but write aligned ranges directly. Leave
    // other filesystems, USB drives and special streams on the usual paths.
    bool WriteRanges(SafeFileHandle src,Entry e,string tmp,ref bool owned){
        const int chunk=1<<20,alignment=4096;
        const FileOptions noBuffering=(FileOptions)0x20000000;
        long completed=0;
        try{
            using var dst=File.OpenHandle(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,
                FileOptions.Asynchronous|noBuffering,e.Size);
            owned=true;
            RandomAccess.SetLength(dst,e.Size);
            workers=lanes;route=devices+" · 구간 병렬";
            long tail=-chunk;
            Parallel.For(0,lanes,new ParallelOptions{CancellationToken=cancel.Token},i=>{
                byte[] raw=GC.AllocateUninitializedArray<byte>(chunk+alignment,pinned:true);
                long address=Marshal.UnsafeAddrOfPinnedArrayElement(raw,0).ToInt64();
                var buffer=raw.AsSpan((int)(-address&(alignment-1)),chunk);
                while(true){
                    Checkpoint();
                    long pos=Interlocked.Add(ref tail,chunk);
                    if(pos>=e.Size)break;
                    int size=(int)Math.Min(chunk,e.Size-pos),read=0;
                    while(read<size){
                        int n=RandomAccess.Read(src,buffer.Slice(read,size-read),pos+read);
                        if(n==0)throw new EndOfStreamException();
                        read+=n;
                    }
                    int padded=(size+alignment-1)&~(alignment-1);
                    buffer.Slice(size,padded-size).Clear();
                    RandomAccess.Write(dst,buffer[..padded],pos);
                    Interlocked.Add(ref completed,size);
                    Interlocked.Add(ref bytes,size);
                }
            });
            if(RandomAccess.GetLength(dst)!=e.Size)RandomAccess.SetLength(dst,e.Size);
            return true;
        }catch(Exception ex) when(!cancel.IsCancellationRequested&&Unsupported(ex)){
            if(owned){File.Delete(tmp);owned=false;}
            Interlocked.Add(ref bytes,-completed);
            route=devices+" · 버퍼 복사";
            return false;
        }
        static bool Unsupported(Exception e)=>e switch{
            AggregateException a=>a.Flatten().InnerExceptions.All(Unsupported),
            IOException io=>(io.HResult&65535) is 1 or 50 or 87,
            ArgumentException or NotSupportedException=>true,
            _=>false
        };
    }
    void Copy(Entry e,Deletion.Fingerprint? expected=null){
        bool check=Input.Move||Input.Verify;
        // 새 소형 파일은 Windows의 덮어쓰기 금지 복사를 한 번만 호출한다.
        if(!check&&!e.Replace&&Input.Limit==0&&e.Size<=524288){
            File.Copy(e.Src,e.Dst,false);
            Journal?.Transferred(e.Src,e.Dst,false);
            Interlocked.Add(ref bytes,e.Size);
            return;
        }
        string tmp=Path.Combine(Path.GetDirectoryName(e.Dst)!,".copycat-"+Guid.NewGuid().ToString("N")+".part");
        long progress=0;
        uint Callback(long size,long transferred,long a,long b,uint c,uint d,IntPtr f,IntPtr g,IntPtr h){
            try{
                Checkpoint();
                long delta=Math.Min(transferred,e.Size)-progress;
                if(delta>0){
                    progress+=delta;Interlocked.Add(ref bytes,delta);
                    if(Input.Limit>0){
                        double deadline=Interlocked.Add(ref limited,delta)/(1048576d*Input.Limit);
                        while(timer.Elapsed.TotalSeconds<deadline){Checkpoint();Thread.Sleep(10);}
                    }
                }
                return 0;
            }catch{return 1;}
        }
        bool owned=false;
        try{
            using(var guard=check?OpenGuard(e.Src,Input.Move):null){
                if(expected!=null&&Deletion.Inspect(e.Src)!=expected)throw new IOException("이동한 파일이 변경되었습니다.");
                bool streams=(Input.Move||lanes>1)&&!noStreams.Contains(Path.GetPathRoot(e.Src)!)&&HasStreams(e.Src);
                if(Input.Move&&streams)throw new IOException("추가 데이터 스트림이 있어 원본을 보존합니다. 먼저 복사하세요.");
                if(lanes>1&&!streams&&File.GetAttributes(e.Src) is FileAttributes.Normal or FileAttributes.Archive){
                    using var src=File.OpenHandle(e.Src,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,FileOptions.Asynchronous);
                    if(RandomAccess.GetLength(src)!=e.Size)throw new IOException("원본 크기가 변경되었습니다.");
                    if(!direct||!WriteRanges(src,e,tmp,ref owned))
                    using(var dst=File.OpenHandle(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,FileOptions.Asynchronous,e.Size)){
                        owned=true;RandomAccess.SetLength(dst,e.Size);
                        const int chunk=2*1024*1024;
                        workers=lanes;
                        long tail=-chunk;
                        Parallel.For(0,lanes,new ParallelOptions{CancellationToken=cancel.Token},i=>{
                            byte[] buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(chunk);
                            try{
                                while(true){
                                    Checkpoint();long pos=Interlocked.Add(ref tail,chunk);
                                    if(pos>=e.Size)break;
                                    int size=(int)Math.Min(chunk,e.Size-pos),read=0;
                                    while(read<size){
                                        int n=RandomAccess.Read(src,buffer.AsSpan(read,size-read),pos+read);
                                        if(n==0)throw new EndOfStreamException();read+=n;
                                    }
                                    RandomAccess.Write(dst,buffer.AsSpan(0,size),pos);
                                    Interlocked.Add(ref bytes,size);
                                }
                            }finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
                        });
                    }
                    progress=e.Size;
                    File.SetCreationTimeUtc(tmp,File.GetCreationTimeUtc(e.Src));
                    File.SetLastWriteTimeUtc(tmp,File.GetLastWriteTimeUtc(e.Src));
                    File.SetAttributes(tmp,File.GetAttributes(e.Src));
                }else
                if(!CopyFileExW(Native(e.Src),Native(tmp),Callback,0,0,1)){
                    int err=Marshal.GetLastWin32Error();owned=err is not (80 or 183);
                    Checkpoint();throw new Win32Exception(err);
                }
                owned=true;Checkpoint();
                if(new FileInfo(tmp).Length!=e.Size)throw new IOException("파일 크기가 변경되었습니다.");
                Interlocked.Add(ref bytes,e.Size-progress);
                if(check){
                    using var output=File.OpenRead(tmp);
                    byte[] srcHash=[],dstHash=[];
                    if(e.Size>=(8L<<20)&&Environment.ProcessorCount>=4){
                        Parallel.Invoke(()=>srcHash=Hash(guard!),()=>dstHash=Hash(output));
                    }else{srcHash=Hash(guard!);dstHash=Hash(output);}
                    if(!srcHash.SequenceEqual(dstHash))throw new IOException("SHA-256 불일치");
                }
                Checkpoint();Publish(tmp,e);owned=false;
                if(Input.Move){
                    // 검증한 원본 핸들에만 삭제를 예약한다.
                    byte remove=1;
                    if(!SetFileInformationByHandle(guard!.SafeFileHandle,4,ref remove,1)){
                        int error=Marshal.GetLastWin32Error();
                        Journal?.Transferred(e.Src,e.Dst,false);
                        throw new Win32Exception(error);
                    }
                }
                Journal?.Transferred(e.Src,e.Dst,Input.Move);
            }
        }
        finally{
            if(owned&&File.Exists(tmp)){
                File.SetAttributes(tmp,FileAttributes.Normal);File.Delete(tmp);
            }
        }
    }
}
