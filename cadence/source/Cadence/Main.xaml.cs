using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text.Json;
using Microsoft.Win32;
using System.IO.MemoryMappedFiles;

namespace Cadence;
public partial class Main:Window {
    static readonly string[] Modes=["양손 동타","양손 교대","한 손씩"];
    class Options {
        public StrokeMode Mode{get;set;}=StrokeMode.Paired;
        public int LengthFactor{get;set;}=Hands.DefaultLength;
        public bool Snow{get;set;}
        public bool Manual{get;set;}
        public bool Credit{get;set;}=true;
        public int Limit{get;set;}=16;
        public double Speed{get;set;}=1;
        public double Offset{get;set;}
        public Key[] Keys{get;set;}=Hands.Default.ToArray();
        public Key[] AlternateKeys{get;set;}=Hands.Default.ToArray();
        public bool Alternate{get;set;}
        [System.Text.Json.Serialization.JsonIgnore]
        public Key[] Current{
            get=>Alternate?AlternateKeys:Keys;
            set{if(Alternate)AlternateKeys=value;else Keys=value;}
        }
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
        bool ValidLayout(Key[] keys)=>keys?.Length==16&&keys.Distinct().Count()==16&&keys.All(KeyMap.Valid);
        if(!ValidLayout(opt.Keys))opt.Keys=Hands.Default.ToArray();
        if(!ValidLayout(opt.AlternateKeys))opt.AlternateKeys=Hands.Default.ToArray();
        opt.Speed=Math.Clamp(opt.Speed,.1,4);opt.Offset=Math.Clamp(opt.Offset,-500,500);
        if(!Enum.IsDefined(opt.Mode))opt.Mode=StrokeMode.Paired;
        opt.LengthFactor=Math.Clamp(opt.LengthFactor,1,5);
        if(opt.Limit<2||opt.Limit>16||opt.Limit%2!=0)opt.Limit=16;
        if(string.IsNullOrEmpty(opt.Root)||!File.Exists(Path.Combine(opt.Root,Setup.Exe)))opt.Root=Setup.Locate();
        Speed.Text=opt.Speed.ToString("0.00");Delay.Text=opt.Offset.ToString();
        Min.Click+=(_,_)=>WindowState=WindowState.Minimized;
        Max.Click+=(_,_)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        Exit.Click+=(_,_)=>Close();
        Prefs.Click+=(_,_)=>{
            var menu=new ContextMenu();
            var credit=new MenuItem{Header="Powered By Kixha's R.Q.H",IsCheckable=true,IsChecked=opt.Credit};
            credit.Click+=(_,_)=>{opt.Credit=credit.IsChecked;Refresh();};
            var swap=new MenuItem{Header="보조 키 배열 사용",IsCheckable=true,IsChecked=opt.Alternate};
            swap.Click+=(_,_)=>{opt.Alternate=swap.IsChecked;Status.Text=opt.Alternate?"보조 키 배열":"기본 키 배열";Refresh();Save();};
            menu.Items.Add(swap);
            var reset=new MenuItem{Header="현재 키 배열 초기화"};
            reset.Click+=(_,_)=>{opt.Current=Hands.Default.ToArray();Refresh();Save();};
            menu.Items.Add(credit);menu.Items.Add(reset);
            menu.PlacementTarget=Prefs;menu.IsOpen=true;
        };
        for(int i=0;i<16;i++){
            int j=i<8?i/4*4+3-i%4:i;
            var btn=keycaps[j]=new Button{Margin=new Thickness(3),FontFamily=new FontFamily("Consolas, Malgun Gothic"),FontSize=18,Padding=new Thickness(4,0,4,0)};
            btn.Click+=(_,_)=>{
                if(Active||busy)return;
                if(editing==j){CancelEdit();return;}
                editing=j;Status.Text="새 키 입력   ·   우클릭으로 키 선택   ·   다시 클릭해 취소";Refresh();
            };
            btn.PreviewMouseRightButtonUp+=(_,e)=>{
                if(Active||busy)return;
                e.Handled=true;CancelEdit();Pick(j);
            };
            (j<8?LeftKeys:RightKeys).Children.Add(btn);
        }
        Open.Click+=(_,_)=>Browse();
        Drop+=async(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)await Load(files[0]);};
        void Choose(Button button,string[] options,int current,Action<int> set){
            var menu=new ContextMenu{PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            for(int i=0;i<options.Length;i++){
                int index=i;
                var item=new MenuItem{Header=options[i],IsChecked=i==current};
                item.Click+=(_,_)=>{set(index);Refresh();Save();};
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        }
        ModeButton.Click+=(_,_)=>Choose(ModeButton,Modes,(int)opt.Mode,i=>opt.Mode=(StrokeMode)i);
        LengthButton.Click+=(_,_)=>Choose(LengthButton,["길이 ×1","길이 ×2","길이 ×3","길이 ×4","길이 ×5"],opt.LengthFactor-1,i=>opt.LengthFactor=i+1);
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
        Plugin.Click+=(_,_)=>Install();
        PreviewKeyDown+=Handle;
        SourceInitialized+=(_,_)=>ComponentDispatcher.ThreadFilterMessage+=Capture;
        Closed+=(_,_)=>ComponentDispatcher.ThreadFilterMessage-=Capture;
        Deactivated+=(_,_)=>CancelEdit();
        PreviewMouseDown+=(_,e)=>{if(editing>=0&&!keycaps[editing].IsMouseOver)CancelEdit();};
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
    void Pick(int slot){
        var menu=new ContextMenu{PlacementTarget=keycaps[slot]};
        foreach(var (title,items) in KeyMap.Groups()){
            var group=new MenuItem{Header=title};
            foreach(var k in items){
                var item=new MenuItem{Header=KeyMap.Label(k),IsChecked=opt.Current[slot]==k};
                item.Click+=(_,_)=>Assign(slot,k);
                group.Items.Add(item);
            }
            menu.Items.Add(group);
        }
        menu.IsOpen=true;
    }
    void CancelEdit(){
        if(editing<0)return;
        editing=-1;Status.Text=map==null?"맵 선택 대기":"준비";Refresh();
    }
    void Assign(int slot,Key key){
        if(slot<0||Active||busy||!KeyMap.Valid(key))return;
        int other=Array.IndexOf(opt.Current,key);
        if(other>=0)opt.Current[other]=opt.Current[slot];
        opt.Current[slot]=key;
        editing=-1;Status.Text=KeyMap.Label(key)+" 등록   ·   정지 "+StopLabel;
        Refresh();Save();
    }
    string StopLabel=>KeyMap.Label(KeyMap.FromVirtual(KeyMap.StopKey(opt.Current)));
    void Capture(ref MSG msg,ref bool handled){
        // Only consume messages in this window during a user-initiated rebind.
        if(handled||editing<0||!IsActive||msg.hwnd!=new WindowInteropHelper(this).Handle||
           msg.message is not (0x100 or 0x104))return;
        handled=true;
        long bits=msg.lParam.ToInt64();
        if((bits&(1L<<30))!=0)return;
        var key=KeyMap.FromPress(msg.wParam.ToInt32(),(int)((bits>>16)&255),(bits&(1<<24))!=0);
        if(KeyMap.Valid(key))Assign(editing,key);
        else Status.Text="키를 우클릭해 목록에서 선택하세요.";
    }
    void Handle(object sender,KeyEventArgs e){
        if(e.IsRepeat)return;
        if(editing>=0){
            e.Handled=true;
            Assign(editing,e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key);return;
        }
        if(e.Key==Key.F6&&!Active)Begin(false);
        if(player!=null&&KeyMap.Virtual(e.Key)==KeyMap.StopKey(opt.Current))player.Stop=true;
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
    void Install(){
        if(Active||busy)return;
        if(!File.Exists(Path.Combine(opt.Root,Setup.Exe))){
            var dialog=new OpenFileDialog{Filter="얼불춤|"+Setup.Exe};
            if(dialog.ShowDialog(this)!=true)return;
            opt.Root=Path.GetDirectoryName(dialog.FileName);
        }
        bool remove=Setup.Installed(opt.Root);
        var prompt=remove?"UMM에서 Cadence Link만 제거할까요? 다른 모드는 유지됩니다.":"Unity Mod Manager용 Cadence Link를 Mods\\CadenceLink에 추가할까요?\n\n게임을 종료한 상태에서 진행하세요. 기존 모드 및 로더 설정은 유지합니다.";
        if(MessageBox.Show(this,prompt+"\n\n"+opt.Root,"Cadence Link",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        busy=true;Refresh();Status.Text=remove?"제거 중":"설치 중";
        try{if(remove)Setup.Remove(opt.Root);else Setup.Install(opt.Root);Status.Text=remove?"Link 제거 완료":"Link 설치 완료 · 게임을 실행하세요";Save();}
        catch(Exception ex){Status.Text=ex.Message;}
        finally{busy=false;Refresh();}
    }
    void Begin(bool preview){
        if(busy)return;
        if(Active){player.Stop=true;return;}
        if(map==null)return;
        editing=-1;Adjust(0,0);
        if(!preview&&!opt.Manual&&!Setup.Installed(opt.Root)&&!linked){Status.Text="UMM에 Cadence Link를 추가하세요.";return;}
        if(seek>=map.Length)seek=0;
        player=new(){Preview=preview,Manual=opt.Manual,Offset=preview?0:opt.Offset,Seek=preview?seek:0,Keys=opt.Current.ToArray(),Rate=map.Pitch*opt.Speed,Limit=opt.Limit,Mode=opt.Mode,LengthFactor=opt.LengthFactor,Snow=opt.Snow,Chart=map};
        player.Start();Refresh();
    }
    void Refresh(){
        void Select(Button b,bool on){b.Background=on?B("#E5E7EB"):dark;b.Foreground=on?ink:Brushes.White;}
        Select(Jipper,!opt.Snow);Select(Snow,opt.Snow);Select(Manual,opt.Manual);Select(Auto,!opt.Manual);
        Credit.Visibility=opt.Credit?Visibility.Visible:Visibility.Collapsed;
        UpdatePlugin();
        ModeButton.Content=Modes[(int)opt.Mode]+"  ▾";
        LengthButton.Content=$"길이 ×{opt.LengthFactor}  ▾";
        KeysCount.Text=opt.Limit.ToString();
        foreach(var c in new Control[]{Jipper,Snow,ModeButton,LengthButton,Auto,Manual,Less,More,Minus,Plus,Faster,Slower,Delay,Speed,Open,Plugin,Prefs})c.IsEnabled=!Active&&!busy;
        Start.IsEnabled=map!=null&&!busy;Preview.IsEnabled=Start.IsEnabled&&!Active;
        Start.Content=Active?"정지    "+StopLabel:"연주 대기    F6";Start.Background=Active?rose:amber;
        Start.ToolTip="연주 대기 F6   ·   정지 "+StopLabel;
        for(int j=0;j<16;j++){
            var b=keycaps[j];
            string label=KeyMap.Label(opt.Current[j]);
            b.Content=editing==j?"…":new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=new TextBlock{Text=label,FontSize=18}};
            b.ToolTip=label+"   ·   클릭 후 새 키 입력   ·   우클릭으로 선택";
            System.Windows.Automation.AutomationProperties.SetName(b,label);
            b.Opacity=j%8>=opt.Limit/2?.35:1;
            b.IsHitTestVisible=!Active;b.IsEnabled=!busy;b.Focusable=!Active;
            b.Background=editing==j?amber:j<8?left:right;b.Foreground=editing==j?ink:j<8?amber:mint;
        }
        Status.ToolTip=Status.Text;
    }
    void UpdatePlugin(){
        bool installed=Setup.Installed(opt.Root);
        Plugin.Content=installed?"UMM 모드 제거":linked?"Link 사용 중":"UMM에 추가";
        Plugin.IsEnabled=!Active&&!busy&&(!linked||installed);
    }
    bool linked;
    void Update(){
        if(Player.Now-lastScan>950){
            lastScan=Player.Now;linked=false;
            bool game=false;
            foreach(var proc in Process.GetProcessesByName(Player.Game)){
                using(proc)try{
                    game=true;
                    using var mm=MemoryMappedFile.OpenExisting(@"Local\Cadence.UMM."+proc.Id,MemoryMappedFileRights.Read);
                    linked=true;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            UpdatePlugin();
            Dot.Fill=linked?mint:game?amber:soft;Connection.Text=linked?"UMM 연결됨":game?"게임 실행 중":"게임 종료";
        }
        if(player==null)return;
        var p=player;
        Status.Text=p.State;
        for(int i=0;i<16;i++){
            bool light=Volatile.Read(ref p.Pressed[i]);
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
