using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
class UpdateCheck {
    static int Main(string[] args){
        try{
            bool online=Array.IndexOf(args,"--online")>=0;
            string json=online?Encoding.UTF8.GetString(Updater.Fetch("update.json",8192)):File.ReadAllText("update.json");
            var feed=Updater.Parse(json);
            if(online){
                var next=Updater.Check();
                bool newer=new Version(feed.version)>Updater.Current;
                if(newer!=(next!=null)||newer&&next.Info.version!=feed.version)throw new Exception("Update selection failed");
                Console.WriteLine("Installed "+Updater.Current+" -> "+(newer?"downloaded "+next.Info.version:"current"));
            }
            var bytes=online?Updater.Fetch("Sidewire.msi",32*1024*1024):File.ReadAllBytes("../outputs/Sidewire-"+feed.version+".msi");
            Updater.Verify(new MemoryStream(bytes),feed);
            bool bad=false;
            try{Updater.Parse(json.Replace(feed.version,"9.99.99"));}catch(CryptographicException){bad=true;}
            if(!bad)throw new Exception("Accepted wrong version");
            bytes[10]^=1;
            try{Updater.Verify(new MemoryStream(bytes),feed);throw new Exception("Accepted wrong bytes");}catch(InvalidDataException){}
            Console.WriteLine("PASS "+feed.version+" signature, MSI, invalid version + altered file rejected; online="+online);
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
