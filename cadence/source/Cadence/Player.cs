using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Input;
namespace Cadence;
public class Player {
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,System.Text.StringBuilder text,int size);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int id);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern uint SendInput(uint count,KeyMap.Packet[] inputs,int bytes);
    [DllImport("winmm")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm")] static extern uint timeEndPeriod(uint ms);
    public static bool Down(int key)=>GetAsyncKeyState(key)<0;
    public static int Foreground(){
        var w=GetForegroundWindow();
        if(w==IntPtr.Zero||!IsWindowVisible(w)||IsIconic(w))return -1;
        GetWindowThreadProcessId(w,out var id);return id;
    }
    static bool UnityWindow(){
        var b=new System.Text.StringBuilder(64);
        GetClassName(GetForegroundWindow(),b,64);
        return b.ToString()=="UnityWndClass";
    }
    public const string Game="A Dance of Fire and Ice";
    public static bool Running(){using var p=Process.GetProcessesByName(Game).FirstOrDefault();return p!=null;}
    public static double Now=>Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency;
    public volatile bool Stop,RunningNow;
    public volatile string State="준비";
    public volatile int Index;
    public volatile Hit[] Timeline=[];
    public double Position;
    public readonly bool[] Pressed=new bool[16];
    public StrokeMode Mode=StrokeMode.Paired;
    public int LengthFactor=5;
    public Action<int,bool,double> Observe;
    public bool Preview;
    public bool Manual;
    public double Rate=1,Offset,Seek;
    public int Limit=16;
    public bool Snow;
    public Key[] Keys;
    public Chart Chart;
    readonly double[] release=new double[16];
    readonly double[] repeatAt=new double[16],liftAt=new double[16];
    readonly KeyMap.Packet[] packet=new KeyMap.Packet[1];
    KeyMap.Packet[] downPackets,upPackets;
    int stopKey=0x77;
    int[] guards=[];
    void Prepare(){
        stopKey=KeyMap.StopKey(Keys);
        guards=new[]{0x1b,0xa2,0xa3,0xa4,0xa5,0x5b,0x5c}.Except(Keys.Select(KeyMap.Virtual)).ToArray();
        downPackets=Keys.Select(k=>KeyMap.Encode(k,false)).ToArray();
        upPackets=Keys.Select(k=>KeyMap.Encode(k,true)).ToArray();
    }
    bool Cancelled(){
        if(Stop||Down(stopKey))return true;
        if(!Preview)foreach(int vk in guards)if(Down(vk))return true;
        return false;
    }
    void Send(int i,bool up){
        if(!Preview){
            packet[0]=up?upPackets[i]:downPackets[i];
            if(SendInput(1,packet,40)!=1){
                if(up)SendInput(1,packet,40);
                else throw new Exception("입력이 차단됐습니다. 게임과 실행 권한을 맞춰 주세요.");
            }
        }
        Volatile.Write(ref Pressed[i],!up);
        Observe?.Invoke(i,!up,Now);
    }
    void ReleaseAll(){
        for(int i=0;i<16;i++)if(release[i]>0){Send(i,true);release[i]=0;}
    }
    public void Start(){
        RunningNow=true;
        new Thread(Run){IsBackground=true,Priority=ThreadPriority.AboveNormal,Name="Cadence clock"}.Start();
    }
    void Run(){
        timeBeginPeriod(1);
        try{
            Prepare();
            if(Preview){Play(0,null);return;}
            State="얼불춤 창 대기";
            while(!Stop&&!Down(stopKey)){
                int id=Foreground();
                try{
                    using var p=Process.GetProcessById(id);
                    if(p.ProcessName==Game&&UnityWindow()){
                        if(Manual){Play(id,null);return;}
                        try{
                            using var map=MemoryMappedFile.OpenExisting(@"Local\Cadence.UMM."+id,MemoryMappedFileRights.Read);
                            using var view=map.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read);
                            Play(id,view);return;
                        }catch(FileNotFoundException){State="연동 대기 · UMM에서 Cadence Link 활성화 확인";}
                    }
                }catch(ArgumentException){}
                Thread.Sleep(55);
            }
            State="정지";
        }catch(Exception ex){State=ex.Message;}
        finally{ReleaseAll();timeEndPeriod(1);RunningNow=false;}
    }
    Note[] ReadMap(MemoryMappedViewAccessor m){
        int count=m.ReadInt32(20);
        if(count!=Chart.Path.Length+1 || Math.Abs(m.ReadDouble(40)-Chart.Bpm)>.1)return null;
        var notes=new List<Note>();
        for(int i=0;i<count;i++){
            long p=128+i*16;
            int flags=m.ReadInt32(p+8);
            if(i<count-1){
                double expected=Chart.Path[i];
                if((expected==999)!=((flags&1)!=0))return null;
                if(expected!=999 && Math.Abs(Math.IEEERemainder(expected-m.ReadSingle(p+12),360))>.1)return null;
            }
            if(i==0||(flags&3)!=0)continue;
            double t=m.ReadDouble(p);
            double hold=(flags&4)!=0&&i<count-1?m.ReadDouble(p+16)-t:0;
            if(!double.IsFinite(t)||!double.IsFinite(hold)||t>86400000||notes.Count>0&&notes[^1].Time>t)return null;
            notes.Add(new(i,t,hold,Math.Clamp(flags>>8,1,16)));
        }
        return notes.Count==0?null:notes.ToArray();
    }
    internal void Play(int pid,MemoryMappedViewAccessor m){
        var gameWindow=GetForegroundWindow();
        if(!Preview&&(!UnityWindow()||Foreground()!=pid)){State="창 전환으로 정지";return;}
        var notes=Chart.Notes;
        var hits=m==null?Hands.Plan(notes,Snow,Rate,Limit,Mode,LengthFactor,Keys):Array.Empty<Hit>();
        Timeline=hits;
        double origin=Now,rate=Rate,zero=0;
        int index=0,epoch=-1;
        bool started=false,space=Down(32);
        long lastStamp=0;
        double lastPos=double.NaN;
        if(Preview){index=Array.FindIndex(hits,h=>h.Time>=Seek);if(index<0)index=0;origin=Now-Seek/rate;started=true;State="미리보기";}
        else if(m==null)State="첫 타 대기 · Space";
        else State="게임 시작 대기";
        Index=index;
        try{
            while(!Cancelled()){
                if(!Preview&&(GetForegroundWindow()!=gameWindow||Foreground()!=pid)){State="창 전환으로 정지";return;}
                double now=Now;
                if(m!=null){
                    int seq=m.ReadInt32(0);
                    if((seq&1)!=0){
                        if(started&&now-lastStamp*1000d/Stopwatch.Frequency>160){State="게임 응답 지연 · 정지";return;}
                        Thread.Sleep(1);continue;
                    }
                    int active=m.ReadInt32(4),ep=m.ReadInt32(16);
                    long stamp=m.ReadInt64(8);
                    double frame=stamp*1000d/Stopwatch.Frequency;
                    double song=m.ReadDouble(24),speed=m.ReadDouble(32);
                    int current=m.ReadInt32(48);
                    if(seq!=m.ReadInt32(0))continue;
                    if(active==0||now-frame>140||speed is <.05 or >8||!double.IsFinite(song+speed)){
                        if(started&&index>=hits.Length){State="연주 완료";return;}
                        if(started){ReleaseAll();started=false;State="재시작 대기";}
                        Thread.Sleep(4);continue;
                    }
                    if(!started||ep!=epoch){
                        ReleaseAll();
                        notes=ReadMap(m);
                        if(ep!=m.ReadInt32(16))continue;
                        if(notes==null){State="다른 맵 · 입력 차단";Thread.Sleep(80);continue;}
                        zero=notes[0].Time;
                        hits=Hands.Plan(notes,Snow,speed,Limit,Mode,LengthFactor,Keys);
                        index=Array.FindIndex(hits,h=>h.Floor>current&&h.Time>=song-20);
                        if(index<0){Thread.Sleep(12);continue;}
                        Timeline=hits;Index=index;epoch=ep;started=true;
                        State="게임 연동 중";origin=frame-song/speed;rate=speed;lastStamp=stamp;lastPos=song;
                    }
                    if(stamp!=lastStamp&&song!=lastPos){
                        double target=frame-song/speed;
                        double drift=target-origin;
                        origin+=Math.Abs(drift)>24||speed!=rate?drift:drift*.16;
                        lastStamp=stamp;lastPos=song;rate=speed;
                    }
                }else if(!started){
                    bool pressed=Down(32);
                    if(pressed&&!space){origin=now-hits[0].Time/rate;started=true;Index=index=1;State="첫 타 동기화";}
                    space=pressed;
                    if(!started){Thread.Sleep(1);continue;}
                }
                double t=(now-origin-Offset)*rate;
                Position=Math.Max(0,t-zero);
                double wake=index<hits.Length?Math.Max(hits[index].Time,t+(repeatAt[hits[index].Key]-now)*rate):double.PositiveInfinity;
                for(int i=0;i<16;i++)if(release[i]>0){
                    if(t>=release[i]||now>=liftAt[i]){Send(i,true);release[i]=0;}
                    else wake=Math.Min(wake,Math.Min(release[i],t+(liftAt[i]-now)*rate));
                }
                if(index>=hits.Length&&double.IsInfinity(wake)){State=Preview?"미리보기 완료":"연주 완료";return;}
                // Apply the real-time limit even if the game clock jumps or a frame arrives late.
                if(index<hits.Length&&hits[index].Time<=t&&now>=repeatAt[hits[index].Key]){
                    if(!Preview&&t-hits[index].Time>90*rate){State="동기화 지연 · 정지";return;}
                    if(Stop||(!Preview&&(GetForegroundWindow()!=gameWindow||Foreground()!=pid))){State="정지";return;}
                    var hit=hits[index++];
                    // A late scheduler wake-up must never turn consecutive taps into Alt+Tab, Ctrl+Esc, etc.
                    for(int j=0;j<release.Length;j++){
                        if(release[j]>0&&KeyMap.Modifier(Keys[j])){Send(j,true);release[j]=0;}
                    }
                    if(release[hit.Key]!=0)Send(hit.Key,true);
                    double down=Now;
                    Send(hit.Key,false);
                    repeatAt[hit.Key]=down+Hands.RepeatMs;
                    liftAt[hit.Key]=hit.TwoKey?down+Hands.TwoKeyMs:double.PositiveInfinity;
                    release[hit.Key]=Math.Max(.001,hit.Time+hit.Duration);
                    Index=index;continue;
                }
                if((wake-t)/rate>1.7)Thread.Sleep(1);else Thread.SpinWait(45);
            }
            State="정지";
        }finally{ReleaseAll();}
    }
}
