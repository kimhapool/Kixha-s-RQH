global using System.IO;
global using System.Diagnostics;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.Windows.Input;

namespace Cadence;
public record Note(int Floor,double Time,double Hold=0,int Taps=1);
public record Hit(int Floor,double Time,double Duration,int Key);
public class Chart {
    public string Title,Artist,FileName;
    public double Bpm,Pitch;
    public double[] Path;
    public Note[] Notes;
    public double Length=>Notes[^1].Time;
    static string Str(JToken o,string k,string fallback="")=>o?[k]?.ToString()??fallback;
    static double Num(JToken o,string k,double def=0)=>double.TryParse(Str(o,k),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:def;
    static double Positive(double x)=>x is >0 and <=10000000?x:throw new InvalidDataException("BPM 또는 배속을 확인하세요.");
    static bool On(string v)=>v is "Enabled" or "True" or "true" or "1";
    public static Chart Load(string file){
        if(!file.EndsWith(".adofai",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>128*1024*1024) throw new InvalidDataException("128 MB 이하의 .adofai 파일을 선택하세요.");
        string json=File.ReadAllText(file);
        JObject o;
        try { o=JObject.Parse(json); }
        catch(Newtonsoft.Json.JsonReaderException){
            // Some old editors omit delimiters between actions or emit two commas.
            var clean=new System.Text.StringBuilder(json.Length);
            bool quoted=false,escape=false;char last='\0';
            foreach(char ch in json){
                if(!quoted&&!char.IsWhiteSpace(ch)){
                    if(last==','&&ch==',')continue;
                    if((last=='}'||last==']')&&(ch=='{'||ch=='"'))clean.Append(',');
                    last=ch;
                }
                clean.Append(ch);
                if(escape)escape=false;
                else if(quoted&&ch=='\\')escape=true;
                else if(ch=='"'){quoted=!quoted;last=ch;}
            }
            o=JObject.Parse(clean.ToString());
        }
        var s=o["settings"]??throw new InvalidDataException("맵 설정이 없습니다.");
        const string table="RpJEToUqGQHWLxNZFVDYBCMA";
        var path=o["angleData"] is JArray a && a.Count>0?a.Select(x=>(double)x).ToArray():
            Str(o,"pathData").Select(c=>c=='!'?999d:table.IndexOf(c)>=0?table.IndexOf(c)*15d:throw new InvalidDataException("지원하지 않는 경로 문자 "+c)).ToArray();
        if(path.Length is 0 or >250000 || path.Any(x=>!double.IsFinite(x))) throw new InvalidDataException("유효한 타일이 1~250,000개 필요합니다.");
        var map=new Chart{ FileName=file, Title=Str(s,"song").Trim(),Artist=Str(s,"artist").Trim(),Path=path,
            Bpm=Positive(Num(s,"bpm")),Pitch=Positive(Num(s,"pitch",100)/100) };
        if(map.Title.Length==0) map.Title=System.IO.Path.GetFileNameWithoutExtension(file);
        var events=(o["actions"] as JArray??new JArray()).Where(x=>x is JObject && Str(x,"active") is not ("Disabled" or "False" or "false")).ToLookup(x=>(int)Num(x,"floor",-1));
        double bpm=map.Bpm,prev=0,time=0;
        int sign=1, planets=2;
        bool auto=false,afterSpin=false;
        var notes=new List<Note>();
        for(int i=0;i<=path.Length;i++){
            bool spin=i<path.Length && path[i]==999;
            double next=i==path.Length?prev:spin?(prev+180)%360:path[i];
            double pause=0,hold=-1,roam=0;
            int taps=1;
            List<JToken> speeds=null;
            foreach(var e in events[i]){
                switch(Str(e,"eventType")){
                    case "SetSpeed": (speeds??=[]).Add(e);break;
                    case "Twirl": sign=-sign;break;
                    case "Pause": if(!spin) pause+=Num(e,"duration");break;
                    case "Hold": hold=Num(e,"duration");break;
                    case "FreeRoam": roam=Num(e,"duration");break;
                    case "AutoPlayTiles": auto=On(Str(e,"enabled","Enabled"));break;
                    case "Multitap": taps=Math.Clamp((int)Num(e,"taps",1),1,16);break;
                    case "MultiPlanet": planets=Str(e,"planets") is "ThreePlanets" or "3" ?3:2;break;
                }
            }
            double arc=(180+sign*(prev-next)+(afterSpin||i==0?0:180d*(planets-2)/planets))%360;
            if(arc<0)arc+=360;
            if(arc<.00005)arc=360;
            if(spin)arc=0;
            double ms=0, angle=0;
            if(speeds!=null)foreach(var e in speeds.OrderBy(e=>Num(e,"angleOffset"))){
                double at=Math.Clamp(Num(e,"angleOffset"),0,arc);
                ms+=(at-angle)/180*60000/bpm;
                angle=at;
                bpm=Positive(Str(e,"speedType")=="Multiplier"?bpm*Num(e,"bpmMultiplier",1):Num(e,"beatsPerMinute",bpm));
            }
            ms+=((arc-angle)/180+pause+Math.Max(0,hold)*2+(roam>=2?Math.Max(arc/180,roam-arc/180):0))*60000/bpm;
            if(i>0&&!spin&&!auto) notes.Add(new(i,time,hold>=0?ms:0,taps));
            prev=next; afterSpin=spin; time+=ms;
            if(!double.IsFinite(time)||ms<-.01||time>86400000)throw new InvalidDataException($"타일 {i}의 타이밍을 확인하세요.");
        }
        if(notes.Count==0) throw new InvalidDataException("직접 입력할 타일이 없습니다.");
        double zero=notes[0].Time;
        map.Notes=notes.Select(n=>n with{Time=n.Time-zero}).ToArray();
        return map;
    }
}

public static class Hands {
    public static readonly Key[] Default=[Key.F,Key.D,Key.S,Key.A,Key.V,Key.C,Key.X,Key.Z,Key.J,Key.K,Key.L,Key.OemSemicolon,Key.M,Key.OemComma,Key.OemPeriod,Key.OemQuestion];
    public static string Label(Key k)=>k switch{Key.OemSemicolon=>";",Key.OemComma=>",",Key.OemPeriod=>".",Key.OemQuestion=>"/",Key.LeftShift=>"L⇧",Key.RightShift=>"R⇧",Key.Space=>"␣",Key.OemQuotes=>"'",Key.OemOpenBrackets=>"[",Key.OemCloseBrackets=>"]",_=>k.ToString()};
    public static int Width(double bpm,bool snow)=>bpm switch{
        <=600=>2,<=1450=>4,<=2000=>6,<=2600=>8,<=3200=>10,<=3650=>12,<4000=>14,_=>16};
    public static Hit[] Plan(Note[] notes,bool snow,double rate,int limit){
        var hits=new List<Hit>();
        double Gap(int j)=>j<1||j>=notes.Length?1e6:(notes[j].Time-notes[j-1].Time)/rate;
        double[] busy=Enumerable.Repeat(-1e9,16).ToArray();
        int phase=0,previous=0;
        for(int i=0;i<notes.Length;i++){
            var n=notes[i];
            double gap=Gap(i),typical=Math.Min(gap,Gap(i+1));
            // Smooth isolated subdivisions so the surrounding roll stays in phase.
            double a=Gap(i-1),b=Gap(i),c=Gap(i+1),d=Gap(i+2);
            if(b<18&&a>2.4*b&&c>2.4*b)typical=Math.Min(a,c);
            if(c<18&&b>2.4*c&&d>2.4*c)typical=Math.Min(a,b);
            int count=Math.Min(limit,Width(60000/Math.Max(typical,1),snow));
            if(count!=previous)phase=0;
            previous=count;
            for(int k=0;k<n.Taps;k++){
                int half=count/2,step=phase++%count;
                bool right=(step>=half)^(snow&&count<8);
                int finger=right&&snow&&count>=8?step%half:half-1-step%half;
                int key=(right?8:0)+finger;
                if(busy[key]+2*rate>n.Time){
                    key=Enumerable.Range(0,16).Where(j=>j%8<limit/2 && busy[j]+2*rate<=n.Time)
                     .OrderBy(j=>j%8).ThenBy(j=>busy[j]).DefaultIfEmpty(-1).First();
                    if(key<0)throw new InvalidDataException($"타일 {n.Floor}에 사용할 키가 부족합니다. 키 수를 늘려 주세요.");
                }
                double span=n.Hold>0?n.Hold:Math.Clamp(Math.Min(gap,Gap(i+1))*.59,1,38)*rate;
                hits.Add(new(n.Floor,n.Time,span,key));
                busy[key]=n.Time+span;
            }
        }
        return hits.ToArray();
    }
}
