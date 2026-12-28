using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static Copycat.Paths;

namespace Copycat;
record Preferences(string View="grid",string Sort="name",bool Hidden=false,string Mode="auto",bool Verify=false,string Conflict="keep",int Limit=0,bool Auto=true,string[]? Pins=null,string[]? Recent=null,string? Last=null,bool Effects=true,string Theme="light",bool Thumbs=true);
sealed partial class MainWindow:Form {
    readonly WebView2 web=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(15,20,34)};
    CoreWebView2 core=>web.CoreWebView2;
    static readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web);
    static readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static readonly string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Kixha","Copycat");
    static readonly List<Transfer> queue=[];
    static readonly List<Report> history=[];
    static Preferences prefs=new();
    static bool pumping;
    bool ready,closing;
    readonly System.Windows.Forms.Timer timer=new(){Interval=300};
    static T LoadData<T>(string name,T fallback){
        try{return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(data,name)),json)??fallback;}catch{return fallback;}
    }
    static void Save<T>(string name,T value){
        string path=Path.Combine(data,name);
        File.WriteAllText(path+".new",JsonSerializer.Serialize(value,json));
        File.Move(path+".new",path,true);
    }
    static string Resource(string name){
        using var reader=new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("Copycat.ui."+name)!);
        return reader.ReadToEnd();
    }
    public MainWindow(string? initial=null){
        startPath=initial;
        Text="Copycat";BackColor=Color.FromArgb(15,20,34);Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterScreen;
        var area=Screen.PrimaryScreen!.WorkingArea;double scale=DeviceDpi/96d;
        MinimumSize=new(Math.Min(area.Width,(int)(590*scale)),Math.Min(area.Height,(int)(570*scale)));
        Size=new(Math.Min(area.Width,(int)(1230*scale)),Math.Min(area.Height,(int)(794*scale)));
        MaximizedBounds=area;
        if(windows.Count==0){prefs=LoadData("settings.json",new Preferences());history.AddRange(LoadData<Report[]>("history.json",[]));}
        RegisterWindow();
        bool light=IsLight();
        BackColor=web.DefaultBackgroundColor=light?Color.White:Color.FromArgb(33,34,38);
        Controls.Add(web);
        var cover=new FirstFrame(BackColor);
        Controls.Add(cover);
        cover.BringToFront();
        bool skipIntro=startPath!=null;
        cover.MouseDown+=(_,_)=>skipIntro=true;
        Shown+=async(_,_)=>{
            try{
                Directory.CreateDirectory(data);

                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(data,"WebView"));
                if(IsDisposed||closing)return;
                await web.EnsureCoreWebView2Async(env);
                if(IsDisposed||closing)return;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.IsNonClientRegionSupportEnabled=true;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.NewWindowRequested+=(_,e)=>e.Handled=true;
                bool firstPage=true;core.NavigationStarting+=(_,e)=>{e.Cancel=!firstPage;firstPage=false;};
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.WebMessageReceived+=Receive;
                var html=Resource("index.html").Replace("%CSS%",Resource("style.css")).Replace("%JS%",Resource("icons.js")+"\n"+Resource("deletion.js")+"\n"+Resource("undo.js")+"\n"+Resource("workspace.js")+"\n"+Resource("app.js")).Replace("%LOGO%",Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Resource("mark.svg"))));
                html=html.Replace("%SURFACE%",light?"light":"dark");
                core.NavigationCompleted+=async(_,args)=>{
                    if(IsDisposed||closing||cover.IsDisposed)return;
                    cover.Dispose();
                    if(!args.IsSuccess)return;
                    try{
                        await core.ExecuteScriptAsync(!skipIntro&&MotionEnabled()?"beginIntro()":"endIntro()");
                    }catch(InvalidOperationException){}
                };
                core.NavigateToString(html);
            }catch(Exception e){
                if(IsDisposed||closing)return;
                if(e is WebView2RuntimeNotFoundException){
                    if(MessageBox.Show("Microsoft Edge WebView2 Runtime이 필요합니다. 다운로드 페이지를 열까요?",Text,MessageBoxButtons.YesNo)==DialogResult.Yes)
                        Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/"){UseShellExecute=true});
                }else MessageBox.Show(e.Message,Text);
                Close();
            }
        };
        FormClosing+=HandleClose;
        timer.Tick+=(_,_)=>{if(Current==this){RefreshCut();if(pumping)Status();}};
        Resize+=(_,_)=>{if(ready)Send(new{type="window",max=WindowState==FormWindowState.Maximized});};
    }
    protected override CreateParams CreateParams{
        get{var cp=base.CreateParams;cp.Style|=0x00020000|0x00010000|0x00080000;return cp;}
    }
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    void Send(object o){if(!IsDisposed&&ready)core.PostWebMessageAsJson(JsonSerializer.Serialize(o,json));}
    static void Status()=>Broadcast(new{type="queue",jobs=queue.Select(t=>t.Snapshot()).Concat(history).Select(r=>r with {Omissions=null}).ToArray()});
    static async void Pump(){
        if(pumping)return;
        pumping=true;
        while(queue.Count>0){
            var t=queue[0];Status();
            await Task.Run(t.Run);
            queue.RemoveAt(0);history.Insert(0,t.Snapshot());Remember(t.Journal);
            if(moving.Remove(t.Id,out uint ticket)&&history[0].State=="완료")ClearCut(ticket);
            if(history.Count>50)history.RemoveRange(50,history.Count-50);
            try{Save("history.json",history);}catch(Exception e){Broadcast(new{type="error",error=e.Message});}
            Status();Broadcast(new{type="finish",job=history[0] with {Omissions=null}});
        }
        pumping=false;
        if(Current is { } active)active.ApplyIfReady();
        else foreach(var w in windows.ToArray())if(w.closing&&!w.fadingOut)w.Close();
    }
    record Place(string Name,string Icon,string Path);
    static Place[] Places(){
        string F(Environment.SpecialFolder which)=>Environment.GetFolderPath(which);
        string downloads=Path.Combine(home,"Downloads");
        using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
            if(key?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") is string custom)downloads=Environment.ExpandEnvironmentVariables(custom);
        Place[] all=[new("홈","House",home),new("데스크톱","Monitor",F(Environment.SpecialFolder.DesktopDirectory)),new("다운로드","Download",downloads),new("문서","FileText",F(Environment.SpecialFolder.MyDocuments)),new("사진","Image",F(Environment.SpecialFolder.MyPictures)),new("비디오","Film",F(Environment.SpecialFolder.MyVideos)),new("음악","Music",F(Environment.SpecialFolder.MyMusic))];
        return all.Where(p=>Directory.Exists(p.Path)).ToArray();
    }
    static object[] Drives(){
        List<object> result=[];
        foreach(var d in DriveInfo.GetDrives()){
            try{
                if(d.DriveType is DriveType.CDRom or DriveType.Network||!d.IsReady)continue;
                var info=Device.Read(d.Name);
                result.Add(new{path=d.Name,name=d.VolumeLabel.Length>0?d.VolumeLabel:info.Type=="USB"?"USB 드라이브":"로컬 디스크",kind=info.Type,free=info.Free,total=d.TotalSize,format=info.Format});
            }catch{}
        }
        return result.ToArray();
    }
    static object Listing(string input,bool hidden,bool onlyFolders){
        string path=Full(input);
        var dir=new DirectoryInfo(path);
        List<object> entries=[];
        foreach(var f in dir.EnumerateFileSystemInfos()){
            try{
                var a=f.Attributes;
                if(!hidden&&(a&(FileAttributes.Hidden|FileAttributes.System))!=0)continue;
                bool folder=f is DirectoryInfo;
                if(onlyFolders&&!folder)continue;
                entries.Add(new{name=f.Name,path=f.FullName,dir=folder,size=f is FileInfo fi?fi.Length:0,date=new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds(),link=a.HasFlag(FileAttributes.ReparsePoint)});
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return new{path,parent=dir.Parent?.FullName,entries};
    }
}
