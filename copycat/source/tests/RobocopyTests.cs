using Copycat;

partial class Tests {
    static void TestRobocopy(string root){
        string src=Directory.CreateDirectory(Path.Combine(root,"원본 및 & (임시)")).FullName;
        string dst=Directory.CreateDirectory(Path.Combine(root,"복사 대상")).FullName;
        string Output(string path)=>Path.Combine(dst,Path.GetFileName(path));
        bool Clean()=>!Directory.EnumerateFileSystemEntries(dst,".copycat-*").Any();
        string sample=Path.Combine(src,"A & B (임시) [1].bin");
        Fill(sample,96);
        var expected=Digest(sample);
        var single=new Transfer(new([sample],dst,false));
        single.Run();
        var report=single.Snapshot();
        Assert(report.Route.Contains("Robocopy /MT:")&&report.State=="완료"&&report.Bytes==report.Total&&Digest(Output(sample)).SequenceEqual(expected),"automatic Robocopy large single file + SHA-256");
        var second=new Transfer(new([sample],dst,false,"keep",true,"robo"));
        second.Run();
        Assert(second.Snapshot().Route.Contains("Robocopy")&&second.Snapshot().Checked&&Directory.GetFiles(dst).Length==2,"forced Robocopy keep + verify");
        second.Journal!.Run();single.Journal!.Run();
        Assert(!Directory.EnumerateFileSystemEntries(dst).Any()&&Digest(sample).SequenceEqual(expected),"undo named copies + no staging");
        string large=Path.Combine(src,"비정렬.bin");
        Fill(large,131);
        File.AppendAllText(large,"unaligned final sector");
        var aligned=new Transfer(new([large],dst,false,"keep",false,"max"));
        aligned.Run();
        Assert(aligned.Snapshot().State=="완료"&&Digest(large).SequenceEqual(Digest(Output(large))),"max mode unaligned final sector");
        Console.WriteLine(aligned.Snapshot().Route);
        File.Delete(Output(large));
        var files=Enumerable.Range(0,80).Select(n=>{
            var path=Path.Combine(src,"문서 "+n+" & !.txt");
            File.WriteAllText(path,n.ToString());return path;
        }).ToArray();
        var group=new Transfer(new(files,dst,false,"keep",false,"robo"));
        group.Run();report=group.Snapshot();
        Assert(report.Route.Contains("Robocopy")&&report.Done==80&&report.State=="완료"&&
            Directory.GetFiles(dst).Length==80&&Clean()&&files.All(f=>File.ReadAllText(f)==File.ReadAllText(Output(f))),"literal Robocopy batch, unselected sibling excluded");
        File.WriteAllText(Output(files[0]),"edit");
        Assert(File.ReadAllText(files[0])=="0","copy independent of source");
        foreach(string file in files)File.Delete(Output(file));
        File.WriteAllText(Output(files[1]),"original");
        var overwrite=new Transfer(new([files[1]],dst,false,"replace",false,"robo"));
        overwrite.Run();
        Assert(overwrite.Snapshot().Route.Contains("Robocopy")&&File.ReadAllText(Output(files[1]))=="1","Robocopy replace");
        overwrite.Journal!.Run();
        Assert(File.ReadAllText(Output(files[1]))=="original","Robocopy undo replacement");
        File.Delete(Output(files[1]));
        var skip=new Transfer(new([files[0]],dst,false,"keep",false,"quiet"));
        skip.Run();
        Assert(!skip.Snapshot().Route.Contains("Robocopy")&&skip.Snapshot().State=="완료","quiet mode");
        File.Delete(Output(files[0]));
        using(var handle=File.Open(files[0],FileMode.Open,FileAccess.Read,FileShare.None)){
            var locked=new Transfer(new([files[0],files[1]],dst,false,"keep",false,"robo"));
            locked.Run();report=locked.Snapshot();
            Assert(report.Failed==1&&report.Done==1&&File.Exists(Output(files[1]))&&!File.Exists(Output(files[0]))&&Clean(),"locked source fallback commits healthy subset and removes partials");
            locked.Journal!.Run();
        }
        var folder=Directory.CreateDirectory(Path.Combine(root,"대량 폴더")).FullName;
        string nested=Directory.CreateDirectory(Path.Combine(folder,"앨범")).FullName;
        Directory.CreateDirectory(Path.Combine(folder,"빈 폴더"));
        for(int i=0;i<145;i++)File.WriteAllText(Path.Combine(i%2==0?folder:nested,i+".txt"),"entry-"+i);
        var tree=new Transfer(new([folder],dst,false,"keep",true));
        tree.Run();report=tree.Snapshot();
        string output=Output(folder);
        Assert(report.Route.Contains("Robocopy")&&report.Checked&&report.Done==145&&report.State=="완료"&&report.Bytes==report.Total,"whole folder /E /MT verified");
        Assert(Directory.Exists(Path.Combine(output,"빈 폴더"))&&File.ReadAllText(Path.Combine(output,"앨범","21.txt"))=="entry-21"&&Clean(),"whole tree layout");
        tree.Journal!.Run();
        Assert(Directory.Exists(nested)&&!Directory.Exists(output)&&Clean(),"whole folder undo");
        var empty=Directory.CreateDirectory(output);
        var keepTree=new Transfer(new([folder],dst,false));keepTree.Run();
        Assert(keepTree.Snapshot().Done==145&&Directory.Exists(output+" (2)")&&!empty.EnumerateFileSystemInfos().Any(),"keep renamed root /MT");
        keepTree.Journal!.Run();
        Assert(!Directory.Exists(output+" (2)")&&Directory.Exists(output),"undo keeps existing root");
        empty.Delete();
        var resumeTree=new Transfer(new([folder],dst,false));
        var running=Task.Run(resumeTree.Run);
        SpinWait.SpinUntil(()=>!Clean()||running.IsCompleted,5000);
        resumeTree.Pause(true);Thread.Sleep(130);
        Assert(resumeTree.Snapshot().Paused&&!Directory.Exists(output),"folder paused before commit");
        resumeTree.Pause(false);running.Wait();
        Assert(resumeTree.Snapshot().Done==145&&Clean()&&File.ReadAllText(Path.Combine(output,"앨범","21.txt"))=="entry-21","resume folder with verified members");
        resumeTree.Journal!.Run();
        var aborted=new Transfer(new([folder],dst,false));
        var abort=Task.Run(aborted.Run);
        SpinWait.SpinUntil(()=>!Clean()||abort.IsCompleted,5000);
        aborted.Cancel();abort.Wait();
        Assert(aborted.Snapshot().State=="취소됨"&&Clean()&&!Directory.Exists(output),"cancel tree before commit");
        string sibling=Directory.CreateDirectory(Path.Combine(root,"둘째 폴더")).FullName;
        for(int j=0;j<80;j++)File.WriteAllText(Path.Combine(sibling,j+".txt"),"copy");
        var multiple=new Transfer(new([sibling,folder,files[0]],dst,false));
        multiple.Run();report=multiple.Snapshot();
        Assert(report.State=="완료"&&report.Done==226&&report.Bytes==report.Total&&report.Route.Contains("Robocopy"),"multiple atomic roots plus loose file");
        multiple.Journal!.Run();
        Assert(!Directory.EnumerateFileSystemEntries(dst).Any(),"undo multiple tree roots");
        Device Media(string path) => path==dst
            ? Device.Read(path) with { Type="USB",Slow=true,Format="exFAT",Removable=true }
            : Device.Read(path);
        string mixed=Directory.CreateDirectory(Path.Combine(root,"이동식 혼합")).FullName;
        var selected=new List<string>();
        foreach(int length in new[]{0,1,1048575,1048576,1048577,4194304,4194304,4194304,4194304}){
            string path=Path.Combine(mixed,"시험 "+selected.Count+".bin");
            byte[] data=new byte[length]; Random.Shared.NextBytes(data);
            File.WriteAllBytes(path,data);selected.Add(path);
        }
        for(int i=0;i<60;i++)File.WriteAllText(Path.Combine(mixed,i+".txt"),"unselected");
        foreach(bool whole in new[]{true,false}){
            var flash=new Transfer(new(whole?[mixed]:selected.ToArray(),dst,false,"keep",true),Media);
            flash.Run();var status=flash.Snapshot();
            string result=whole?Output(mixed):dst;
            int expectedCount=selected.Count+(whole?60:0);
            Assert(status.State=="완료"&&status.Route.Contains("Robocopy /MT:")&&status.Route.IndexOf('→',status.Route.IndexOf("/MT:"))>=0&&
                status.Done==expectedCount&&status.Total==status.Bytes&&Directory.GetFiles(result).Length==expectedCount&&Clean(),
                "removable size split "+(whole?"tree":"selection"));
            Assert(selected.All(f=>Digest(f).SequenceEqual(Digest(Path.Combine(result,Path.GetFileName(f))))),"removable boundary and zero bytes "+whole);
            flash.Journal!.Run();
            Assert(!Directory.EnumerateFileSystemEntries(dst).Any()&&selected.All(File.Exists),"removable undo "+whole);
        }
        var fixed32=new Transfer(new([mixed],dst,false,"keep",true,"robo32"),Media);
        fixed32.Run();
        var result32=fixed32.Snapshot();
        Assert(result32.State=="완료"&&result32.Done==69&&result32.Route.EndsWith("Robocopy /MT:32")&&
            result32.Workers==32&&result32.Bytes==result32.Total&&result32.Checked,"explicit /MT:32 overrides removable split");
        fixed32.Journal!.Run();
        Assert(!Directory.EnumerateFileSystemEntries(dst).Any(),"forced /MT:32 undo");
        var distinct=new Transfer(new([files[2],selected[1]],dst,false,"keep",true,"robo"),Media);
        distinct.Run();
        Assert(distinct.Snapshot().Route.Contains("Robocopy /MT:")&&distinct.Snapshot().Done==2&&
            File.ReadAllText(Output(files[2]))=="2"&&Digest(selected[1]).SequenceEqual(Digest(Output(selected[1]))),"explicit multi-parent selection");
        distinct.Journal!.Run();
        Assert(!Directory.EnumerateFileSystemEntries(dst).Any(),"multi-parent undo");
        var protectedPath=Path.Combine(folder,"0.txt");
        using(var locked=File.Open(protectedPath,FileMode.Open,FileAccess.Read,FileShare.None)){
            var blocked=new Transfer(new([folder],dst,false));blocked.Run();
            var r=blocked.Snapshot();
            Assert(r.Failed==1&&r.Done==144&&Clean()&&!File.Exists(Path.Combine(output,"0.txt")),"tree retry locked file without duplicate publication");
            blocked.Journal!.Run();
        }
        foreach(bool cancel in new[]{true,false}){
            var job=new Transfer(new([sample],dst,false,"keep",false,"robo"));
            var work=Task.Run(job.Run);
            SpinWait.SpinUntil(()=>!Clean()||work.IsCompleted,6000);
            job.Pause(true);
            Thread.Sleep(130);
            Assert(job.Snapshot().Paused&&!File.Exists(Output(sample)),"pause before publication "+cancel);
            if(cancel)job.Cancel();else job.Pause(false);
            if(!work.Wait(30000))throw new Exception("Robocopy timeout");
            Assert(Clean()&&File.Exists(sample)&&(cancel?
                job.Snapshot().State=="취소됨"&&!File.Exists(Output(sample)):
                job.Snapshot().State=="완료"&&Digest(Output(sample)).SequenceEqual(expected)),"Robocopy clean "+(cancel?"cancel":"resume"));
        }
    }
}
