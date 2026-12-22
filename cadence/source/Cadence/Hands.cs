using System.Windows.Input;

namespace Cadence;

public enum StrokeMode { Paired, Alternating, Rolls }

public static class Hands {
    // Each hand is indexed from the centre outwards. Slots 4..7 are on the second row.
    public static readonly Key[] Default=[Key.F,Key.D,Key.S,Key.A,Key.V,Key.C,Key.X,Key.Z,
        Key.J,Key.K,Key.L,Key.OemSemicolon,Key.M,Key.OemComma,Key.OemPeriod,Key.OemQuestion];

    public static int Width(double bpm)=>bpm switch{
        <=1000.000001=>2, <=1450=>4, <1900=>6, <=2600=>8, <=3200=>10, <=3650=>12, <3999.99=>14, _=>16
    };

    // A preference for spreading slow patterns, never a deadline for the player.
    const double ComfortableGap=60000d/500;
    public const double TwoKeyMs=150;

    public const int DefaultLength=2;
    // At 800–900 BPM the original two-key press was 38 ms before scaling.
    const double BasePressMs=38;
    static readonly int[] Full=[3,7,2,6,1,5,0,4], Outer=[3,7,2,6,1,0],
        Inner=[3,2,1,5,0,4], Ten=[3,2,1,0,4], Fourteen=[3,2,6,1,5,0,4];
    static int[] Sweep(int half,bool outer)=>half switch{
        8=>Full,7=>Fourteen,6=>outer?Outer:Inner,_=>Ten
    };

    static int Finger(int rank,int half){
        return half<=4?half-1-rank:Sweep(half,false)[rank];
    }

    public static Hit[] Plan(Note[] notes,bool snow,double rate,int limit,
        StrokeMode mode=StrokeMode.Paired,int length=DefaultLength,Key[] keys=null){
        if(notes.Length==0)return [];
        if(rate<=0||!double.IsFinite(rate)||limit<2||limit>16||limit%2!=0)throw new ArgumentOutOfRangeException();
        length=Math.Clamp(length,1,5);
        var hits=new List<Hit>(notes.Length);
        var previousHit=Enumerable.Repeat(-1,16).ToArray();
        var reserved=Enumerable.Repeat(double.NegativeInfinity,16).ToArray();
        var widths=new int[notes.Length];
        double Gap(int i)=>i<=0||i>=notes.Length?1e9:(notes[i].Time-notes[i-1].Time)/rate;

        // An accent occupies one hand turn. A subdivision inside a stream stays in the roll.
        bool Accent(int j){
            double gap=Gap(j), neighbours=Math.Min(Gap(j-1),Gap(j+1));
            return gap<.05||gap<=22&&neighbours>=gap*1.95&&(neighbours>=36||gap<11);
        }
        double Pulse(int j)=>Accent(j)?Math.Min(Gap(j-1),Gap(j+1)):Gap(j);
        for(int i=0;i<notes.Length;i++){
            double interval=Math.Min(Pulse(i),Pulse(i+1));
            int width=Width(60000/Math.Max(.001,interval));
            // Use a second row only for sustained speed. Short fills continue the top-row cycle.
            if(width>8){
                int run=0;
                for(int j=i;j>0&&j>i-4&&Pulse(j)<23.08;j--)run++;
                for(int j=i+1;j<notes.Length&&j<=i+4&&Pulse(j)<23.08;j++)run++;
                if(run<4)width=8;
            }
            widths[i]=Math.Min(limit,width);
        }
        for(int i=1;i<notes.Length-1;i++)
            if(widths[i-1]==widths[i+1]&&Gap(i)>0&&Gap(i+1)>0)widths[i]=widths[i-1];

        // Bridge brief subdivisions in a dense phrase, then return to the top
        // row as soon as the slower tempo settles. Never expand an isolated accent.
        if(limit==16){
            int cycleEnd=0,lastDense=-16;
            for(int i=0;i<notes.Length;i++){
                if(Gap(i)>34||widths[i]<8||notes[i].Hold>0||notes[i].Taps!=1){
                    cycleEnd=0;lastDense=-16;
                }
                if(widths[i]==16){
                    if(i>=cycleEnd)cycleEnd=i+16;
                    lastDense=i;
                }else if(i<cycleEnd||i-lastDense<=3)widths[i]=16;
            }
        }

        // Fit complete strokes before picking the first finger. A six-note ending
        // needs three mirrored fingers, even if its opening interval suggests eight keys.
        var restart=new bool[notes.Length];
        bool Plain(int i)=>notes[i].Taps==1&&notes[i].Hold<=0;
        for(int start=0;start<notes.Length;){
            if(!Plain(start)||Accent(start+1)){
                start+=Plain(start)&&Accent(start+1)&&Plain(start+1)?2:1;
                continue;
            }
            int end=start+1;
            while(end<notes.Length&&Plain(end)&&!Accent(end+1)&&!Accent(end)&&Gap(end)<58)end++;
            int cursor=start;
            while(cursor<end){
                int width=widths[cursor];
                int left=end-cursor;
                if(left<=8){
                    int widest=width;
                    for(int j=cursor+1;j<end;j++)widest=Math.Max(widest,widths[j]);
                    int fit=(left+1)&~1;
                    if(left>=3&&widest>=fit){
                        Array.Fill(widths,fit,cursor,left);
                        restart[cursor]=true;
                        break;
                    }
                }
                if(width<4||width>end-cursor)break;
                // Keep the phase of a stream that changes speed partway through a cycle.
                int next=cursor+width;
                for(int j=cursor+1;j<next;j++)if(widths[j]!=width){next=end;break;}
                cursor=next;
            }
            start=end;
        }

        int rank=0,lastHalf=0,roll=0;
        bool right=snow, second=false;
        bool Available(int key,double at)=>reserved[key]<=at;
        bool Rested(int key,double at)=>previousHit[key]<0||
            at-hits[previousHit[key]].Time>=(ComfortableGap-1e-6)*rate;
        int Slot(int f,bool hand)=>(hand?8:0)+f;
        void Shorten(int j,double until){
            var old=hits[j];
            if(old.Time+old.Duration>until)hits[j]=old with{Duration=Math.Max(0,until-old.Time)};
        }
        void Emit(int i,double at,int key){
            var n=notes[i];
            int prev=previousHit[key];
            if(prev>=0&&!hits[prev].IsHold){
                // Trim the tail retroactively. A long release must never reroute a finger.
                double delta=at-hits[prev].Time;
                Shorten(prev,at-Math.Min(6*rate,delta*.2));
            }
            double duration=n.Hold>0?n.Hold:BasePressMs*rate*length;
            bool capped=n.Hold<=0&&widths[i]==2;
            if(capped)duration=Math.Min(duration,TwoKeyMs*rate);
            reserved[key]=n.Hold>0?at+n.Hold:Math.BitIncrement(at);
            previousHit[key]=hits.Count;
            hits.Add(new(n.Floor,at,duration,key){IsHold=n.Hold>0,TwoKey=capped});
        }

        int Find(int preferred,int half,bool firstRight,bool pair,double at,double other){
            int target=Finger(preferred,half),fallback=-1;
            for(int k=0;k<limit/2;k++){
                int f=k<=target?target-k:k;
                int a=Slot(f,firstRight),b=Slot(f,!firstRight);
                if(!Available(a,at)||pair&&!Available(b,other))continue;
                if(half>=4||Rested(a,at)&&(!pair||Rested(b,other)))return f;
                if(fallback<0)fallback=f;
            }
            // At the configured key limit, keep the beat instead of blocking the map.
            return fallback;
        }
        // Read a dense run once, so a 12-note ending can use all eight top keys
        // and four lower keys instead of cutting off a 16-note sweep at column three.
        var dense=new int[notes.Length];
        for(int j=notes.Length-1;j>=0;j--){
            if(!Plain(j))continue;
            dense[j]=1;
            if(j+1<notes.Length&&Gap(j+1)<=23.08&&
               (!Accent(j+1)||Gap(j+1)<.05))dense[j]+=dense[j+1];
        }

        bool outerNext=true;
        bool TrySweep(int start,int count,bool multitap){
            int half=count/2;
            if(half<5||half>limit/2||count%2!=0)return false;
            bool outer=half==6&&limit==16&&outerNext;
            var fingers=Sweep(half,outer);
            Span<int> slots=stackalloc int[16];
            Span<double> times=stackalloc double[16];
            int p=0;
            for(int k=0;k<half;){
                // One finger can strike both rows in its column. Keep the two
                // downs together, then move to the matching finger across the board.
                int group=k+1<half&&fingers[k+1]==fingers[k]+4?2:1;
                int from=p;
                for(int side=0;side<2;side++)
                for(int a=0;a<group;a++){
                    slots[p]=Slot(fingers[k+a],side==0?right:!right);
                    times[p]=notes[multitap?start:start+p].Time;
                    p++;
                }
                if(!multitap&&mode==StrokeMode.Paired){
                    // Approach the centre without reversing notes or shifting by more than 12 ms.
                    double left=times[from],last=times[p-1];
                    double middle=(left+last)*.5;
                    double spacing=Math.Min((times[p-1]-times[from])/(p-from-1),rate*(group==2?1.5:6));
                    for(int j=from;j<p;j++){
                        double target=middle+(j-(from+p-1)*.5)*spacing;
                        if(group==2){
                            // Keep the upper and lower key of a finger close even when
                            // both hands cannot fit around the midpoint in one frame.
                            if(j<from+2)target=Math.Min(target,left+12*rate+(j-from)*spacing);
                            else target=Math.Max(target,last-12*rate-(p-1-j)*spacing);
                        }
                        times[j]+=Math.Clamp(target-times[j],-12*rate,12*rate);
                    }
                }
                k+=group;
            }
            for(int j=0;j<count;j++){
                if(!Available(slots[j],times[j])||j>0&&times[j]<times[j-1])return false;
            }
            for(int j=0;j<count;j++)Emit(multitap?start:start+j,times[j],slots[j]);
            if(half==6&&limit==16)outerNext=!outer;
            rank=roll=0;second=false;
            return true;
        }

        for(int i=0;i<notes.Length;){
            var n=notes[i];
            double gap=Gap(i+1);
            bool single=n.Taps==1&&n.Hold<=0;
            bool nextSingle=i+1<notes.Length&&notes[i+1].Taps==1&&notes[i+1].Hold<=0;
            bool accent=single&&nextSingle&&Accent(i+1);
            bool fast=gap<=60000d/1900&&gap>0&&(Gap(i)<=34||Gap(i+2)<=34);
            bool pair=mode==StrokeMode.Paired&&single&&nextSingle&&fast&&!accent&&!Accent(i+2);
            int half=widths[i]/2;
            if(pair)half=Math.Max(half,widths[i+1]/2);
            if(restart[i]||half!=lastHalf||Gap(i)>500){
                if(restart[i]||Gap(i)>500||lastHalf<4||half<4||half==8||lastHalf==8){rank=0;second=false;roll=0;}
                else {rank%=half;roll%=half;}
                lastHalf=half;
            }

            if(n.Taps>=10&&TrySweep(i,n.Taps,true)){i++;continue;}
            if(dense[i]>=10&&limit>=10){
                int available=Math.Min(dense[i],Math.Min(limit,widths[i]));
                if(dense[i]>=12&&limit>=12&&notes[i+11].Time==n.Time)
                    available=dense[i]>=16&&limit==16&&notes[i+15].Time==n.Time?16:12;
                else if(dense[i]==24&&available>=12)available=12;
                int count=available&~1;
                if(count>=10&&TrySweep(i,count,false)){i+=count;continue;}
            }

            if(accent||n.Taps>1){
                int count=accent?2:n.Taps;
                double shift=accent&&mode!=StrokeMode.Alternating?Math.Max(0,(gap-4)/2)*rate:0;
                // From centre out: 5-4-(5+6), or 4-5-(4+3). Keep the next turn on the other hand.
                int taken=0;
                for(int row=0;row<2&&taken<count;row++)
                for(int side=0;side<2&&taken<count;side++){
                    int start=((side==0)==right?8:0)+row*4;
                    for(int f=0;f<4&&row*4+f<limit/2&&taken<count;f++){
                        int index=accent?i+taken:i;
                        double at=notes[index].Time+(taken==0?shift:-shift);
                        if(!Available(start+f,at))continue;
                        Emit(index,at,start+f);taken++;
                    }
                }
                if(taken<count)throw new InvalidDataException($"타일 {n.Floor}의 동타에 쓸 키가 부족합니다. 최대 키 수를 늘려 주세요.");
                right=!right;roll=0;
                if(second)rank=(rank+1)%half;
                second=!second;
                i+=accent?2:1;continue;
            }
            if(pair){
                double shift=i>0&&notes[i-1].Hold>0?0:Math.Clamp((gap-6)/2,0,12)*rate;
                double t1=n.Time+shift,t2=notes[i+1].Time-shift;
                if(second){rank=(rank+1)%half;second=false;}
                int f=Find(rank,half,right,true,t1,t2);
                if(f>=0){
                    Emit(i,t1,Slot(f,right));
                    Emit(i+1,t2,Slot(f,!right));
                    rank=(rank+1)%half;
                    i+=2;continue;
                }
            }
            bool grouped=mode==StrokeMode.Rolls;
            int step=rank;
            if(snow&&right&&half>=4&&half<8&&grouped)step=half-1-step;
            int finger=Find(step,half,right,false,n.Time,0);
            if(finger<0){
                right=!right;
                finger=Find(step,half,right,false,n.Time,0);
                if(finger<0)throw new InvalidDataException($"타일 {n.Floor}에서 홀드 또는 동시 입력에 쓸 키가 부족합니다.");
            }
            Emit(i,n.Time,Slot(finger,right));
            if(grouped&&half==8){
                // Two fingers per hand before passing the same pair to the opposite hand.
                rank=(rank+1)%half;
                if(++roll%2==0){
                    if(roll==2)rank=(rank+half-2)%half;
                    else roll=0;
                    right=!right;
                }
            }else if(grouped){
                rank=(rank+1)%half;
                if(++roll>=half){right=!right;roll=0;}
            }else{
                right=!right;
                if(second)rank=(rank+1)%half;
                second=!second;
            }
            i++;
        }
        if(keys!=null){
            // Mirror the live player's modifier guard in previews and exported plans.
            for(int i=0;i+1<hits.Count;i++){
                if(KeyMap.Modifier(keys[hits[i].Key]))
                    Shorten(i,hits[i+1].Time-Math.Min(rate,(hits[i+1].Time-hits[i].Time)*.1));
            }
        }
        return hits.ToArray();
    }
}
