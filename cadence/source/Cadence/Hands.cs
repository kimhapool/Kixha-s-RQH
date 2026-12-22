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

    public const double RepeatMs=60000d/500;
    public const double TwoKeyMs=150;

    static int Finger(int rank,int half){
        int top=Math.Min(half,4);
        return rank<top ? top-1-rank : 4+half-1-rank;
    }

    public static Hit[] Plan(Note[] notes,bool snow,double rate,int limit,
        StrokeMode mode=StrokeMode.Paired,int length=5,Key[] keys=null){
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
        bool Available(int key,double at)=>reserved[key]<=at+1e-6*rate;
        void Shorten(int j,double until){
            var old=hits[j];
            if(old.Time+old.Duration>until)hits[j]=old with{Duration=Math.Max(0,until-old.Time)};
        }
        void Emit(int i,double at,int key,double beat=0){
            var n=notes[i];
            int prev=previousHit[key];
            if(prev>=0&&!hits[prev].IsHold){
                // Trim the tail retroactively. A long release must never reroute a finger.
                double delta=at-hits[prev].Time;
                Shorten(prev,at-Math.Min(6*rate,delta*.2));
            }
            double original=Math.Clamp((beat>0?beat:Math.Min(Gap(i),Gap(i+1)))*.59,1,38)*rate;
            double duration=n.Hold>0?n.Hold:original*length;
            bool capped=n.Hold<=0&&widths[i]==2;
            if(capped)duration=Math.Min(duration,TwoKeyMs*rate);
            reserved[key]=at+Math.Max(RepeatMs*rate,n.Hold>0?n.Hold+rate:0);
            previousHit[key]=hits.Count;
            hits.Add(new(n.Floor,at,duration,key){IsHold=n.Hold>0,TwoKey=capped});
        }

        int Find(int preferred,int half,bool firstRight,bool pair,double at,double other){
            // Try neighbouring matched fingers first, never the first free key on the left.
            int target=Finger(preferred,half);
            for(int k=0;k<limit/2;k++){
                // If the preferred key is cooling down, try the remaining inner keys
                // before reaching outside the stroke or switching to the lower row.
                int f=k<=target?target-k:k;
                if(Available(f+(firstRight?8:0),at)&&(!pair||Available(f+(firstRight?0:8),other)))return f;
            }
            return -1;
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
                if(restart[i]||Gap(i)>500||lastHalf<4||half<4){rank=0;second=false;roll=0;}
                else {rank%=half;roll%=half;}
                lastHalf=half;
            }

            if(accent||n.Taps>1){
                int count=accent?2:n.Taps;
                double beat=accent?Math.Min(Gap(i),Gap(i+2)):0;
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
                        Emit(index,at,start+f,beat);taken++;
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
                    Emit(i,t1,(right?8:0)+f);
                    Emit(i+1,t2,(right?0:8)+f);
                    rank=(rank+1)%half;
                    i+=2;continue;
                }
            }
            bool grouped=mode==StrokeMode.Rolls;
            int step=rank;
            if(snow&&right&&half>=4&&grouped)step=half-1-step;
            int finger=Find(step,half,right,false,n.Time,0);
            if(finger<0){
                right=!right;
                finger=Find(step,half,right,false,n.Time,0);
                if(finger<0)throw new InvalidDataException($"타일 {n.Floor}에서 키당 500 BPM을 초과합니다. 최대 키 수를 늘려 주세요.");
            }
            Emit(i,n.Time,(right?8:0)+finger);
            if(grouped){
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
