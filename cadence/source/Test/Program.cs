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
