using Copycat;

partial class Tests {
    static void TestUndo(string root,string? second){
        static UndoBatch Send(string[] input,string target,bool move=false,string conflict="keep"){
            var job=new Transfer(new(input,target,move,conflict));job.Run();
            var report=job.Snapshot();
            if(report.Failed!=0)throw new IOException(string.Join(" / ",report.Errors));
            return job.Journal!;
        }
        static bool Denied(UndoBatch batch){
            try{batch.Run();return false;}catch(IOException){return true;}
        }
        static UndoBatch Delete(string file,bool permanent=false){
            var d=new Deletion(Path.GetDirectoryName(file)!,[file],permanent);
            if(d.Execute(default,(_,_)=>{}).Removed.Length!=1)throw new IOException("delete failed");
            return d.Journal;
        }
        string here=Directory.CreateDirectory(Path.Combine(root,"undo")).FullName;
        string dest=Directory.CreateDirectory(Path.Combine(here,"dest")).FullName;
        string file=Path.Combine(here,"test.txt"),other=Path.Combine(dest,"test.txt");
        File.WriteAllText(file,"v1");File.WriteAllText(other,"old");
        var keep=Send([file],dest);
        keep.Run();
        Assert(File.ReadAllText(other)=="old"&&Directory.GetFiles(dest).Length==1,"undo keep unique filename");
        foreach(bool move in new[]{false,true}){
            var b=Send([file],dest,move,"replace");
            Assert(File.ReadAllText(other)=="v1"&&File.Exists(file)!=move,"replace before undo "+move);
            b.Run();
            Assert(File.ReadAllText(file)=="v1"&&File.ReadAllText(other)=="old","undo overwritten target "+move);
        }
        Assert(!Send([file],dest,true,"skip").Any,"no undo for skipped source");
        var a=Delete(file);
        File.WriteAllText(file,"v2");
        Assert(Denied(a)&&File.ReadAllText(file)=="v2","refuse restore collision");
        var z=Delete(file);
        z.Run();
        Assert(File.ReadAllText(file)=="v2","exact recycle identity");
        File.Move(file,file+".new");a.Run();
        Assert(File.ReadAllText(file)=="v1","retry older recycle identity");
        var barrier=Delete(file+".new",true);
        Assert(Denied(barrier)&&!File.Exists(file+".new"),"no permanent undo");
        File.Delete(other);
        var copy=Send([file],dest);
        var date=File.GetLastWriteTimeUtc(other);
        File.WriteAllText(other,"v3");File.SetLastWriteTimeUtc(other,date);
        Assert(Denied(copy)&&File.ReadAllText(other)=="v3","same size and timestamp content guard");
        File.Delete(other);
        var src=Directory.CreateDirectory(Path.Combine(here,"tree")).FullName;
        var dst=Path.Combine(dest,"tree");
        Directory.CreateDirectory(Path.Combine(src,"nested","empty"));
        File.WriteAllText(Path.Combine(src,"a"),"a");
        var make=Send([src],dest);
        File.WriteAllText(Path.Combine(dst,"new"),"later");
        make.Run();
        Assert(!Directory.Exists(Path.Combine(dst,"nested"))&&File.ReadAllText(Path.Combine(dst,"new"))=="later","undo preserves later children");
        var merge=Send([src],dest,true,"replace");
        merge.Run();
        Assert(File.Exists(Path.Combine(src,"a"))&&Directory.Exists(Path.Combine(src,"nested","empty"))&&File.Exists(Path.Combine(dst,"new")),"undo merged move");
        var folder=Send([src],dest,true);
        folder.Run();
        Assert(File.Exists(Path.Combine(src,"a")),"undo folder rename");
        var stack=new UndoHistory();
        var multi=Send([file,src],dest);
        stack.Push(multi);
        var moved=Send([other],here,true);stack.Push(moved);
        try{stack.Pop(multi.Id);}catch(IOException){}
        Assert(stack.Latest==moved,"reject stale ticket");
        moved.Run();stack.Pop(moved.Id);multi.Run();stack.Pop(multi.Id);
        Assert(!File.Exists(other)&&File.Exists(file)&&stack.Latest==null,"consecutive undo multiple items");
        var partial=new Transfer(new([file,src],dest,false));
        using(var locked=File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))partial.Run();
        partial.Journal!.Run();
        Assert(partial.Snapshot().Failed==1&&File.Exists(file)&&Directory.GetDirectories(dest).Length==1,"undo successful subset only");
        if(second!=null){
            string temporary=Directory.CreateDirectory(Path.Combine(second,Path.GetFileName(root))).FullName;
            try{
                var copyOut=new Transfer(new([file],temporary,false,"keep",true,"robo32"));
                copyOut.Run();
                Assert(copyOut.Snapshot().Done==1&&File.ReadAllText(Path.Combine(temporary,Path.GetFileName(file)))=="v1","external Robocopy with verification");
                copyOut.Journal!.Run();
                Assert(!Directory.EnumerateFileSystemEntries(temporary).Any()&&File.ReadAllText(file)=="v1","external copy undo");
                var across=Send([src,file],temporary,true);
                across.Run();
                Assert(Directory.Exists(Path.Combine(src,"nested","empty"))&&File.ReadAllText(file)=="v1"&&File.Exists(Path.Combine(src,"a"))&&!Directory.EnumerateFileSystemEntries(temporary).Any(),"cross volume move undo");
            }finally{Directory.Delete(temporary,false);}
        }
    }
}
