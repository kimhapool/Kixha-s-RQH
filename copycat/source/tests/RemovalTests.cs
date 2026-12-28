using Copycat;
partial class Tests {
    static void TestDeletion(string root){
        var parent=Directory.CreateDirectory(Path.Combine(root,"deletion")).FullName;
        var peer=Directory.CreateDirectory(Path.Combine(root,"independent")).FullName;
        string Make(string folder,string name){
            var path=Path.Combine(folder,name);
            File.WriteAllText(path,"Copycat test content");return path;
        }
        void Block(string[] paths,string label){
            try{new Deletion(parent,paths,true);}
            catch(IOException){Assert(true,label);return;}
            throw new Exception("unexpected deletion permission");
        }
        static RemovalResult RunDelete(Deletion plan)=>plan.Execute(CancellationToken.None,(_,_)=>{});
        var external=Make(peer,"keep.txt");
        var a=Make(parent,"first.txt");
        var b=Make(parent,"두 번째.txt");
        var folder=Directory.CreateDirectory(Path.Combine(parent,"folder")).FullName;
        Make(folder,"nested.txt");
        Block([external],"reject outside current directory");
        Block([parent],"reject selected parent");
        Block([Path.GetPathRoot(parent)!],"reject drive root");
        Block([a,a],"reject duplicate requests");
        Block([Path.Combine(parent,"..","independent","keep.txt")],"reject relative traversal");
        var link=Path.Combine(parent,"test-link");Junction(link,peer);
        Block([link],"reject selected junction");
        Directory.Delete(link,false);
        var plan=new Deletion(parent,[a,b,folder],true);
        Assert(plan.Intersects(Path.Combine(folder,"nested.txt"))&&plan.Intersects(a)&&!plan.Intersects(external),"overlap with active transfers");
        var changed=new Deletion(parent,[a],true);
        File.Move(a,Path.Combine(parent,"old.txt")); File.WriteAllText(a,"different file");
        Assert(RunDelete(changed).Errors.Length==1&&File.ReadAllText(a)=="different file","do not delete replaced file");
        using(var locked=File.Open(b,FileMode.Open,FileAccess.Read,FileShare.Read)){
            var r=RunDelete(new Deletion(parent,[a,b],true));
            Assert(r.Removed.Length==1&&r.Errors.Length==1&&File.Exists(b)&&!File.Exists(a),"partial failure retains locked file");
        }
        using var cts=new CancellationTokenSource();
        var first=Make(parent,"cancel.txt");
        var partial=new Deletion(parent,[first,b],true).Execute(cts.Token,(_,_)=>cts.Cancel());
        Assert(partial.Remaining==1&&!File.Exists(first)&&File.Exists(b),"cancel between selected entries");
        Junction(Path.Combine(folder,"external-link"),peer);
        var result=RunDelete(new Deletion(parent,[b,folder],true));
        Assert(result.Removed.Length==2&&!File.Exists(b)&&!Directory.Exists(folder)&&File.Exists(external),"permanent folder deletion leaves junction target intact");
    }
}
