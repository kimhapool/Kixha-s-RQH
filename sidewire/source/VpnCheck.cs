using System;
using System.Threading;
using System.Net;
using System.Reflection;
using System.Net.Sockets;
class VpnCheck {
    static int Main(){
        var real=VpnCard.Detect();
        if(real!=null){
            var r=new Radmin(real,Console.WriteLine);
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp)){
                typeof(Radmin).GetMethod("Bind",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(r,new object[]{socket});
                Console.WriteLine("Real Radmin egress socket bound, no packets sent.");
            }
            r.Dispose();
        }
        Radmin a=null,b=null;
        var found=new ManualResetEventSlim(false);
        var ok=new ManualResetEventSlim(false);
        var x=IPAddress.Parse("127.0.0.1");var y=IPAddress.Parse("127.0.0.3");
        var testCard=new VpnCard{IP=x,Broadcast=y};
        if(!Presence.Responds(testCard,y)||Presence.Responds(testCard,x))throw new Exception("presence response");
        string snapshot="";
        using(var check=new Radmin(testCard,s=>snapshot=s)){
            var priv=BindingFlags.Instance|BindingFlags.NonPublic;
            var list=(Roster)typeof(Radmin).GetField("roster",priv).GetValue(check);
            list.entries.Add(new Roster.Member{name="online",ip=y.ToString(),group="A"});
            list.entries.Add(new Roster.Member{name="online",ip=y.ToString(),group="B"});
            list.entries.Add(new Roster.Member{name="offline",ip="127.0.0.4",group="B"});
            var presence=(System.Collections.Generic.Dictionary<string,DateTime>)typeof(Radmin).GetField("online",priv).GetValue(check);
            var publish=typeof(Radmin).GetMethod("Publish",priv);
            presence[y.ToString()]=DateTime.UtcNow;
            publish.Invoke(check,null);
            if(snapshot.Contains("offline")||!snapshot.Contains("\"state\":\"online\"")||!snapshot.Contains("[\"A\",\"B\"]"))throw new Exception("filter or merge");
            presence[y.ToString()]=DateTime.UtcNow.AddSeconds(-15);
            publish.Invoke(check,null);
            if(!snapshot.Contains("\"rows\":[]"))throw new Exception("expiry");
            Console.WriteLine("PASS echo, online-only, merge, expiry");
        }
        a=new Radmin(new VpnCard{IP=x,Broadcast=y},s=>{
            Console.WriteLine("A "+s);
            if(s.StartsWith("list")&&s.Contains("ready"))found.Set();
            if(s.StartsWith("connected"))a.Handle("text",s.Split('\t')[2].Split('|')[0],"Hello");
        });
        b=new Radmin(new VpnCard{IP=y,Broadcast=x},s=>{
            Console.WriteLine("B "+s);
            if(s.StartsWith("request"))b.Handle("yes",s.Split('\t')[2].Split('|')[0],"");
            if(s.StartsWith("text")&&s.EndsWith("Hello"))ok.Set();
        });
        Radmin.Background(a.Start);Radmin.Background(b.Start);
        if(!found.Wait(8000))return 1;
        a.Handle("dial","",y.ToString());
        bool success=ok.Wait(8000);
        a.Dispose();b.Dispose();
        return success?0:2;
    }
}
