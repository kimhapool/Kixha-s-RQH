using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class Updater {
    const string Base="https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/sidewire/";
    static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string Installed=Path.Combine(Local,"Programs","Sidewire","Sidewire.exe");
    internal static readonly string Cache=Path.Combine(Local,"Sidewire","Updates");
    internal static readonly Version Current=new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
    internal sealed class Release {
        public string version {get;set;}
        public string sha256 {get;set;}
        public string signature {get;set;}
    }
    internal static Release Parse(string json){
        var item=new JavaScriptSerializer{MaxJsonLength=8192,RecursionLimit=3}.Deserialize<Release>(json);
        if(item==null||!Regex.IsMatch(item.sha256??"",@"\A[0-9A-F]{64}\z")||
            !Regex.IsMatch(item.version??"",@"\A[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}\z"))throw new InvalidDataException();
        var body=Encoding.ASCII.GetBytes("Sidewire-MSI-v1\n"+item.version+"\n"+item.sha256);
        using(var rsa=new RSACng())
        using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("UpdatePublic.xml"))){
            rsa.FromXmlString(input.ReadToEnd());
            if(!rsa.VerifyData(body,Convert.FromBase64String(item.signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
                throw new CryptographicException("Invalid update signature");
        }
        return item;
    }
    internal static void Verify(Stream stream,Release item){
        using(var hash=SHA256.Create())
            if(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","")!=item.sha256)throw new InvalidDataException("MSI hash mismatch");
    }
    internal static byte[] Fetch(string name,int limit){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
        var req=(HttpWebRequest)WebRequest.Create(Base+name);
        req.UserAgent="Sidewire/"+Current;
        req.AllowAutoRedirect=false;req.Timeout=20000;req.ReadWriteTimeout=30000;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using(var response=(HttpWebResponse)req.GetResponse()){
            if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new IOException();
            using(var src=response.GetResponseStream())
            using(var dest=new MemoryStream()){
                var buf=new byte[32768];int n;
                while((n=src.Read(buf,0,buf.Length))>0){
                    if(dest.Length+n>limit)throw new IOException();
                    dest.Write(buf,0,n);
                }
                return dest.ToArray();
            }
        }
    }
    internal sealed class Download {
        public Release Info;
        public byte[] Bytes;
    }
    internal static Download Check(){
        var release=Parse(Encoding.UTF8.GetString(Fetch("update.json",8192)));
        if(new Version(release.version)<=Current)return null;
        var package=Fetch("Sidewire.msi",32*1024*1024);
        using(var s=new MemoryStream(package))Verify(s,release);
        return new Download{Info=release,Bytes=package};
    }
    internal static void Install(Download download,bool hidden){
        Directory.CreateDirectory(Cache);
        string path=Path.Combine(Cache,"Sidewire-"+download.Info.version+"-"+Guid.NewGuid().ToString("N")+".msi");
        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            output.Write(download.Bytes,0,download.Bytes.Length);
        using(var input=File.OpenRead(path)){
            Verify(input,download.Info);
            var args="/i \""+path+"\" /passive /norestart SIDEWIRERESTART="+(hidden?"2":"1")+" /L*v \""+Path.Combine(Cache,"install.log")+"\"";
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),args){UseShellExecute=false};
            using(var installer=Process.Start(start)){
                if(installer==null)throw new IOException();
            }
        }
    }
}
