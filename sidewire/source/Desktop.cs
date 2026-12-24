using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

internal sealed class Desktop : IDisposable {
    readonly string root,shortcut,exe,folder;
    public bool automatic,autostart,lastVpn;
    public string error="";
    public bool IsTest;
    public int notices;
    public string lastNotice="";
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    static string Downloads(){
        var key=new Guid("374DE290-123F-4565-9164-39C4925E467B");IntPtr p;
        if(SHGetKnownFolderPath(ref key,0,IntPtr.Zero,out p)!=0)return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
        try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}
    }
    public Desktop(string data,bool test){
        root=data;IsTest=test;Directory.CreateDirectory(root);
        exe=Application.ExecutablePath;
        folder=Path.Combine(test?root:Downloads(),"Sidewire");
        shortcut=Path.Combine(test?root:Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Sidewire.lnk");
        automatic=File.Exists(Path.Combine(root,"auto.enabled"));
        lastVpn=File.Exists(Path.Combine(root,"radmin.enabled"));
        autostart=File.Exists(shortcut);
        try{
            if(autostart||File.Exists(Path.Combine(root,"startup.enabled"))||!File.Exists(Path.Combine(root,"configured"))){
                Startup(true);
                Flag("configured",true);
            }
        }catch{error="시작프로그램을 등록하지 못했습니다. 설정에서 다시 시도하세요.";}
    }
    void Flag(string name,bool value){
        var path=Path.Combine(root,name);
        if(value)File.WriteAllText(path,"1");else File.Delete(path);
    }
    static object Call(object obj,string name,BindingFlags flag,params object[] args){
        return obj.GetType().InvokeMember(name,flag,null,obj,args);
    }
    void Startup(bool on){
        if(!on){File.Delete(shortcut);Flag("startup.enabled",false);autostart=false;return;}
        object shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=Call(shell,"CreateShortcut",BindingFlags.InvokeMethod,shortcut);
            Call(link,"TargetPath",BindingFlags.SetProperty,exe);
            Call(link,"Arguments",BindingFlags.SetProperty,"--background");
            Call(link,"WorkingDirectory",BindingFlags.SetProperty,Path.GetDirectoryName(exe));
            Call(link,"IconLocation",BindingFlags.SetProperty,exe+",0");
            Call(link,"Save",BindingFlags.InvokeMethod);
            if(!File.Exists(shortcut))throw new IOException();
            Flag("startup.enabled",true);autostart=true;
        }finally{
            if(link!=null)Marshal.FinalReleaseComObject(link);
            if(shell!=null)Marshal.FinalReleaseComObject(shell);
        }
    }
    public string Settings(bool initial){
        var msg=new JavaScriptSerializer().Serialize(new{automatic,autostart,lastVpn,folder,error,initial});
        error="";return "prefs\t-\t"+msg;
    }
    public void Set(string key,bool value){
        try{
            if(key=="auto"){if(value)EnsureFolder();Flag("auto.enabled",value);automatic=value;}
            if(key=="startup"){Startup(value);Flag("configured",true);}
            if(key=="vpn"){Flag("radmin.enabled",value);lastVpn=value;}
            if(key=="folder"){EnsureFolder();if(!IsTest)Process.Start("explorer.exe","\""+folder+"\"");}
        }catch{error="설정을 적용하지 못했습니다. 폴더와 쓰기 권한을 확인하세요.";}
    }
    void EnsureFolder(){
        Directory.CreateDirectory(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException();
    }
    public void Notice(NotifyIcon icon,string type,string info){
        string title=type=="connected"?"라드민 연결 자동 수락":type=="request"?"라드민 연결 요청":type=="file"?"파일 수신 요청":type=="saved"?"파일 저장 완료":type=="failed"?"자동 저장 실패":"Sidewire";
        string body=Regex.Replace(info,@"[\p{Cc}\p{Cf}]"," ").Trim();
        if(body.Length>180)body=body.Substring(0,179)+"…";
        notices++;lastNotice=title;
        if(!IsTest&&icon.Visible){
            try{icon.ShowBalloonTip(10000,title,body.Length==0?title:body,ToolTipIcon.None);}catch{}
        }
    }

    readonly object gate=new object();
    Task pending=Task.FromResult(0);
    bool closed;
    FileStream stream;
    string temp,name,key;
    long length;
    static string SafeName(string raw){
        var s=Regex.Replace(raw,@"[\p{Cc}\p{Cf}<>:""/\\|?*]","_").Trim().TrimEnd('.',' ');
        if(s.Length==0)s="file";
        if(Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)",RegexOptions.IgnoreCase))s="_"+s;
        if(s.Length>150){
            string ext=Path.GetExtension(s);
            s=s.Substring(0,125).TrimEnd(' ','.')+(ext.Length<=24?ext:"");
        }
        return s;
    }
    void Abort(){
        if(stream!=null){try{stream.Dispose();}catch{}stream=null;}
        if(temp!=null){try{File.Delete(temp);}catch{}temp=null;}
        key=null;
    }
    string Execute(string action,string id,string value){
        if(action=="begin"){
            if(stream!=null||!automatic)throw new IOException();
            int cut=value.IndexOf('|');
            if(cut<1||!long.TryParse(value.Substring(0,cut),out length)||length<0)throw new IOException();
            EnsureFolder();
            var drive=new DriveInfo(Path.GetPathRoot(folder));
            if(length>drive.AvailableFreeSpace-64L*1024*1024)throw new IOException();
            name=SafeName(value.Substring(cut+1));
            string target=Path.Combine(folder,".sidewire-"+Guid.NewGuid().ToString("N")+".part");
            stream=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,FileOptions.SequentialScan);
            temp=target;key=id;
        }else if(id!=key)throw new IOException();
        else if(action=="chunk"){
            byte[] data=Convert.FromBase64String(value);
            if(data.Length>262144||stream.Position+data.Length>length)throw new IOException();
            stream.Write(data,0,data.Length);
        }else if(action=="commit"){
            if(stream.Position!=length)throw new IOException();
            stream.Flush(true);stream.Dispose();stream=null;
            // Keep downloaded files marked as Internet-origin attachments.
            Mark(temp);
            string stem=Path.GetFileNameWithoutExtension(name),ext=Path.GetExtension(name);
            for(int n=0;n<10000;n++){
                string candidate=n==0?name:stem+" ("+n+")"+ext;
                string destination=Path.Combine(folder,candidate);
                try{File.Move(temp,destination);temp=null;key=null;return candidate;}
                catch(IOException){if(!File.Exists(destination)&&!Directory.Exists(destination))throw;}
            }
            throw new IOException();
        }else if(action=="abort")Abort();
        else throw new IOException();
        return "";
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path,uint access,int share,IntPtr attrs,int disposition,int flags,IntPtr template);
    static void Mark(string file){
        using(var h=CreateFile(file+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0,IntPtr.Zero)){
            if(h.IsInvalid)throw new IOException();
            using(var output=new FileStream(h,FileAccess.Write)){
                var bytes=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                output.Write(bytes,0,bytes.Length);
            }
        }
    }
    public void Queue(string op,string id,string payload,Action<string> reply){
        lock(gate){
            if(closed)return;
            pending=pending.ContinueWith(delegate(Task t){
                string result;
                try{result="ok|"+Execute(op,id,payload);}
                catch{if(key==id||key==null)Abort();result="error|";}
                reply(result);
            },TaskScheduler.Default);
        }
    }
    public void Reset(){
        lock(gate)pending=pending.ContinueWith(t=>Abort(),TaskScheduler.Default);
    }
    public void Dispose(){lock(gate){closed=true;Reset();}try{pending.Wait(1500);}catch{}}
}
