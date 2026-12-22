using UnityModManagerNet;
using System;
using System.Runtime.InteropServices;
using System.Threading;



public unsafe class CadenceLink
{
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern IntPtr CreateFileMapping(IntPtr file, IntPtr attr,uint protect,uint hi,uint size,string name);
    [DllImport("kernel32")] static extern IntPtr MapViewOfFile(IntPtr h,uint access,uint hi,uint lo,UIntPtr size);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32")] static extern bool UnmapViewOfFile(IntPtr p);
    [DllImport("kernel32")] static extern bool QueryPerformanceCounter(out long t);
    [DllImport("kernel32")] static extern uint GetCurrentProcessId();
    IntPtr handle;
    byte* p;
    int epoch;
    bool previous, warned;
    double last;
    scrFloor first;
    UnityModManager.ModEntry entry;
    public static bool Load(UnityModManager.ModEntry mod){
        var clock=new CadenceLink{entry=mod};
        mod.OnToggle=(_,enabled)=>{
            if(enabled)clock.Open();else clock.Close();
            return !enabled||clock.p!=null;
        };
        mod.OnLateUpdate=(_,dt)=>clock.LateUpdate();
        mod.OnUnload=_=>{clock.Close();return true;};
        return true;
    }
    void Open(){
        if(p!=null)return;
        const uint bytes=128+250001*16;
        handle=CreateFileMapping(new IntPtr(-1),IntPtr.Zero,4,0,bytes,@"Local\Cadence.UMM."+GetCurrentProcessId());
        if(handle!=IntPtr.Zero) p=(byte*)MapViewOfFile(handle,2,0,0,(UIntPtr)bytes);
        if(p==null){Close();entry.Logger.Error("Clock mapping unavailable");}
    }
    void Close(){
        if(p!=null){*(int*)(p+4)=0; UnmapViewOfFile((IntPtr)p);}
        p=null;
        if(handle!=IntPtr.Zero) CloseHandle(handle);
        handle=IntPtr.Zero;previous=false;
    }
    void LateUpdate(){
        if(p==null) return;
        Interlocked.Increment(ref *(int*)p);
        *(int*)(p+4)=0;
        QueryPerformanceCounter(out *(long*)(p+8));
        try{
            var c=ADOBase.controller;
            var a=ADOBase.conductor;
            var lm=ADOBase.lm;
            if(!c || !a || !lm || !a.song || c.paused ||
              (c.state!=States.Countdown && c.state!=States.PlayerControl && c.state!=States.Checkpoint)){
                previous=false;
                return;
            }
            var floors=lm.listFloors;
            if(floors==null || floors.Count<2 || floors.Count>250001 || a.song.pitch<=0){ previous=false; return; }
            double pos=a.songposition_minusi*1000;
            if(!previous || first!=floors[1] || pos<last-80 || *(int*)(p+20)!=floors.Count){
                first=floors[1]; epoch++; previous=false;
                if(floors[floors.Count-1].entryTime<=0) return;
                for(int i=0;i<floors.Count;i++){
                    var f=floors[i];
                    byte* slot=p+128+16*i;
                    *(double*)slot=f.entryTime*1000;
                    *(int*)(slot+8)=(f.midSpin?1:0)|(f.shouldBeAutoPlayed?2:0)|(f.holdLength>=0?4:0)|(Math.Max(1,f.tapsNeeded)<<8);
                    *(float*)(slot+12)=(float)(90-f.exitangle*180/Math.PI);
                }
                *(int*)(p+16)=epoch;
                *(int*)(p+20)=floors.Count;
                *(double*)(p+40)=a.bpm;
            }
            *(double*)(p+24)=pos;
            *(double*)(p+32)=a.song.pitch;
            *(int*)(p+48)=c.currentSeqID;
            *(int*)(p+4)=1;
            last=pos; previous=true;
        } catch(Exception ex){
            previous=false;
            if(!warned){ entry.Logger.Error(ex.ToString()); warned=true; }
        } finally{ Interlocked.Increment(ref *(int*)p); }
    }
}
