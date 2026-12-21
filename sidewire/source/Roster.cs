using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;

internal sealed class VpnCard {
    public IPAddress IP,Broadcast;
    public int Index;
    public static VpnCard Detect(){
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up ||
               nic.Description.IndexOf("Radmin VPN",StringComparison.OrdinalIgnoreCase)<0)continue;
            var props=nic.GetIPProperties();
            foreach(var u in props.UnicastAddresses){
                if(u.Address.AddressFamily!=AddressFamily.InterNetwork||u.Address.GetAddressBytes()[0]!=26)continue;
                byte[] b=u.Address.GetAddressBytes(),mask=u.IPv4Mask.GetAddressBytes();
                for(int i=0;i<4;i++)b[i]=(byte)(b[i]|~mask[i]);
                return new VpnCard{IP=u.Address,Broadcast=new IPAddress(b),Index=props.GetIPv4Properties().Index};
            }
        }
        return null;
    }
    public bool Allows(IPAddress address) {
        if(address==null||address.AddressFamily!=AddressFamily.InterNetwork||IP.Equals(address))return false;
        if(IPAddress.IsLoopback(IP))return IPAddress.IsLoopback(address)&&Broadcast.Equals(address);
        if(Broadcast.Equals(address))return false;
        return address.GetAddressBytes()[0]==IP.GetAddressBytes()[0]&&!address.Equals(new IPAddress(new byte[]{IP.GetAddressBytes()[0],0,0,0}));
    }
}
internal sealed class Roster {
    public sealed class Member {
        public string name,ip,group;
    }
    public readonly List<Member> entries=new List<Member>();
    public string self="";
    public bool visible;
    static readonly Regex vpnIP=new Regex(@"(?<![\d.])26(?:\.\d{1,3}){3}(?![\d.])");
    delegate bool EnumProc(IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    static string Short(string value) {
        string s=Regex.Replace(value??"",@"[\x00-\x1f\u202a-\u202e\u2066-\u2069]","").Trim();
        return s.Length>96?s.Substring(0,96):s;
    }
    // Read only the network list and local alias that Radmin exposes to assistive tools.
    public static Roster Read(VpnCard card){
        var empty=new Roster();
        var ids=new HashSet<int>();
        foreach(var p in Process.GetProcessesByName("RvRvpnGui"))using(p)ids.Add(p.Id);
        if(ids.Count==0)return empty;
        var handles=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr l){int id;GetWindowThreadProcessId(h,out id);if(ids.Contains(id))handles.Add(h);return true;},IntPtr.Zero);
        foreach(var h in handles){
            try{
                var root=AutomationElement.FromHandle(h);
                if(root==null||root.Current.AutomationId!="MainWindow")continue;
                var roster=new Roster();
                var req=new CacheRequest();
                req.Add(AutomationElement.NameProperty);
                req.Add(AutomationElement.AutomationIdProperty);
                req.AutomationElementMode=AutomationElementMode.None;
                var group="";var name="";
                using(req.Activate()){
                    var nodes=root.FindAll(TreeScope.Descendants,Condition.TrueCondition);
                    foreach(AutomationElement el in nodes){
                        string key=el.Cached.AutomationId??"";
                        if(key.EndsWith(".userInfoWidget.LAlias"))roster.self=Short(el.Cached.Name);
                        if(!key.Contains(".pageNetworksTree"))continue;
                        roster.visible=true;
                        if(key.EndsWith(".NetworkWidget.NetworkName"))group=Short(el.Cached.Name);
                        if(key.EndsWith(".CNodeWidget"))name="";
                        if(key.EndsWith(".CNodeWidget.NodeName"))name=Short(el.Cached.Name);
                        if(!key.EndsWith(".CNodeWidget.AddressWidget"))continue;
                        var text=vpnIP.Match(el.Cached.Name??"").Value;
                        IPAddress ip;
                        if(IPAddress.TryParse(text,out ip)&&card.Allows(ip))
                            roster.entries.Add(new Member{ip=ip.ToString(),name=name.Length>0?name:text,group=group});
                    }
                }
                if(roster.visible)return roster;
            }catch(Exception){}
        }
        return empty;
    }
}

// Only check an individual address returned by the local Radmin member list.
internal static class Presence {
    [DllImport("iphlpapi.dll")] static extern IntPtr IcmpCreateFile();
    [DllImport("iphlpapi.dll")] static extern bool IcmpCloseHandle(IntPtr handle);
    [DllImport("iphlpapi.dll")] static extern uint IcmpSendEcho2Ex(IntPtr handle, IntPtr evt, IntPtr callback, IntPtr context,
        uint source, uint destination, byte[] data, ushort length, IntPtr options, IntPtr reply, uint size, uint timeout);
    internal static bool Responds(VpnCard card,IPAddress address){
        if(!card.Allows(address))return false;
        var handle=IcmpCreateFile();
        if(handle==IntPtr.Zero||handle==new IntPtr(-1))return false;
        var reply=Marshal.AllocHGlobal(256);
        try{
            var target=BitConverter.ToUInt32(address.GetAddressBytes(),0);
            uint count=IcmpSendEcho2Ex(handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,
                BitConverter.ToUInt32(card.IP.GetAddressBytes(),0),target,new byte[]{83,87},2,IntPtr.Zero,reply,256,1100);
            return count>0 && Marshal.ReadInt32(reply,4)==0 && unchecked((uint)Marshal.ReadInt32(reply))==target;
        }finally{Marshal.FreeHGlobal(reply);IcmpCloseHandle(handle);}
    }
}
