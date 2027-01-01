using Copycat;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.Json;

partial class Tests {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Shell {public IntPtr hwnd;public uint op;public string from,to;public ushort flags;public bool aborted;public IntPtr maps;public string? title;}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHFileOperationW(ref Shell op);
    static void Assert(bool test,string msg){if(!test)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
    static Report Run(Request q,string expected="완료"){
        var t=new Transfer(q);t.Run();var r=t.Snapshot();
        if(r.State!=expected)throw new Exception(JsonSerializer.Serialize(r));
        return r;
    }
    static byte[] Digest(string path){using var stream=File.OpenRead(path);return SHA256.HashData(stream);}
    static void Fill(string path,int mb){
        using var f=File.Create(path);var buffer=new byte[1048576];
        for(int i=0;i<mb;i++){Random.Shared.NextBytes(buffer);f.Write(buffer);}
    }
    static void Compare(string input,string output){
        var files=Directory.GetFiles(input,"*",SearchOption.AllDirectories);
        Assert(files.Length==Directory.GetFiles(output,"*",SearchOption.AllDirectories).Length&&files.AsParallel().All(f=>Digest(f).SequenceEqual(Digest(Path.Combine(output,Path.GetRelativePath(input,f))))),"SHA-256 x "+files.Length);
    }
    static void Bench(string dir,string target,int loops){
        foreach(var n in Enumerable.Range(0,loops)){
            foreach(bool shell in n%2==0?new[]{true,false}:new[]{false,true}){
                var dest=Path.Combine(target,Path.GetFileName(dir));
                var sw=Stopwatch.StartNew();
                if(shell){
                    var op=new Shell{op=2,from=dir+"\0\0",to=target+"\0\0",flags=0x614};
                    if(SHFileOperationW(ref op)!=0||op.aborted)throw new Exception("shell");
                }else Run(new([dir],target,false));
                sw.Stop();Console.WriteLine($"{Path.GetFileName(dir)} {(shell?"Shell":"Copycat")} {sw.Elapsed.TotalMilliseconds:F1} ms");
                Compare(dir,dest); Directory.Delete(dest,true); Thread.Sleep(1200);
            }
        }
    }
    [STAThread] static void Main(string[] args){
        string token="CopycatTest-"+Guid.NewGuid().ToString("N");
        string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),token)).FullName;
        string Dir(string name)=>Directory.CreateDirectory(Path.Combine(root,name)).FullName;
        List<string> others=[];
        try{
            TestJunctions(root);TestDeletion(root);TestRobocopy(root);TestUndo(root,args.FirstOrDefault(x=>x.EndsWith(@":\")));if(args.Contains("probe")){Probe.Run(root);return;} string src=Dir("자료"),dst=Dir("목적지");
            string file=src+@"\테스트.txt",dest=dst+@"\테스트.txt";
            File.WriteAllText(file,"원본");
            File.WriteAllText(dest,"대상");
            Run(new([file],dst,false));Assert(File.ReadAllText(dst+@"\테스트 (2).txt")=="원본","keep");
            Run(new([file],dst,true,"skip"),"일부 건너뜀");Assert(File.ReadAllText(dest)=="대상"&&File.Exists(file),"skip move");
            var replace=new Transfer(new([file],dst,false,"replace",true));replace.Run();Assert(File.ReadAllText(dest)=="원본","replace + verify");replace.Journal!.Run();
            Run(new([src],src,false),"오류");Run(new([file],src,true),"오류");Assert(File.Exists(file),"self + nested");
            File.WriteAllBytes(src+"/zero",[]);Dir(@"자료\빈 폴더");
            Run(new([src],dst,false,"keep",true));Compare(src,dst+@"\자료");Assert(Directory.Exists(dst+@"\자료\빈 폴더"),"empty dir");
            using(var handle=File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                Run(new([file],dst,true,"replace"),"오류");Assert(File.Exists(file)&&File.Exists(dest),"locked move");
            }
            Run(new([src],dst,true));Assert(Directory.Exists(dst+@"\자료 (2)")&&!Directory.Exists(src),"same disk move");
            var big=Dir("big");string large=big+@"\raw.bin";Fill(large,16);
            var x=new Transfer(new([large],dst,false,"keep",false,"auto",2));var job=Task.Run(x.Run);
            SpinWait.SpinUntil(()=>x.Snapshot().Bytes>0||job.IsCompleted,5000);
            x.Pause(true);Thread.Sleep(150);long b=x.Snapshot().Bytes;Thread.Sleep(300);
            Assert(x.Snapshot().Paused&&x.Snapshot().Bytes==b,"pause");
            x.Pause(false);Thread.Sleep(600);x.Cancel();job.Wait();
            Assert(x.Snapshot().State=="취소됨"&&File.Exists(large)&&!File.Exists(dst+@"\raw.bin")&&!Directory.GetFiles(dst,"*.part").Any(),"resume cancel clean");
            foreach(string volume in args.Where(s=>s.EndsWith(@":\"))){
                Console.WriteLine(Device.Read(volume));
                var target=Directory.CreateDirectory(Path.Combine(volume,token)).FullName;others.Add(target);
                var sample=Dir("USB-"+volume[0]);Fill(sample+"/sample.bin",32);File.WriteAllText(sample+"/한글.txt","Copycat");File.WriteAllBytes(sample+"/zero",[]);
                var expected=Digest(sample+"/sample.bin");
                string outside=Path.Combine(target,Path.GetFileName(sample));
                var rep=Run(new([sample],target,true));Console.WriteLine(JsonSerializer.Serialize(rep));
                Assert(!Directory.Exists(sample)&&Digest(outside+"/sample.bin").SequenceEqual(expected),"external outbound "+volume);
                Run(new([outside],root,true));Assert(!Directory.Exists(outside)&&Digest(sample+"/sample.bin").SequenceEqual(expected)&&File.ReadAllText(sample+"/한글.txt")=="Copycat"&&File.Exists(sample+"/zero"),"return "+volume);
            }
            if(args.Contains("large")){Fill(large,512);Bench(big,dst,5);
            Run(new([large],dst,false,"keep",true,"max"));Assert(Digest(large).SequenceEqual(Digest(Path.Combine(dst,"raw.bin"))),"segmented SHA-256");}
            if(args.Contains("bench")){
                var small=Dir("small");Parallel.For(0,3000,i=>{var a=new byte[8192];Random.Shared.NextBytes(a);File.WriteAllBytes(small+"/"+i+".dat",a);});
                Fill(large,512);
                Bench(small,dst,3);Bench(big,dst,3);
            }
        }finally{
            foreach(string path in others.Append(root))if(Path.GetFileName(path)==token&&Directory.Exists(path))Directory.Delete(path,true);
        }
    }
}
