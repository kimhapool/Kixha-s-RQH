using System;
using System.Linq;
class RosterCheck {
    [MTAThread]static void Main(){
        var card=VpnCard.Detect();
        if(card==null){Console.WriteLine("No active VPN adapter");return;}
        var r=Roster.Read(card);
        Console.WriteLine("VPN adapter {0}, tree={1}, groups={2}, members={3}, unique={4}, aliases={5}",card.Index,r.visible,r.entries.Select(x=>x.group).Distinct().Count(),r.entries.Count,r.entries.Select(x=>x.ip).Distinct().Count(),r.entries.Count(x=>x.ip!=x.name));
    }
}
