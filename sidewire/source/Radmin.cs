using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

// Only active while the Radmin workspace is selected. No LAN or public fallback.
internal sealed class Radmin : IDisposable {
    const int Port=43867;
    readonly VpnCard card;
    readonly Action<string> emit;
    readonly object gate=new object();
    readonly Dictionary<string,Peer> peers=new Dictionary<string,Peer>();
    readonly Dictionary<string,DateTime> online=new Dictionary<string,DateTime>();
    readonly ConcurrentQueue<string> checks=new ConcurrentQueue<string>();
    readonly HashSet<string> checking=new HashSet<string>();
    readonly HashSet<string> manual=new HashSet<string>();
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly AutoResetEvent refresh=new AutoResetEvent(false);
    readonly string tag=Guid.NewGuid().ToString("N");
    volatile bool closed;
    volatile Roster roster=new Roster();
    int reading;
    int pendingPeers;
    TcpListener listen;
    Socket receiver,sender;
    X509Certificate2 cert;
    string fingerprint;
    Session session;
    string challenge="",previous="";
    bool Test {get{return IPAddress.IsLoopback(card.IP);}}
    static readonly Regex pinFormat=new Regex("^[A-F0-9]{64}$");
    const string proto="SW-RV1";
    sealed class Peer {
        public string pin;
        public DateTime seen;
        public bool busy;
        public bool Alive {get{return (DateTime.UtcNow-seen).TotalSeconds<14;}}
    }
    internal static void Background(ThreadStart run){var thread=new Thread(run);thread.IsBackground=true;thread.Start();}
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    internal static string Pin(X509Certificate value){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(value.GetRawCertData()));}
    static X509Certificate2 Certificate(){
        using(var rsa=new RSACryptoServiceProvider(2048)){
            rsa.PersistKeyInCsp=false;
            var request=new CertificateRequest("CN=Sidewire",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
            using(var issued=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(7))){
                string pass=Guid.NewGuid().ToString("N");
                return new X509Certificate2(issued.Export(X509ContentType.Pfx,pass),pass,X509KeyStorageFlags.UserKeySet);
            }
        }
    }
    public Radmin(VpnCard adapter,Action<string> output){card=adapter;emit=output;}
    void Post(string kind,string payload){if(!closed)emit(kind+"\t"+tag+"\t"+payload);}
    void Fail(string msg){Post("fault",msg);Dispose();}
    void Bind(Socket socket){
        if(!Test)socket.SetSocketOption(SocketOptionLevel.IP,(SocketOptionName)31,IPAddress.HostToNetworkOrder(card.Index));
        socket.Bind(new IPEndPoint(card.IP,0));
    }
    public void Start(){
        try{
            cert=Certificate();fingerprint=Pin(cert);
            if(closed){cert.Dispose();return;}
            listen=new TcpListener(card.IP,Port);listen.ExclusiveAddressUse=true;listen.Start(8);
            receiver=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            receiver.ExclusiveAddressUse=true;
            receiver.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.PacketInformation,true);
            receiver.Bind(new IPEndPoint(Test?card.IP:IPAddress.Any,Port));
            sender=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            sender.EnableBroadcast=true;Bind(sender);
            if(closed)return;
            Background(Receive);Background(Accept);
            if(!Test)for(int n=0;n<4;n++)Background(CheckMembers);
            int iteration=0;
            while(!closed){
                if(!Test){
                    var current=VpnCard.Detect();
                    if(current==null||!current.IP.Equals(card.IP)||current.Index!=card.Index){
                        Fail("라드민 연결이 변경됐습니다. VPN 연결 후 새로고침하세요.");break;
                    }
                    if(iteration%2==0&&Interlocked.CompareExchange(ref reading,1,0)==0)
                        Background(delegate{
                            try{
                                var r=Roster.Read(card);
                                if(!closed){
                                    roster=r;
                                    lock(gate)foreach(var ip in r.entries.Select(x=>x.ip).Distinct().Take(256)){
                                        Peer p;
                                        if((!peers.TryGetValue(ip,out p)||!p.Alive)&&checking.Add(ip))checks.Enqueue(ip);
                                    }
                                    Publish();
                                }
                            }
                            catch{}finally{Interlocked.Exchange(ref reading,0);}
                        });
                }
                previous=challenge;challenge=Guid.NewGuid().ToString("N");
                string probe=proto+"?"+challenge;
                Probe(card.Broadcast,probe);
                var known=new HashSet<string>(roster.entries.Select(x=>x.ip));
                lock(gate){
                    known.UnionWith(manual);
                    known.UnionWith(peers.Keys);
                    foreach(string ip in peers.Where(k=>!k.Value.Alive).Select(k=>k.Key).ToList())peers.Remove(ip);
                }
                foreach(string ip in known.Take(256)){
                    IPAddress dest;
                    if(IPAddress.TryParse(ip,out dest)&&card.Allows(dest))Probe(dest,probe);
                }
                Publish();iteration++;
                if(refresh.WaitOne(iteration==1?1500:4500))iteration=0;
            }
        }catch(SocketException e){
            if(!closed)Fail("라드민 포트를 열 수 없습니다 ("+e.ErrorCode+"). 다른 Sidewire 창에서 라드민 모드가 켜져 있는지 확인하세요.");
        }catch(Exception e){if(!closed)Fail("라드민 연결 준비 실패 · "+e.GetType().Name);}
        finally{Dispose();}
    }
    void CheckMembers(){
        while(!closed){
            string ip;
            if(!checks.TryDequeue(out ip)){Thread.Sleep(250);continue;}
            try{
                if(!roster.entries.Any(e=>e.ip==ip))continue;
                if(Presence.Responds(card,IPAddress.Parse(ip))){
                    lock(gate)online[ip]=DateTime.UtcNow;
                    Publish();
                }
            }catch{}finally{lock(gate)checking.Remove(ip);}
        }
    }
    void Probe(IPAddress dest,string payload){
        if(closed)return;
        try{sender.SendTo(Encoding.ASCII.GetBytes(payload),new IPEndPoint(dest,Port));}catch{}
    }
    void Receive(){
        var buffer=new byte[240];EndPoint peer=new IPEndPoint(IPAddress.Any,0);
        var rate=new Dictionary<string,DateTime>();
        while(!closed){
            try{
                SocketFlags flags=SocketFlags.None;IPPacketInformation info;
                int n=receiver.ReceiveMessageFrom(buffer,0,buffer.Length,ref flags,ref peer,out info);
                if(!Test&&info.Interface!=card.Index)continue;
                var from=((IPEndPoint)peer).Address;
                if(!card.Allows(from))continue;
                string ip=from.ToString(),msg=Encoding.ASCII.GetString(buffer,0,n);
                if(msg.StartsWith(proto+"?",StringComparison.Ordinal)&&msg.Length==proto.Length+33){
                    string token=msg.Substring(proto.Length+1);Guid g;
                    if(!Guid.TryParseExact(token,"N",out g))continue;
                    DateTime last;
                    if(rate.TryGetValue(ip,out last)&&(DateTime.UtcNow-last).TotalMilliseconds<600)continue;
                    if(rate.Count>=1024)rate.Clear();
                    rate[ip]=DateTime.UtcNow;
                    bool busy,known;
                    lock(gate){busy=session!=null;known=peers.ContainsKey(ip);}
                    Probe(from,proto+"!"+token+"|"+fingerprint+"|"+(busy?"1":"0"));
                    if(!known&&challenge.Length==32)Probe(from,proto+"?"+challenge);
                    continue;
                }
                if(!msg.StartsWith(proto+"!",StringComparison.Ordinal))continue;
                string[] fields=msg.Substring(proto.Length+1).Split('|');
                if(fields.Length!=3||fields[0].Length!=32||(fields[0]!=challenge&&fields[0]!=previous)||!pinFormat.IsMatch(fields[1]))continue;
                bool updated;
                lock(gate){
                    Peer p;
                    if(!peers.TryGetValue(ip,out p)&&peers.Count>=256)continue;
                    updated=p==null||p.pin!=fields[1]||p.busy!=(fields[2]=="1");
                    peers[ip]=new Peer{seen=DateTime.UtcNow,pin=fields[1],busy=fields[2]=="1"};
                }
                if(updated)Publish();
            }catch(ObjectDisposedException){return;}catch(SocketException e){if(closed)return;if(e.SocketErrorCode!=SocketError.MessageSize)Thread.Sleep(50);}
            catch(Exception){if(closed)return;}
        }
    }
    void Publish(){
        lock(gate){
            if(closed)return;
            var r=roster;
            foreach(var ip in online.Where(k=>(DateTime.UtcNow-k.Value).TotalSeconds>=14).Select(k=>k.Key).ToList())online.Remove(ip);
            var keys=new HashSet<string>(r.entries.Select(e=>e.ip).Where(online.ContainsKey));
            keys.UnionWith(peers.Where(k=>k.Value.Alive).Select(k=>k.Key));
            var rows=keys.Select(ip=>{
                Peer p;bool seen=peers.TryGetValue(ip,out p)&&p.Alive;
                var members=r.entries.Where(x=>x.ip==ip).ToArray();
                return new {ip=ip,name=members.Length>0?members[0].name:"Sidewire "+ip.Substring(ip.LastIndexOf('.')+1),
                    groups=members.Select(x=>x.group).Where(x=>x.Length!=0).Distinct().ToArray(),
                    state=seen?(p.busy?"busy":"ready"):"online",manual=manual.Contains(ip)};
            }).ToArray();
            Post("list",json.Serialize(new {self=r.self,ip=card.IP.ToString(),tree=r.visible,rows=rows}));
        }
    }
    void Accept(){
        while(!closed){
            try{
                var tcp=listen.AcceptTcpClient();var who=((IPEndPoint)tcp.Client.RemoteEndPoint).Address;
                if(!card.Allows(who)){tcp.Close();continue;}
                if(Interlocked.Increment(ref pendingPeers)>4){Interlocked.Decrement(ref pendingPeers);tcp.Close();continue;}
                Background(delegate{
                    try{
                        tcp.NoDelay=true;tcp.ReceiveTimeout=tcp.SendTimeout=9000;
                        using(var timeout=new Timer(_=>tcp.Close(),null,10000,Timeout.Infinite)){
                            var ssl=new SslStream(tcp.GetStream(),false);
                            ssl.AuthenticateAsServer(cert,false,SslProtocols.Tls12,false);
                            if(Encoding.ASCII.GetString(Session.Read(ssl,proto.Length))!=proto)throw new InvalidDataException();
                            var s=new Session(this,tcp,who.ToString(),true);
                            lock(gate){
                                if(closed||session!=null){ssl.WriteByte(2);tcp.Close();return;}
                                session=s;
                            }
                            timeout.Change(Timeout.Infinite,Timeout.Infinite);
                            s.Incoming(ssl);
                        }
                    }catch{tcp.Close();}finally{Interlocked.Decrement(ref pendingPeers);}
                });
            }catch{if(!closed)Thread.Sleep(150);}
        }
    }
    public void Handle(string action,string sid,string data){
        if(closed)return;
        if(action=="refresh"){refresh.Set();return;}
        if(action=="add"||action=="dial"){
            IPAddress address;
            if(!IPAddress.TryParse(data,out address)||address.ToString()!=data||!card.Allows(address)){
                Post("error","자신을 제외한 같은 라드민 망의 IPv4 주소를 입력하세요.");return;
            }
            lock(gate){
                if(action=="add"){
                    if(manual.Count>=32){Post("error","추가 주소는 32개까지 확인할 수 있습니다.");return;}
                    manual.Add(data);refresh.Set();return;
                }
                Peer p;
                if(session!=null||!peers.TryGetValue(data,out p)||!p.Alive||p.busy){
                    Post("error","지금 연결할 수 없습니다. 목록을 새로고침하세요.");refresh.Set();return;
                }
                var s=session=new Session(this,new TcpClient(AddressFamily.InterNetwork),data,false);
                Post("calling",s.id+"|"+data);Background(()=>s.Dial(address,p.pin));return;
            }
        }
        Session active;
        lock(gate)active=session;
        if(active!=null&&active.id==sid)active.Handle(action,data);
    }
    public void Dispose(){
        closed=true;refresh.Set();
        try{if(listen!=null)listen.Stop();}catch{}
        try{if(receiver!=null)receiver.Close();}catch{}
        try{if(sender!=null)sender.Close();}catch{}
        if(session!=null)session.Stop("");
        if(cert!=null)cert.Dispose();
    }
    sealed class Session {
        internal readonly string id=Guid.NewGuid().ToString("N");
        readonly Radmin owner;
        readonly TcpClient tcp;
        readonly string peer;
        readonly bool inbound;
        readonly BlockingCollection<byte[]> outbound=new BlockingCollection<byte[]>(384);
        readonly SemaphoreSlim credit=new SemaphoreSlim(96,96);
        readonly ManualResetEventSlim decision=new ManualResetEventSlim(false);
        SslStream ssl;
        volatile bool accepted,ready;
        int ended;
        public Session(Radmin parent,TcpClient client,string address,bool incoming){owner=parent;tcp=client;peer=address;inbound=incoming;}
        void Post(string kind,string value){if(ended==0)owner.Post(kind,id+"|"+value);}
        public static byte[] Read(Stream input,int count){
            var b=new byte[count];int pos=0;
            while(pos<count){int n=input.Read(b,pos,count-pos);if(n==0)throw new EndOfStreamException();pos+=n;}
            return b;
        }
        internal void Dial(IPAddress address,string pin){
            try{
                owner.Bind(tcp.Client);tcp.NoDelay=true;tcp.ReceiveTimeout=tcp.SendTimeout=12000;
                using(var deadline=new Timer(_=>tcp.Close(),null,12000,Timeout.Infinite)){
                    tcp.Connect(address,Port);
                    ssl=new SslStream(tcp.GetStream(),false,(s,cert,chain,errors)=>cert!=null&&Pin(cert)==pin);
                    ssl.AuthenticateAsClient("Sidewire",null,SslProtocols.Tls12,false);
                    ssl.Write(Encoding.ASCII.GetBytes(proto));
                }
                tcp.ReceiveTimeout=55000;
                int result=ssl.ReadByte();
                if(result!=1){Stop(result==2?"상대방이 다른 연결을 사용 중입니다.":"상대방이 요청을 거절했거나 응답 시간이 지났습니다.");return;}
                Open(pin);
            }catch{Stop("연결을 열지 못했습니다. 상대방의 라드민 모드와 방화벽 허용 상태를 확인하세요.");}
        }
        internal void Incoming(SslStream channel){
            ssl=channel;
            try{
                Post("request",peer);
                Background(delegate{
                    try{
                        for(int n=0;n<90&&!decision.Wait(500);n++){
                            if(tcp.Client.Poll(0,SelectMode.SelectRead)&&tcp.Available==0){
                                Stop("상대방이 요청을 취소했습니다.");return;
                            }
                        }
                        bool ok=decision.IsSet&&accepted;
                        if(ended!=0)return;
                        ssl.WriteByte(ok?(byte)1:(byte)0);
                        if(!ok){Stop("연결 요청이 종료됐습니다.");return;}
                        Open(owner.fingerprint);
                    }catch{Stop("상대방과 연결이 종료됐습니다.");}
                });
            }catch{Stop("연결을 시작할 수 없습니다.");}
        }
        void Open(string pin){
            var mine=Guid.NewGuid().ToByteArray();
            ssl.Write(mine);var theirs=Read(ssl,16);
            string token=pin+(inbound?Hex(mine)+Hex(theirs):Hex(theirs)+Hex(mine));
            string code;
            using(var sha=SHA256.Create())code=Hex(sha.ComputeHash(Encoding.ASCII.GetBytes(token))).Substring(0,8);
            tcp.ReceiveTimeout=65000;tcp.SendTimeout=30000;
            if(ended!=0)return;
            ready=true;Post("connected",peer+"|"+code);
            Background(WriteLoop);Background(ReadLoop);
        }
        public void Handle(string cmd,string data){
            if(ended!=0)return;
            if(cmd=="hang"){Stop("연결 종료");return;}
            if(inbound&&!decision.IsSet&&(cmd=="yes"||cmd=="no")){accepted=cmd=="yes";decision.Set();return;}
            if(!ready)return;
            if(cmd=="credit"){if(credit.CurrentCount<96)credit.Release();return;}
            if(cmd!="data"&&cmd!="text")return;
            try{
                byte[] dataBytes=cmd=="data"?Convert.FromBase64String(data):Encoding.UTF8.GetBytes(data);
                if(dataBytes.Length<1||dataBytes.Length>32768)throw new InvalidDataException();
                var frame=new byte[dataBytes.Length+3];frame[0]=cmd=="data"?(byte)1:(byte)2;
                frame[1]=(byte)(dataBytes.Length>>8);frame[2]=(byte)dataBytes.Length;
                Buffer.BlockCopy(dataBytes,0,frame,3,dataBytes.Length);
                if(!outbound.TryAdd(frame))Stop("전송 대기열이 가득 찼습니다. 다시 연결하세요.");
            }catch{Stop("전송 데이터 오류");}
        }
        void WriteLoop(){
            try{
                while(ended==0){
                    byte[] packet;
                    if(!outbound.TryTake(out packet,10000))packet=new byte[3];
                    if(ended!=0)return;
                    ssl.Write(packet);
                    if(packet[0]==1)Post("sent",(packet.Length-3).ToString());
                }
            }catch{Stop("라드민 전송 연결이 끊겼습니다.");}
        }
        void ReadLoop(){
            try{
                while(ended==0){
                    var header=Read(ssl,3);int len=(header[1]<<8)|header[2];
                    if(header[0]==0&&len==0)continue;
                    if(header[0]<1||header[0]>2||len<1||len>32768||(header[0]==2&&len>8192))throw new InvalidDataException();
                    if(!credit.Wait(60000))throw new TimeoutException();
                    var data=Read(ssl,len);
                    if(header[0]==1)Post("data",Convert.ToBase64String(data));else Post("text",Encoding.UTF8.GetString(data));
                }
            }catch{Stop("상대방과 라드민 연결이 종료됐습니다.");}
        }
        public void Stop(string reason){
            if(Interlocked.Exchange(ref ended,1)!=0)return;
            decision.Set();outbound.CompleteAdding();tcp.Close();
            lock(owner.gate){if(owner.session==this){owner.session=null;owner.Post("ended",id+"|"+reason);owner.refresh.Set();}}
        }
    }
}
