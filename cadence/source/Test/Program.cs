using Cadence;
int total=0,bad=0,hits=0;
foreach(var dir in args)
foreach(var file in Directory.GetFiles(dir,"*.adofai",SearchOption.AllDirectories)){
    total++;
    try{
        var c=Chart.Load(file);
        foreach(bool s in new[]{true,false}){
            var h=Hands.Plan(c.Notes,s,c.Pitch,16);
            if(h.Length<c.Notes.Length||h.Zip(h.Skip(1)).Any(pair=>pair.First.Time>pair.Second.Time)) throw new Exception("Order");
            foreach(var seq in h.GroupBy(a=>a.Key)){
                if(seq.Zip(seq.Skip(1)).Any(x=>x.First.Time+x.First.Duration>=x.Second.Time)) throw new Exception("Overlap");
            }
            hits+=h.Length;
        }
    }catch(Exception e){Console.WriteLine($"{file} {e.Message}");bad++;}
}
Console.WriteLine($"{total} files, {bad} errors, {hits} hits");
Environment.ExitCode=bad;
