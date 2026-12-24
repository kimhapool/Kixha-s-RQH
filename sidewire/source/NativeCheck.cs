using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
class NativeCheck {
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr a,IntPtr b);
    static Type surface;
    static string dir;
    static string target;
    static string suite=Path.GetFullPath("native-"+Guid.NewGuid().ToString("N"));
    public static void Download(object sender,object e){
        e.GetType().GetProperty("ResultFilePath").SetValue(e,target,null);
        e.GetType().GetProperty("Handled").SetValue(e,true,null);
        Console.WriteLine("Download started");
    }
    static object Field(Form f,string n){return surface.GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);}
    static async Task<string> Eval(Form f,string js){
        object b=Field(f,"browser");
        return await (Task<string>)b.GetType().GetMethod("ExecuteScriptAsync").Invoke(b,new object[]{js});
    }
    static async Task Until(Form f,string exp){
        for(int k=0;k<250;k++){
            if(await Eval(f,exp)=="true")return;
            await Task.Delay(100);
        }
        throw new Exception(exp+" timeout "+await Eval(f,"document.body.innerText+' '+document.getElementById('log').textContent"));
    }
    static async Task<Form> Create(string n){
        string home=Path.Combine(dir,"web");
        var f=(Form)Activator.CreateInstance(surface,new object[]{Path.Combine(suite,n),home,Path.Combine(home,"Sidewire.html")});
        f.ShowInTaskbar=false;f.Opacity=0;
        var handle=f.Handle;
        if(n=="wv-ra"||n=="wv-rb")SetTestAddress(f,n=="wv-ra"?"127.0.0.2":"127.0.0.3",n=="wv-ra"?"127.0.0.3":"127.0.0.2");
        surface.GetField("background",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(f,true);
        surface.GetMethod("SetVisibleCore",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(f,new object[]{true});
        if(f.Visible)throw new Exception("Startup became visible");
        Console.WriteLine("visible "+f.Visible+" "+f.Handle+" "+System.Threading.SynchronizationContext.Current);
        for(int i=0;i<80;i++){
            if(f.IsDisposed)throw new Exception("Window closed on startup");
            if((bool)Field(f,"loaded"))break;
            await Task.Delay(100);
        }
        for(int i=0;i<2;i++){
            var h=SendMessage(f.Handle,0x7f,new IntPtr(i),IntPtr.Zero);
            if(h==IntPtr.Zero)throw new Exception("Missing window icon");
            var img=Icon.FromHandle(h).ToBitmap();
            Console.WriteLine("WM_GETICON "+i+" "+img.Width);
            img.Save("native-"+i+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
        var tray=(NotifyIcon)Field(f,"tray");
        object w=Field(f,"browser");
        object core=w.GetType().GetProperty("CoreWebView2").GetValue(w,null);
        var download=core.GetType().GetEvent("DownloadStarting");
        download.AddEventHandler(core,Delegate.CreateDelegate(download.EventHandlerType,typeof(NativeCheck).GetMethod("Download")));
        Console.WriteLine("Tray "+tray.Visible+" "+tray.Icon.Width);
        tray.Icon.ToBitmap().Save("native-tray.png",System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine(await Eval(f,"[location.href,document.title,window.isSecureContext,typeof window.showSaveFilePicker,typeof window.RTCPeerConnection,document.getElementById('invite').disabled]"));
        return f;
    }
    static void SetTestAddress(Form f,string local,string peer){
        var field=surface.GetField("testAdapter",BindingFlags.NonPublic|BindingFlags.Instance);
        var card=Activator.CreateInstance(field.FieldType,true);
        field.FieldType.GetField("IP").SetValue(card,System.Net.IPAddress.Parse(local));
        field.FieldType.GetField("Broadcast").SetValue(card,System.Net.IPAddress.Parse(peer));
        field.SetValue(f,card);
    }
    static int Notices(Form f){
        var d=Field(f,"desk");return (int)d.GetType().GetField("notices").GetValue(d);
    }
    static async Task VerifyDesktop(Form f,Form g){
        var root=(string)Field(g,"root");string lnk=Path.Combine(root,"Sidewire.lnk");
        if(!File.Exists(lnk))throw new Exception("no startup shortcut");
        await Until(g,"q('startupToggle').checked&&!q('autoToggle').checked");
        await Eval(g,"q('settingsBtn').click();q('startupToggle').click();q('autoToggle').click()");
        await Until(g,"!q('autoFlag').hidden");
        if(File.Exists(lnk)||!File.Exists(Path.Combine(root,"auto.enabled")))throw new Exception("preferences");
        await Eval(g,"q('startupToggle').click();q('settingsClose').click()");
        await Task.Delay(250);
        if(!File.Exists(lnk))throw new Exception("startup on");
        var closing=new FormClosingEventArgs(CloseReason.UserClosing,false);
        surface.GetMethod("ClosingCheck",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(g,new object[]{g,closing});
        if(!closing.Cancel||g.IsDisposed||g.Visible)throw new Exception("close to tray");
        int before=Notices(g);
        var folder=Path.Combine(root,"Sidewire");
        File.WriteAllText(Path.Combine(folder,"auto.bin"),"untouched");
        await Eval(f,"{const dt=new DataTransfer(),buf=new Uint8Array(5242999);buf.fill(87);dt.items.add(new File([buf],'auto.bin'));q('picker').files=dt.files;q('picker').dispatchEvent(new Event('change'))}");
        await Until(g,"q('entries').innerText.includes('auto (1).bin')");
        await Until(f,"q('tx').hidden");
        var data=File.ReadAllBytes(Path.Combine(folder,"auto (1).bin"));
        if(data.Length!=5242999||!Array.TrueForAll(data,x=>x==87)||File.ReadAllText(Path.Combine(folder,"auto.bin"))!="untouched"||Directory.GetFiles(folder,"*.part").Length!=0||Notices(g)<before+2)throw new Exception("auto receive");
        if(await Eval(f,"q('mode').textContent.includes('DTLS')")=="true"){
            await Eval(f,"{const proto=RTCDataChannel.prototype,orig=proto.send;proto.send=function(v){if(typeof v==='string'&&v.includes('\"cmd\":\"end\"')){const m=JSON.parse(v);m.hash='wrong';v=JSON.stringify(m);proto.send=orig}return orig.call(this,v)};const dt=new DataTransfer();dt.items.add(new File([new Uint8Array(560000)],'broken.bin'));q('picker').files=dt.files;q('picker').dispatchEvent(new Event('change'))}");
            await Until(g,"q('rx').hidden&&q('problem').textContent.length>0");
            await Until(f,"q('tx').hidden");
            for(int i=0;i<50&&Directory.GetFiles(folder,"*.part").Length!=0;i++)await Task.Delay(100);
            if(File.Exists(Path.Combine(folder,"broken.bin"))||Directory.GetFiles(folder,"*.part").Length!=0)throw new Exception("corrupt file saved");
            Console.WriteLine("PASS incorrect digest discarded including temporary file");
        }
        await Eval(g,"q('autoToggle').click()");
        await Until(g,"q('autoFlag').hidden");
        Console.WriteLine("PASS hidden startup, startup shortcut toggle, close, file notifications, auto-receive, no overwrite "+folder);
    }
    static async Task Run(){
        var a=await Create("wv-a");
        var b=await Create("wv-b");
        string by="const q=id=>document.getElementById(id);";
        await Eval(a,by+"q('invite').click()");
        await Eval(b,by+"q('join').click()");
        await Until(a,"q('localCode').value.length>0");
        string offer=await Eval(a,"q('localCode').value");
        await Eval(b,"q('remoteCode').value="+offer+";q('apply').click()");
        await Until(b,"q('localCode').value.length>0");
        string answer=await Eval(b,"q('localCode').value");
        await Eval(a,"q('remoteCode').value="+answer+";q('apply').click()");
        await Transfer(a,b);
        await VerifyDesktop(a,b);
        await Eval(a,"q('leave').click()");
        await Until(b,"!q('start').hidden");
        a.Dispose();b.Dispose();
        a=await Create("wv-ra");b=await Create("wv-rb");
        foreach(var f in new Form[]{a,b}){
            await Eval(f,by);
            await Until(f,"!q('start').hidden");
            SetTestAddress(f,f==a?"127.0.0.2":"127.0.0.3",f==a?"127.0.0.3":"127.0.0.2");
            await Eval(f,"q('clear').click();q('tabVpn').click()");
        }
        foreach(var f in new Form[]{a,b})await Until(f,"!!document.querySelector('.peer.ready button')");
        await Eval(a,"document.querySelector('.peer.ready button').click()");
        await Until(b,"!q('vpnRequest').hidden");
        if(Notices(b)<1)throw new Exception("no request notification");
        await Eval(b,"q('vpnDecline').click()");
        foreach(var f in new Form[]{a,b})await Until(f,"q('vpnRequest').hidden&&!q('vpn').hidden&&!!document.querySelector('.peer.ready button')");
        Console.WriteLine("Request declined; dialing again");
        await Eval(a,"document.querySelector('.peer.ready button').click()");
        await Until(b,"!q('vpnRequest').hidden");
        await Eval(b,"q('vpnAccept').click()");
        await Transfer(a,b);
        await Eval(a,"{const dt=new DataTransfer(),buf=new Uint8Array(12*1048576);buf.fill(125);dt.items.add(new File([buf],'resume.bin'));q('picker').files=dt.files;q('picker').dispatchEvent(new Event('change'))}");
        await Until(b,"!!q('acceptRam')");
        await Eval(b,"q('acceptRam').click()");
        await Until(b,"q('rx').innerText.includes('MiB /')");
        await Eval(a,"window.confirm=()=>true;q('leave').click()");
        await Until(b,"!q('vpn').hidden&&!q('restore').hidden");
        await Until(a,"!q('restore').hidden&&!!document.querySelector('.peer.ready button')");
        await Eval(a,"document.querySelector('.peer.ready button').click()");
        await Until(b,"!q('vpnRequest').hidden");
        await Eval(b,"q('vpnAccept').click()");
        await Until(a,"!!q('resumeTx')");
        await Eval(a,"q('resumeTx').click()");
        await Until(b,"!!q('resumeRx')");
        await Eval(b,"q('resumeRx').click()");
        await Until(a,"q('tx').hidden&&q('entries').innerText.includes('resume.bin')");
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            byte[] data=new byte[12*1048576];for(int i=0;i<data.Length;i++)data[i]=125;
            var expected=BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant();
            await Until(b,"document.querySelector('#entries .entry').title.includes('"+expected+"')");
        }
        Console.WriteLine("PASS native TLS resume 12 MiB and independent SHA-256");
        await VerifyDesktop(a,b);
        await Eval(b,"q('leave').click()");
        foreach(var f in new Form[]{a,b})await Until(f,"!q('vpn').hidden&&!!document.querySelector('.peer.ready button')");
        await Eval(b,"q('autoToggle').click()");
        await Until(b,"!q('autoFlag').hidden");
        int before=Notices(b);
        await Eval(a,"document.querySelector('.peer.ready button').click()");
        await Until(a,"!q('transfer').hidden");
        await Until(b,"!q('transfer').hidden&&q('vpnRequest').hidden");
        if(await Eval(b,"window.sidewirePrepareUpdate()")!="false")throw new Exception("Update during transfer");
        if(Notices(b)<=before||b.Visible)throw new Exception("missing hidden auto-connect notification");
        await Eval(a,"{const dt=new DataTransfer();dt.items.add(new File(['silent-transfer'],'incoming.txt'));q('picker').files=dt.files;q('picker').dispatchEvent(new Event('change'))}");
        await Until(b,"q('entries').innerText.includes('incoming.txt')");
        await Until(a,"q('tx').hidden");
        if(File.ReadAllText(Path.Combine((string)Field(b,"root"),"Sidewire","incoming.txt"))!="silent-transfer")throw new Exception("auto receive mismatch");
        await Eval(b,"q('autoToggle').click()");
        await Until(b,"q('autoFlag').hidden");
        await Eval(b,"q('leave').click()");
        foreach(var f in new Form[]{a,b})await Until(f,"!q('vpn').hidden&&!!document.querySelector('.peer.ready button')");
        await Eval(a,"document.querySelector('.peer.ready button').click()");
        await Until(b,"!q('vpnRequest').hidden&&!q('vpnAccept').hidden&&q('transfer').hidden");
        await Eval(b,"q('vpnDecline').click()");
        Console.WriteLine("PASS hidden Radmin auto connection + notification + automatic file, manual rejection after toggle off");
        foreach(var f in new Form[]{a,b}){
            await Until(f,"!q('vpn').hidden&&q('vpnRequest').hidden");
            await Eval(f,"q('tabDirect').click()");
            await Until(f,"!q('start').hidden&&q('vpn').hidden");
            f.Dispose();
        }
        Console.WriteLine("PASS");
    }
    static async Task Transfer(Form a,Form b){
        await Until(a,"!q('transfer').hidden");
        await Until(b,"!q('transfer').hidden");
        if(await Eval(a,"q('verify').textContent")!=await Eval(b,"q('verify').textContent"))throw new Exception("Peer mismatch");
        foreach(var f in new Form[]{a,b}){
            var g=f==a?b:a;
            await Eval(f,"{const dt=new DataTransfer(),buf=new Uint8Array(2097385);buf.fill(37);dt.items.add(new File([buf],'native.bin'));q('picker').files=dt.files;q('picker').dispatchEvent(new Event('change'))}");
            await Until(g,"!!q('acceptRam')");
            await Eval(g,"q('acceptRam').click()");
            await Until(f,"q('tx').hidden");
            await Until(g,"!!document.querySelector('#entries a')");
            target=Path.GetFullPath("native-test-"+Guid.NewGuid().ToString("N")+".bin");
            await Eval(g,"document.querySelector('#entries a').click()");
            Console.WriteLine(await Eval(g,"document.querySelector('#entries .entry').title"));
            for(int i=0;i<80&&!File.Exists(target);i++)await Task.Delay(100);
            byte[] file=File.ReadAllBytes(target);
            if(file.Length!=2097385||!Array.TrueForAll(file,x=>x==37))throw new Exception("download mismatch");
            Console.WriteLine("Native download byte match "+file.Length);
            File.Delete(target);
            Console.WriteLine(await Eval(g,"[window.sidewirePending(),q('route').textContent]"));
        }
    }
    [STAThread]static void Main(string[] args){
        try{
          Application.ThreadException+=(s,e)=>{Console.WriteLine(e.Exception);Environment.Exit(4);};
          var asm=Assembly.LoadFrom(Path.GetFullPath("../outputs/Sidewire.exe"));
          Type t=asm.GetType("Sidewire");
          var resolve=t.GetMethod("Resolve",BindingFlags.Static|BindingFlags.NonPublic);
          AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>(Assembly)resolve.Invoke(null,new object[]{s,e});
          dir=args[0];
          Type core=Type.GetType("Microsoft.Web.WebView2.Core.CoreWebView2Environment, Microsoft.Web.WebView2.Core",true);
          core.GetMethod("SetLoaderDllFolderPath").Invoke(null,new object[]{Path.Combine(dir,"x64")});
          surface=asm.GetType("SideWindow");
          Application.EnableVisualStyles();
          var timer=new Timer();timer.Interval=100;timer.Tick+=async(s,e)=>{
             timer.Stop();
             try{await Run();Environment.ExitCode=0;}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=2;}
             finally{foreach(Form f in new List<Form>(GetForms())){surface.GetField("safeToClose",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(f,true);f.Close();}Application.ExitThread();}
          };
          timer.Start();Application.Run();
        }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
    }
    static IEnumerable<Form> GetForms(){foreach(Form f in Application.OpenForms)yield return f;}
}
