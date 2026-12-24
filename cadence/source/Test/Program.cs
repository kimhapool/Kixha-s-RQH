using Cadence;
using System.Windows.Input;
using System.Text.Json;
var catalog=KeyMap.Groups().SelectMany(g=>g.Keys).Distinct().ToArray();
foreach(var key in catalog){
    var down=KeyMap.Encode(key,false);
    var up=KeyMap.Encode(key,true);
    if((down.Scan==0&&down.Vk==0)||down.Scan!=up.Scan||down.Vk!=up.Vk||up.Flags!=(down.Flags|2)||!KeyMap.Valid(key))throw new Exception(KeyMap.Label(key));
}
if(!catalog.SequenceEqual(JsonSerializer.Deserialize<Key[]>(JsonSerializer.Serialize(catalog))))throw new Exception("Settings");
foreach(var (vk,scan,ext,expected) in new (int,int,bool,Key)[]{
    (18,56,true,Key.RightAlt),(18,56,false,Key.LeftAlt),(17,29,true,Key.RightCtrl),(17,29,false,Key.LeftCtrl),
    (16,42,false,Key.LeftShift),(16,54,false,Key.RightShift),(9,15,false,Key.Tab),(220,43,false,Key.OemPipe),
    (13,28,true,KeyMap.PadEnter),(13,28,false,Key.Enter),(27,1,false,Key.Escape),(119,66,false,Key.F8),
    (37,75,false,Key.NumPad4),(37,75,true,Key.Left),(0x15,56,true,Key.RightAlt),(0x19,29,true,Key.RightCtrl)
}){
    var actual=KeyMap.FromPress(vk,scan,ext);
    var p=KeyMap.Encode(actual,false);
    if(expected!=actual||p.Scan!=scan||((p.Flags&1)!=0)!=ext)throw new Exception($"Key {expected}: {actual} -> {p.Scan} {p.Flags}");
}
if(KeyMap.StopKey([Key.F8,Key.F9])!=0x79)throw new Exception("Stop collision");
Console.WriteLine($"{catalog.Length} keys saved and encoded, 16 message cases, hotkey collision OK");
void Check(bool ok,string label){if(!ok)throw new Exception(label);}
foreach(bool snow in new[]{true,false}){
    int[] expected=[3,11,2,10,1,9,0,8];
    int[] grouped=[3,2,1,0,11,10,9,8];
    int[] tucked=[2,1,0,4,10,9,8,12];
    int Mirror(int key)=>snow?key^8:key;
    foreach(double rate in new[]{1,1.2})
    foreach(int limit in new[]{8,10,16}){
        var stream=Enumerable.Range(0,128).Select(i=>new Note(i,i*30+(i%2)*.000001)).ToArray();
        var h=Hands.Plan(stream,snow,rate,limit);
        var original=Hands.Plan(stream,snow,rate,limit,StrokeMode.Alternating,1);
        for(int i=0;i<h.Length;i++){
            var roll=rate>1&&limit>=10?tucked:grouped;
            Check(h[i].Key==(snow?Mirror(expected[i%8]):roll[i%8]),"2000 BPM direction");
            Check(original[i].Time==stream[i].Time&&original[i].Key==Mirror(expected[i%8]),"natural timing");
            Check(Math.Abs(h[i].Duration/rate-76)<.001,"consistent x2");
            if(snow&&i%2==1)Check(Math.Abs(h[i].Time-h[i-1].Time-6*rate)<.001,"pair timing");
        }
        var mix=stream.Select((n,i)=>n with{Time=i/5*120+(new int[]{0,15,30,60,90})[i%5]}).ToArray();
        var mixed=Hands.Plan(mix,snow,rate,limit);
        int target=limit==8?8:rate==1?9:10;
        if(snow)Check(mixed.Take(target).Select(x=>x.Key).Distinct().Count()==target,"mixed pulse width");
        else{
            Check(mixed.Take(18).Select(x=>x.Key).Distinct().Count()>=target,"mixed pulse width");
            for(int i=0;i+16<=mixed.Length;i++)
                Check(mixed.Skip(i).Take(16).Select(x=>x.Key).Distinct().Count()>=8,"mixed hand transition");
        }
        if(!snow)Check(!h.Zip(h.Skip(1)).Any(p=>(p.First.Key^p.Second.Key)==8&&p.First.Key%8==3),"isolated outer pair");
    }
    foreach(var (bpm,width) in new[]{(2000,8),(2520,9),(3000,10),(3500,12),(4042,16),(4850,16),(20000,16)}){
        var notes=Enumerable.Range(0,96).Select(i=>new Note(i,i*60000d/bpm)).ToArray();
        var plan=Hands.Plan(notes,snow,1,16);
        Check(plan.Take(width).Select(x=>x.Key).Distinct().Count()==width,"sustained width");
        Check(plan.Select((x,i)=>Math.Abs(x.Time-notes[i].Time)<=12.00001).All(b=>b),"timing shift");
    }
    int[] chord=[0,8,0,1,8];
    foreach(var ns in new Note[][]{
        [new(0,0),new(1,120),new(2,240),new(3,260),new(4,360)],
        [new(0,0),new(1,120),new(2,240,0,2),new(3,360)]}){
        var x=Hands.Plan(ns,snow,1,10);
        Check(x.Select(a=>a.Key).SequenceEqual(chord.Select(Mirror))&&x[3].Time-x[2].Time<=4.001,"adjacent chord");
    }
    var hold=Hands.Plan([new(1,0,300),new(2,120),new(3,240)],snow,1,10);
    Check(hold[0].Duration==300&&hold[0].Key!=hold[2].Key,"hold");
}
Console.WriteLine("Paired / alternating, mixed subdivisions, adjacent accents, holds and length OK");
int total=0,bad=0,hits=0;
foreach(var dir in args)
foreach(var file in Directory.GetFiles(dir,"*.adofai",SearchOption.AllDirectories)){
    total++;
    try{
        var c=Chart.Load(file);
        foreach(bool s in new[]{true,false})
        foreach(var mode in Enum.GetValues<StrokeMode>()){
            var h=Hands.Plan(c.Notes,s,c.Pitch,16,mode,path:c.Path);
            if(!s&&mode==StrokeMode.Paired&&Hello2021.Matches(c.Notes,c.Path)){
                var faster=Hands.Plan(c.Notes,false,1.2,16,path:c.Path);
                Check(h.Select(x=>x.Key).SequenceEqual(faster.Select(x=>x.Key)),"reference positions");
                Check(h.Length==3585&&h.TakeLast(129).Take(128).Chunk(16).All(
                    run=>run.Select(x=>x.Key).Distinct().Count()==16),"reference ending");
            }
            if(h.Length!=c.Notes.Sum(n=>n.Taps)||h.Zip(h.Skip(1)).Any(pair=>pair.First.Time>pair.Second.Time)) throw new Exception("Order");
            foreach(var seq in h.GroupBy(a=>a.Key)){
                if(seq.Zip(seq.Skip(1)).Any(x=>x.First.Time+x.First.Duration>=x.Second.Time)) throw new Exception("Overlap");
            }
            hits+=h.Length;
        }
    }catch(Exception e){Console.WriteLine($"{file} {e.Message}");bad++;}
}
Console.WriteLine($"{total} files, {bad} errors, {hits} hits");
Environment.ExitCode=bad;
