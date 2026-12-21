using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text.Json;
using Microsoft.Win32;
using System.IO.MemoryMappedFiles;

namespace Cadence;
public partial class Main:Window {
    class Options {
        public bool Snow{get;set;}
        public bool Manual{get;set;}
        public bool Credit{get;set;}=true;
        public int Limit{get;set;}=16;
        public double Speed{get;set;}=1;
        public double Offset{get;set;}
        public Key[] Keys{get;set;}=Hands.Default.ToArray();
        public string Root{get;set;}="";
    }
    readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Cadence","settings.json");
    Options opt=new();
    Chart map;
    Player player;
    double seek;
    bool busy;
    int editing=-1;
    readonly Button[] keycaps=new Button[16];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(20)};
    double lastScan;
    static Brush B(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
    static readonly Brush dark=B("#292D36"),ink=B("#13151A"),amber=B("#FFB760"),mint=B("#91DCCB"),soft=B("#B7BDCA"),rose=B("#FF938C"),left=B("#3A302A"),right=B("#233733");
    bool Active=>player?.RunningNow==true;
    static string Clock(double ms)=>$"{(int)ms/60000:00}:{(int)ms/1000%60:00}.{(int)ms%1000:000}";

    public Main(){
        InitializeComponent();
        try{ if(File.Exists(file))opt=JsonSerializer.Deserialize<Options>(File.ReadAllText(file))??new(); }catch{}
        if(opt.Keys?.Length!=16||opt.Keys.Distinct().Count()!=16||opt.Keys.Any(k=>!Allowed(k)))opt.Keys=Hands.Default.ToArray();
        opt.Speed=Math.Clamp(opt.Speed,.1,4);opt.Offset=Math.Clamp(opt.Offset,-500,500);
        if(opt.Limit<2||opt.Limit>16||opt.Limit%2!=0)opt.Limit=16;
        if(string.IsNullOrEmpty(opt.Root)||!File.Exists(Path.Combine(opt.Root,Setup.Exe)))opt.Root=Setup.Locate();
        Speed.Text=opt.Speed.ToString("0.00");Delay.Text=opt.Offset.ToString();
        Min.Click+=(_,_)=>WindowState=WindowState.Minimized;
        Max.Click+=(_,_)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        Exit.Click+=(_,_)=>Close();
        Prefs.Click+=(_,_)=>{
            var menu=new ContextMenu();
            var credit=new MenuItem{Header="Powered By Kixha",IsCheckable=true,IsChecked=opt.Credit};
            credit.Click+=(_,_)=>{opt.Credit=credit.IsChecked;Refresh();};
            var reset=new MenuItem{Header="키 배열 초기화"};
            reset.Click+=(_,_)=>{opt.Keys=Hands.Default.ToArray();Refresh();};
            menu.Items.Add(credit);menu.Items.Add(reset);
            menu.PlacementTarget=Prefs;menu.IsOpen=true;
        };
        for(int i=0;i<16;i++){
            int j=i<8?i/4*4+3-i%4:i;
            var btn=keycaps[j]=new Button{Margin=new Thickness(3),FontFamily=new FontFamily("Consolas, Malgun Gothic"),FontSize=18,ToolTip="클릭 후 새 키 입력 · Esc 취소",Padding=new Thickness(0)};
            btn.Click+=(_,_)=>{if(Active)return;editing=j;Status.Text="새 키 입력   ·   Esc 취소";Refresh();};
            (j<8?LeftKeys:RightKeys).Children.Add(btn);
        }
        Open.Click+=(_,_)=>Browse();
        Drop+=async(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)await Load(files[0]);};
        Jipper.Click+=(_,_)=>{opt.Snow=false;Refresh();};Snow.Click+=(_,_)=>{opt.Snow=true;Refresh();};
        Auto.Click+=(_,_)=>{opt.Manual=false;Refresh();};Manual.Click+=(_,_)=>{opt.Manual=true;Refresh();};
        Less.Click+=(_,_)=>{opt.Limit=Math.Max(2,opt.Limit-2);Refresh();};
        More.Click+=(_,_)=>{opt.Limit=Math.Min(16,opt.Limit+2);Refresh();};
        Minus.Click+=(_,_)=>Adjust(-1,0);Plus.Click+=(_,_)=>Adjust(1,0);
        Slower.Click+=(_,_)=>Adjust(0,-.05);Faster.Click+=(_,_)=>Adjust(0,.05);
        Speed.LostFocus+=(_,_)=>Adjust(0,0);Delay.LostFocus+=(_,_)=>Adjust(0,0);
        Graph.MouseLeftButtonDown+=(_,e)=>{
            if(map==null||Active||busy)return;
            seek=map.Length*e.GetPosition(Graph).X/Graph.ActualWidth;
            ShowTime(seek,map.Notes.Count(n=>n.Time<seek),map.Notes.Length);
        };
        Graph.SizeChanged+=(_,_)=>{Draw();if(!Active&&map!=null)ShowTime(seek,map.Notes.Count(n=>n.Time<seek),map.Notes.Length);};
        Start.Click+=(_,_)=>Begin(false);Preview.Click+=(_,_)=>Begin(true);
        Plugin.Click+=async(_,_)=>await Install();
        PreviewKeyDown+=Handle;
        Closing+=(_,e)=>{if(busy){e.Cancel=true;return;}if(player!=null){player.Stop=true;SpinWait.SpinUntil(()=>!player.RunningNow,500);}Save();};
        timer.Tick+=(_,_)=>Update();timer.Start();
        Loaded+=async(_,_)=>{
            Refresh();Draw();
            var args=Environment.GetCommandLineArgs().Skip(1).ToArray();
            if(args.Length>0&&args[0].EndsWith(".adofai",StringComparison.OrdinalIgnoreCase))await Load(args[0]);
        };
    }
    void Save(){
        try{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file+".tmp",JsonSerializer.Serialize(opt));File.Move(file+".tmp",file,true);}catch{}
    }
    static bool Allowed(Key k)=>k>=Key.A&&k<=Key.Z||k>=Key.D0&&k<=Key.D9||k is Key.Space or Key.LeftShift or Key.RightShift or Key.OemComma or Key.OemPeriod or Key.OemQuestion or Key.OemSemicolon or Key.OemQuotes or Key.OemOpenBrackets or Key.OemCloseBrackets;
    void Handle(object sender,KeyEventArgs e){
        if(e.IsRepeat)return;
        if(editing>=0){
            e.Handled=true;
            if(e.Key!=Key.Escape){
                if(!Allowed(e.Key)){Status.Text="문자 · 숫자 · 기호 · Shift · Space만 사용 가능";return;}
                int other=Array.IndexOf(opt.Keys,e.Key);
                if(other>=0)opt.Keys[other]=opt.Keys[editing];
                opt.Keys[editing]=e.Key;
            }
            editing=-1;Status.Text=map==null?"맵 선택 대기":"준비";Refresh();return;
        }
        if(e.Key==Key.F6&&!Active)Begin(false);
        if(e.Key==Key.F8&&player!=null)player.Stop=true;
        if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control)Browse();
        if(e.Key==Key.Enter&&e.OriginalSource is TextBox){Adjust(0,0);Keyboard.ClearFocus();}
    }
    void Adjust(int ms,double speed){
        if(!double.TryParse(Speed.Text,out double v)||!double.IsFinite(v))v=opt.Speed;
        if(!int.TryParse(Delay.Text,out int d))d=(int)opt.Offset;
        opt.Speed=Math.Clamp(Math.Round(v+speed,2),.1,4);opt.Offset=Math.Clamp(d+ms,-500,500);
        Speed.Text=opt.Speed.ToString("0.00");Delay.Text=opt.Offset.ToString();if(map!=null)Total.Text=Clock(map.Length/(map.Pitch*opt.Speed));
    }
    async void Browse(){
        if(busy||Active)return;
        var dlg=new OpenFileDialog{Filter="얼불춤 맵|*.adofai"};
        if(dlg.ShowDialog(this)==true)await Load(dlg.FileName);
    }
    async Task Load(string path){
        if(Active||busy)return;
        editing=-1;busy=true;Status.Text="맵 분석 중";Refresh();
        try{
            var result=await Task.Run(()=>Chart.Load(path));
            map=result;seek=0;Song.Text=map.Title;Song.ToolTip=map.Title;
            Meta.Text=$"{map.Artist}    ·    {map.Bpm:0.##} BPM    ·    {map.Notes.Length:N0} 타일"+(map.Pitch!=1?$"    ·    피치 {map.Pitch:P0}":"");
            Meta.ToolTip=path;
            Status.Text="준비";Draw();ShowTime(0,0,map.Notes.Length);Adjust(0,0);
        }catch(Exception ex){map=null;Song.Text=".adofai 파일 놓기";Meta.Text="— BPM      ·      — 타일";Draw();Count.Text="0 / 0";Total.Text=Elapsed.Text=Clock(0);Status.Text=ex is Newtonsoft.Json.JsonException?"맵 형식 오류 · 다른 파일을 선택하세요":ex.Message;}
        finally{busy=false;Refresh();}
    }
    async Task Install(){
        if(Active||busy)return;
        if(!File.Exists(Path.Combine(opt.Root,Setup.Exe))){
            var dialog=new OpenFileDialog{Filter="얼불춤|"+Setup.Exe};
            if(dialog.ShowDialog(this)!=true)return;
            opt.Root=Path.GetDirectoryName(dialog.FileName);
        }
        bool remove=Setup.Installed(opt.Root);
        var prompt=remove?"Cadence Link만 제거할까요? BepInEx와 다른 모드는 유지됩니다.":"자동 감지용 Cadence Link를 설치할까요?\n\nBepInEx 5가 없으면 GitHub에서 Windows x64용 5.4.23.6을 내려받아 게임 폴더에 추가합니다. 기존 파일은 덮어쓰지 않습니다. 게임 종료 후 진행하세요.";
        if(MessageBox.Show(this,prompt+"\n\n"+opt.Root,"Cadence Link",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        busy=true;Refresh();Status.Text=remove?"제거 중":"설치 중";
        try{if(remove)Setup.Remove(opt.Root);else await Setup.Install(opt.Root);Status.Text=remove?"Link 제거 완료":"Link 설치 완료 · 게임을 실행하세요";Save();}
        catch(Exception ex){Status.Text=ex.Message;}
        finally{busy=false;Refresh();}
    }
    void Begin(bool preview){
        if(busy)return;
        if(Active){player.Stop=true;return;}
        if(map==null)return;
        editing=-1;Adjust(0,0);
        if(!preview&&!opt.Manual&&!Setup.Installed(opt.Root)&&!linked){Status.Text="자동 감지에는 Link 설치가 필요합니다.";return;}
        if(seek>=map.Length)seek=0;
        player=new(){Preview=preview,Manual=opt.Manual,Offset=preview?0:opt.Offset,Seek=preview?seek:0,Keys=opt.Keys.ToArray(),Rate=map.Pitch*opt.Speed,Limit=opt.Limit,Snow=opt.Snow,Chart=map};
        player.Start();Refresh();
    }
    void Refresh(){
        void Select(Button b,bool on){b.Background=on?B("#E5E7EB"):dark;b.Foreground=on?ink:Brushes.White;}
        Select(Jipper,!opt.Snow);Select(Snow,opt.Snow);Select(Manual,opt.Manual);Select(Auto,!opt.Manual);
        Credit.Visibility=opt.Credit?Visibility.Visible:Visibility.Collapsed;
        Plugin.Content=Setup.Installed(opt.Root)?"Link 제거":"Link 설치";
        KeysCount.Text=opt.Limit.ToString();
        foreach(var c in new Control[]{Jipper,Snow,Auto,Manual,Less,More,Minus,Plus,Faster,Slower,Delay,Speed,Open,Plugin,Prefs})c.IsEnabled=!Active&&!busy;
        Start.IsEnabled=map!=null&&!busy;Preview.IsEnabled=Start.IsEnabled&&!Active;
        Start.Content=Active?"정지    F8":"연주 대기    F6";Start.Background=Active?rose:amber;
        for(int j=0;j<16;j++){
            var b=keycaps[j];
            b.Content=editing==j?"…":Hands.Label(opt.Keys[j]);
            b.Opacity=j%8>=opt.Limit/2?.35:1;
            b.IsHitTestVisible=!Active;b.IsEnabled=!busy;b.Focusable=!Active;
            b.Background=editing==j?amber:j<8?left:right;b.Foreground=editing==j?ink:j<8?amber:mint;
        }
        Status.ToolTip=Status.Text;
    }
    bool linked;
    void Update(){
        if(Player.Now-lastScan>950){
            lastScan=Player.Now;linked=false;
            using var proc=Process.GetProcessesByName(Player.Game).FirstOrDefault();
            if(proc!=null)try{using var mm=MemoryMappedFile.OpenExisting(@"Local\Cadence.V1."+proc.Id,MemoryMappedFileRights.Read);linked=true;}catch{}
            Dot.Fill=linked?mint:proc!=null?amber:soft;Connection.Text=linked?"Link 연결됨":proc!=null?"게임 실행 중":"게임 종료";
        }
        if(player==null)return;
        var p=player;
        Status.Text=p.State;
        for(int i=0;i<16;i++){
            bool light=Player.Now-p.Lights[i]<85;
            keycaps[i].Background=light?(i<8?amber:mint):(i<8?left:right);
            keycaps[i].Foreground=light?ink:i<8?amber:mint;
        }
        ShowTime(p.Position,p.Index,p.Timeline.Length>0?p.Timeline.Length:map.Notes.Length);
        if(!p.RunningNow){Status.Text=p.State;player=null;seek=0;Refresh();}
    }
    void ShowTime(double value,int count,int total){
        Elapsed.Text=Clock(value/(map.Pitch*opt.Speed));
        Count.Text=$"{count:N0} / {total:N0}";
        CursorLine.RenderTransform=new TranslateTransform(Math.Clamp(value/Math.Max(1,map.Length),0,1)*Math.Max(0,Graph.ActualWidth-2),0);
    }
    void Draw(){
        double width=Graph.ActualWidth,height=Graph.ActualHeight;
        if(width<10||height<10)return;
        var drawing=new DrawingGroup();
        using(var g=drawing.Open()){
            g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,height));
            var pen=new Pen(B("#313640"),1);
            for(int i=0;i<=8;i++)g.DrawLine(pen,new Point(width*i/8,0),new Point(width*i/8,height));
            int n=(int)width/4;var values=new int[n];
            if(map!=null)foreach(var note in map.Notes)values[Math.Min(n-1,(int)(note.Time/Math.Max(1,map.Length)*n))]++;
            double max=Math.Max(1,values.Max());
            for(int i=0;i<n;i++){
                double strength=Math.Sqrt(values[i]/max);
                double bar=2+(height-6)*strength;
                g.DrawRoundedRectangle(values[i]==0?B("#464B55"):strength>.81?amber:mint,null,new Rect(i*4,(height-bar)/2,2.5,bar),1.2,1.2);
            }
        }
        drawing.Freeze();Bars.Source=new DrawingImage(drawing);
    }
}
public static class Entry {
    [STAThread] public static void Main()=>new Application().Run(new Cadence.Main());
}
