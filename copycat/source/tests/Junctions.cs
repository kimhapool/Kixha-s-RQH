using System.Diagnostics;
using System.Text.Json;
using Copycat;

partial class Tests {
    static void Junction(string link,string target){
        var command=new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true};
        command.Environment["COPYCAT_TEST_LINK"]=link;
        command.Environment["COPYCAT_TEST_TARGET"]=target;
        command.ArgumentList.Add("-NoProfile");
        command.ArgumentList.Add("-NonInteractive");
        command.ArgumentList.Add("-Command");
        command.ArgumentList.Add("New-Item -ItemType Junction -Path $env:COPYCAT_TEST_LINK -Target $env:COPYCAT_TEST_TARGET -ErrorAction Stop | Out-Null");
        using var p=Process.Start(command)!;
        p.WaitForExit();if(p.ExitCode!=0)throw new Exception("Cannot create test junction");
    }

    static void TestJunctions(string root){
        var target=Directory.CreateDirectory(Path.Combine(root,"backup")).FullName;
        var outside=Directory.CreateDirectory(Path.Combine(root,"cache")).FullName;
        var folder=Directory.CreateDirectory(Path.Combine(root,"Codex")).FullName;
        var nested=Directory.CreateDirectory(Path.Combine(folder,"work")).FullName;
        var link=Path.Combine(nested,"node_modules");
        var loop=Path.Combine(nested,"self");
        var dest=Path.Combine(target,"Codex");
        File.WriteAllText(Path.Combine(outside,"external.txt"),"external only");
        File.WriteAllText(Path.Combine(folder,"a.txt"),"A");
        File.WriteAllText(Path.Combine(nested,"z.txt"),"Z");
        Junction(link,outside);Junction(loop,folder);
        try{
            var report=Run(new([folder],target,false,"keep",true),"일부 건너뜀");
            Assert(report.Done==2&&report.Files==2&&report.Failed==0&&report.Skipped==2&&report.Total==report.Bytes,"two junctions skipped, regular files completed");
            Assert(File.ReadAllText(Path.Combine(dest,"a.txt"))=="A"&&File.ReadAllText(Path.Combine(dest,"work","z.txt"))=="Z","files on both sides of link");
            Assert(!Directory.Exists(Path.Combine(dest,"work","node_modules"))&&!Directory.Exists(Path.Combine(dest,"work","self"))&&File.ReadAllText(Path.Combine(outside,"external.txt"))=="external only","no external content or recursive links");
            var restored=JsonSerializer.Deserialize<Report>(JsonSerializer.Serialize(report))!;
            Assert(restored.Omissions!.Select(x=>x.Path).ToHashSet().SetEquals([link,loop]),"complete persisted omission list");
            Run(new([folder],link,false),"오류");
            Assert(!Directory.Exists(Path.Combine(outside,"Codex")),"reject junction destination");
            var merge=Run(new([folder],target,true,"replace"),"일부 건너뜀");
            Assert(merge.Done==2&&merge.Skipped==2&&Directory.Exists(link)&&Directory.Exists(loop)&&File.Exists(Path.Combine(outside,"external.txt")),"move merge retains skipped source links");
        }finally{
            Directory.Delete(loop,false);
            Directory.Delete(link,false);
        }
    }
}
