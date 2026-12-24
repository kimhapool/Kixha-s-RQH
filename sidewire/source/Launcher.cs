using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
[assembly: AssemblyTitle("Sidewire")]
[assembly: AssemblyProduct("Sidewire")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
static class Sidewire {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    static byte[] Read(string name) {
        using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var buf=new MemoryStream()){data.CopyTo(buf);return buf.ToArray();}
    }
    static string Hash(byte[] b){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");
    }
    static readonly System.Collections.Generic.Dictionary<string,Assembly> deps=new System.Collections.Generic.Dictionary<string,Assembly>();
    static Assembly Resolve(object sender, ResolveEventArgs e){
        string n=new AssemblyName(e.Name).Name;
        if(n=="Microsoft.Web.WebView2.Core"||n=="Microsoft.Web.WebView2.WinForms"){
            lock(deps){
                if(!deps.ContainsKey(n))deps[n]=Assembly.Load(Read(n+".dll"));
                return deps[n];
            }
        }
        return null;
    }
    static void Extract(string path,byte[] bytes){
        if(File.Exists(path)&&Hash(File.ReadAllBytes(path))==Hash(bytes))return;
        File.WriteAllBytes(path,bytes);
    }
    [STAThread]
    static void Main(string[] args){
        SetCurrentProcessExplicitAppUserModelID("Kixha.Sidewire.P2P");
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            byte[] page=Read("Sidewire.html");
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sidewire");
            string folder=Path.Combine(root,Hash(page).Substring(0,16));
            string site=Path.Combine(folder,"web");
            Directory.CreateDirectory(site);
            string path=Path.Combine(site,"Sidewire.html");
            Extract(path,page);
            Extract(Path.Combine(folder,"WebView2-LICENSE.txt"),Read("LICENSE.txt"));
            Extract(Path.Combine(folder,"WebView2-NOTICE.txt"),Read("NOTICE.txt"));
            string arch=Environment.Is64BitProcess?"x64":"x86";
            string bin=Path.Combine(folder,arch);
            Directory.CreateDirectory(bin);
            Extract(Path.Combine(bin,"WebView2Loader.dll"),Read(arch+".dll"));
            if(args.Length==1&&args[0]=="--extract-only")return;
            bool background=Array.IndexOf(args,"--background")>=0;
            try {Run(root,bin,site,path,background);}
            catch(Exception){if(!background)Process.Start(path);}
        }catch(Exception e){
            MessageBox.Show("Sidewire.html을 Edge 또는 Chrome에서 열어 주세요.\n"+e.Message,"Sidewire");
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string root,string bin,string site,string path,bool background){
        bool first;
        using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\Kixha.Sidewire.Show",out first)){
            if(!first){if(!background)wake.Set();return;}
            CoreWebView2Environment.SetLoaderDllFolderPath(bin);
            using(var f=new SideWindow(root,site,path)){
                f.Configure(background);
                var registration=System.Threading.ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timedOut){
                    try{f.BeginInvoke(new Action(f.RestoreWindow));}catch(InvalidOperationException){}
                },null,-1,false);
                try{Application.Run(f);}finally{registration.Unregister(null);}
            }
        }
    }
}
class SideWindow:Form {
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr instance,IntPtr resource,uint type,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    static Icon IconAt(int px){
        IntPtr h=LoadImage(Marshal.GetHINSTANCE(typeof(SideWindow).Module),new IntPtr(32512),1,px,px,0);
        if(h==IntPtr.Zero)return new Icon(Application.ExecutablePath,px,px);
        try {using(Icon i=Icon.FromHandle(h))return (Icon)i.Clone();} finally{DestroyIcon(h);}
    }
    readonly WebView2 browser=new WebView2();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    Icon small,big,notification;
    bool safeToClose,checking,loaded;
    string root,site,path;
    const string home="https://app.sidewire.test/Sidewire.html";
    Radmin vpn;
    VpnCard testAdapter=null;
    Desktop desk;
    readonly Timer updates=new Timer();
    ToolStripMenuItem updateMenu;
    Updater.Download nextUpdate;
    bool updateBusy;
    int activeDownloads;
    void Schedule(int ms){updates.Stop();updates.Interval=ms;updates.Start();}
    async void CheckUpdates(bool manual){
        if(updateBusy||desk==null||desk.IsTest||IsDisposed||exiting)return;
        updateBusy=true;updates.Stop();updateMenu.Enabled=false;
        bool locked=false;
        try{
            if(nextUpdate==null){
                updateMenu.Text="업데이트 확인 중…";
                nextUpdate=await System.Threading.Tasks.Task.Run(()=>Updater.Check());
            }
            if(IsDisposed||exiting)return;
            if(nextUpdate==null){
                if(manual)desk.Notice(tray,"info","최신 버전입니다. · "+Updater.Current);
                Schedule(4*60*60*1000);return;
            }
            updateMenu.Text="업데이트 대기 · "+nextUpdate.Info.version;
            if(loaded&&!checking&&activeDownloads==0)locked=await browser.ExecuteScriptAsync("window.sidewirePrepareUpdate?.()")== "true";
            if(IsDisposed||exiting)return;
            if(!locked){
                if(manual)desk.Notice(tray,"info","전송과 연결을 마치고 받은 파일을 저장하면 업데이트합니다.");
                Schedule(15000);return;
            }
            Updater.Install(nextUpdate,!Visible);
            safeToClose=true;Close();
        }catch{
            if(!IsDisposed){
                if(locked)try{var restore=browser.ExecuteScriptAsync("window.sidewireReleaseUpdate?.()");GC.KeepAlive(restore);}catch{}
                if(manual||nextUpdate!=null)desk.Notice(tray,"info","업데이트에 실패했습니다. 나중에 다시 시도합니다.");
                nextUpdate=null;Schedule(15*60*1000);
            }
        }finally{
            updateBusy=false;
            if(!IsDisposed){
                updateMenu.Enabled=true;
                if(nextUpdate==null)updateMenu.Text="업데이트 확인 · "+Updater.Current;
            }
        }
    }
    bool exiting,background,started,hiddenTip;
    int generation;
    public void Configure(bool hidden){
        background=hidden;
        desk=new Desktop(root,false);
        if(String.Equals(Application.ExecutablePath,Updater.Installed,StringComparison.OrdinalIgnoreCase)){
            updateMenu.Visible=true;
            updates.Tick+=(s,e)=>CheckUpdates(false);
            Schedule(12000);
        }
        var h=Handle;
    }
    protected override void SetVisibleCore(bool value){
        if(value&&background&&!started){
            background=false;
            base.SetVisibleCore(false);
            BeginInvoke(new Action(()=>StartBrowser(this,EventArgs.Empty)));return;
        }
        base.SetVisibleCore(value);
    }
    void SendSettings(bool first){
        browser.CoreWebView2.PostWebMessageAsString(desk.Settings(first));
    }
    void StopVPN(){
        var old=vpn;vpn=null;
        if(old!=null)Radmin.Background(old.Dispose);
    }
    void Bridge(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(!loaded||e.Source!=home)return;
        string msg;
        try{msg=e.TryGetWebMessageAsString();}catch{return;}
        if(String.IsNullOrEmpty(msg)||msg.Length>360000)return;
        string[] part=msg.Split(new[]{'\t'},3);
        if(part.Length!=3)return;
        if(part[0]=="pref"){desk.Set(part[1],part[2]=="1");SendSettings(false);return;}
        if(part[0]=="notice"){desk.Notice(tray,part[1],part[2]);return;}
        if(part[0].StartsWith("disk-")){
            int page=generation;
            desk.Queue(part[0].Substring(5),part[1].Split('-')[0],part[2],delegate(string result){
                try{BeginInvoke(new Action(delegate{
                    if(!IsDisposed&&loaded&&page==generation)browser.CoreWebView2.PostWebMessageAsString("disk\t"+part[1]+"\t"+result);
                }));}catch(InvalidOperationException){}
            });
            return;
        }
        if(msg.Length>50000)return;
        if(part[0]=="stop"){StopVPN();return;}
        if(part[0]=="start"){
            if(vpn!=null){vpn.Handle("refresh","","");return;}
            try{
                var card=testAdapter??VpnCard.Detect();
                if(card==null){browser.CoreWebView2.PostWebMessageAsString("fault\t-\t라드민 VPN 연결을 확인하고 새로고침하세요.");return;}
                Radmin current=null;
                current=new Radmin(card,delegate(string data){
                    if(IsDisposed||!IsHandleCreated)return;
                    try{BeginInvoke(new Action(delegate{
                        if(vpn!=current||IsDisposed||!loaded)return;
                        if(data.StartsWith("fault\t"))vpn=null;
                        try{browser.CoreWebView2.PostWebMessageAsString(data);}catch(InvalidOperationException){}
                    }));}catch(InvalidOperationException){}
                });
                vpn=current;Radmin.Background(current.Start);
            }catch{browser.CoreWebView2.PostWebMessageAsString("fault\t-\t라드민 어댑터를 확인할 수 없습니다.");}
        }else if(vpn!=null)vpn.Handle(part[0],part[1],part[2]);
    }
    public SideWindow(string data,string dir,string fallback){
        root=data;site=dir;path=fallback;
        Text="Sidewire · P2P 파일 전송";
        Size bounds=Screen.PrimaryScreen.WorkingArea.Size;
        float scale=1;
        try{scale=GetDpiForSystem()/96f;}catch(EntryPointNotFoundException){}
        Size=new Size(Math.Min(bounds.Width,(int)(890*scale)),Math.Min(bounds.Height,(int)(850*scale)));
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(380,500);
        BackColor=Color.FromArgb(243,246,251);
        Icon=IconAt(32);
        browser.Dock=DockStyle.Fill;Controls.Add(browser);
        menu.Items.Add("Sidewire 열기",null,(s,e)=>RestoreWindow());
        menu.Items.Add("받은 파일 열기",null,(s,e)=>{desk.Set("folder",true);if(loaded)SendSettings(false);});
        menu.Items.Add("설정",null,(s,e)=>{RestoreWindow();if(loaded)browser.ExecuteScriptAsync("window.openPrefs()");});
        updateMenu=new ToolStripMenuItem("업데이트 확인 · "+Updater.Current,null,(s,e)=>CheckUpdates(true));
        updateMenu.Visible=false;menu.Items.Add(updateMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("종료",null,(s,e)=>{exiting=true;Close();});
        tray.ContextMenuStrip=menu;tray.Text="Sidewire · P2P 파일 전송";
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreWindow();};
        tray.BalloonTipClicked+=(s,e)=>RestoreWindow();
        Resize+=(s,e)=>{if(started&&WindowState==FormWindowState.Minimized)Hide();};
        Shown+=StartBrowser;
        FormClosing+=ClosingCheck;
    }
    internal void RestoreWindow(){
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        Show();Activate();BringToFront();
    }
    void UpdateIcons(){
        int dpi=96,sys=96;
        try{dpi=(int)GetDpiForWindow(Handle);sys=(int)GetDpiForSystem();}catch(EntryPointNotFoundException){}
        var oldSmall=small;var oldBig=big;var oldTray=notification;
        small=IconAt(16*dpi/96);big=IconAt(32*dpi/96);notification=IconAt(16*sys/96);
        SendMessage(Handle,0x80,IntPtr.Zero,small.Handle);
        SendMessage(Handle,0x80,new IntPtr(1),big.Handle);
        tray.Icon=notification;tray.Visible=desk!=null&&!desk.IsTest;
        if(oldSmall!=null)oldSmall.Dispose();
        if(oldBig!=null)oldBig.Dispose();
        if(oldTray!=null)oldTray.Dispose();
    }
    protected override void WndProc(ref Message msg){
        base.WndProc(ref msg);
        if((msg.Msg==0x02E0||msg.Msg==0x007E)&&IsHandleCreated&&!IsDisposed)UpdateIcons();
    }
    async void StartBrowser(object sender,EventArgs e){
        if(started)return;
        started=true;
        try{
            if(desk==null)desk=new Desktop(root,true);
            UpdateIcons();
            if(!desk.IsTest&&Array.IndexOf(Environment.GetCommandLineArgs(),"--updated")>=0){
                desk.Notice(tray,"info","Sidewire "+Updater.Current+" 업데이트 완료");
                try{
                    foreach(string file in Directory.GetFiles(Updater.Cache,"Sidewire-*.msi"))
                        if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file),@"^Sidewire-\d+\.\d+\.\d+-[a-f0-9]{32}\.msi$"))File.Delete(file);
                }catch{}
            }
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"Profile"));
            if(IsDisposed)return;
            await browser.EnsureCoreWebView2Async(env);
            if(IsDisposed)return;
            var web=browser.CoreWebView2;
            web.SetVirtualHostNameToFolderMapping("app.sidewire.test",site,CoreWebView2HostResourceAccessKind.Deny);
            web.NavigationStarting+=(s,n)=>{if(!String.Equals(n.Uri,home,StringComparison.OrdinalIgnoreCase)){n.Cancel=true;return;}loaded=false;generation++;desk.Reset();StopVPN();};
            web.NewWindowRequested+=(s,n)=>{n.Handled=true;};
            web.NavigationCompleted+=(s,n)=>{if(n.IsSuccess){loaded=true;SendSettings(true);}};
            web.WebMessageReceived+=Bridge;
            web.DownloadStarting+=(s,args)=>{
                var operation=args.DownloadOperation;
                activeDownloads++;
                EventHandler<object> changed=null;
                changed=(o,a)=>{
                    if(operation.State==CoreWebView2DownloadState.InProgress)return;
                    operation.StateChanged-=changed;activeDownloads--;
                };
                operation.StateChanged+=changed;
                changed(operation,null);
            };
            web.Settings.AreHostObjectsAllowed=false;
            web.Settings.IsStatusBarEnabled=false;
            web.Settings.IsZoomControlEnabled=true;
            web.Navigate(home);
        }catch(Exception){
            if(!IsDisposed){if(Visible)Process.Start(path);safeToClose=true;Close();}
        }
    }
    async void ClosingCheck(object sender,FormClosingEventArgs e){
        if(safeToClose||e.CloseReason==CloseReason.WindowsShutDown||e.CloseReason==CloseReason.TaskManagerClosing)return;
        if(!exiting&&e.CloseReason==CloseReason.UserClosing){
            e.Cancel=true;Hide();
            if(!hiddenTip&&desk!=null){desk.Notice(tray,"tray","트레이에서 계속 실행 중입니다. 아이콘을 우클릭하면 종료할 수 있습니다.");hiddenTip=true;}
            return;
        }
        if(!loaded)return;
        e.Cancel=true;
        if(checking)return;
        checking=true;
        bool warn=true;
        try{warn=await browser.ExecuteScriptAsync("!!window.sidewirePending?.()")!="false";}catch{}
        if(IsDisposed)return;
        checking=false;
        if(warn){RestoreWindow();if(MessageBox.Show(this,"전송 중이거나 아직 내려받지 않은 파일이 있습니다. Sidewire를 종료할까요?","Sidewire",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){exiting=false;return;}}
        safeToClose=true;BeginInvoke(new Action(Close));
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        updates.Dispose();
        loaded=false;StopVPN();
        if(desk!=null)desk.Dispose();
        tray.Visible=false;tray.Dispose();menu.Dispose();
        if(small!=null)small.Dispose();if(big!=null)big.Dispose();if(notification!=null)notification.Dispose();
        base.OnFormClosed(e);
    }
}
