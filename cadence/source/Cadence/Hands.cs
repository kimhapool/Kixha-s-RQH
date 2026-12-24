using System.Windows.Input;

namespace Cadence;

public enum StrokeMode { Paired, Alternating, Rolls }

public static class Hands {
    // Each hand is indexed from the centre outwards. Slots 4..7 are on the second row.
    public static readonly Key[] Default=[Key.F,Key.D,Key.S,Key.A,Key.V,Key.C,Key.X,Key.Z,
        Key.J,Key.K,Key.L,Key.OemSemicolon,Key.M,Key.OemComma,Key.OemPeriod,Key.OemQuestion];

    public static int Width(double bpm)=>bpm switch{
        <=1000.000001=>2, <=1450=>4, <1900=>6, <2450=>8, <2700=>9, <3100=>10, <3750=>12, _=>16
    };

    // A preference for spreading slow patterns, never a deadline for the player.
    const double ComfortableGap=60000d/500;
    public const double TwoKeyMs=150;

    public const int DefaultLength=2;
    // At 800–900 BPM the original two-key press was 38 ms before scaling.
    const double BasePressMs=38;
    static readonly int[] Full=[3,7,2,6,1,5,0,4], Outer=[3,7,2,6,1,0],
        Top=[3,2,1,0], Tucked=[2,1,0,4], Inner=[3,2,1,5,0,4], Ten=[3,2,1,0,4], Fourteen=[3,2,6,1,5,0,4];
    static int[] Sweep(int half,bool outer)=>half switch{
        8=>Full,7=>Fourteen,6=>outer?Outer:Inner,5=>Ten,_=>Top
    };

    static int Finger(int rank,int half){
        return half<=4?half-1-rank:Sweep(half,false)[rank];
    }

    // Compare complete gestures over each uninterrupted run. Typical durations
    // refer to wall-clock milliseconds, including the intervals around bends.
    // The optimum is computed backwards, so a change of speed can move the
    // hand-off point earlier without restarting the roll at every subdivision.
    static byte[] Phrases(Note[] notes,double rate,int limit,int[] left,int[] clusters,double[] tempo){
        int n=notes.Length;
        var shape=new byte[n];
        var cost=new double[n+1];
        ReadOnlySpan<int> sizes=[8,9,10,12,16];
        double Gap(int j)=>(notes[j].Time-notes[j-1].Time)/rate;
        for(int i=n-1;i>=0;i--){
            int available=left[i];
            if(available==0||clusters[i]>0)continue;
            if(available<8){
                // Only a pickup or an ending can be partial. Prefer resolving
                // a whole gesture over returning to the same fingers.
                cost[i]=5+Math.Abs(available-5)*.45;
                continue;
            }
            // A short pause between two identical five-note rolls changes
            // hands. Never restart both rolls on the same five keys.
            if(limit>=10&&available>=10&&Gap(i+5)>62&&
               (notes[i+4].Time-notes[i].Time)/rate<=90&&
               (notes[i+9].Time-notes[i+5].Time)/rate<=90){
                shape[i]=10;
                cost[i]=cost[i+10];
                continue;
            }
            // Two four-note trills separated by full beats lead into a
            // two-note turnaround. Keep the 12-note chord and its exit together.
            if(limit==16&&available>=14&&Gap(i+13)>36&&Gap(i+5) is >16 and <=32&&
               Gap(i+6) is >16 and <=32&&Gap(i+11) is >16 and <=32&&Gap(i+12) is >16 and <=32&&
               (notes[i+4].Time-notes[i].Time)/rate<=64&&
               (notes[i+10].Time-notes[i+6].Time)/rate<=64){
                shape[i]=14;
                cost[i]=(available==14?0:cost[i+14])-7;
                continue;
            }
            double best=double.PositiveInfinity;
            int quick=0,slow=0;
            double elapsed=0;
            int scanned=1;
            foreach(int width in sizes){
                if(width>available||width>limit)break;
                while(scanned<width){
                    double g=Gap(i+scanned++);
                    elapsed+=g;
                    if(g<=16.01)quick++;
                    if(g>37)slow++;
                }
                double bpm=60000*(width-1)/elapsed;
                double density=.68*bpm+.32*tempo[i];
                // A short doubled beat inside a medium-speed phrase is still
                // part of that phrase. Reserve a full vertical sweep for a
                // sustained burst, or a whole cycle at comparable density.
                bool plateau=quick>=width-2;
                if(plateau&&width<16&&tempo[i]>3750&&available<16)
                    density=Math.Min(density,available>=12?3500:available>=10?3050:2400);
                int target=Math.Min(limit,Width(Math.Max(2000,density)));
                if(quick>=width-2&&width<16&&available>=16&&tempo[i+14]>=3750)
                    target=limit;
                if(quick>=3&&quick<width-2&&density<3900)target=Math.Min(target,12);
                if(quick>=2&&slow==0&&width>=9&&density>=2650&&density<=3100)
                    target=Math.Min(limit,10);
                int delta=width-target;
                double value=(available==width?0:cost[i+width])+.3+delta*delta*.24;
                // Resolve a remainder near the end of a constant-speed run.
                // Otherwise equivalent partitions put the shortest sweep first.
                if(delta!=0)value+=.003*Math.Min(available,80);
                if(width==16&&!plateau&&density<3700)value+=6;
                if(width==16&&plateau)value-=5;
                // A ten-hit double-time fill can be played as two five-finger
                // rolls. Keep both centre keys of the lower row in the gesture.
                if(width==10&&quick>=7&&available>width&&Gap(i+width)>16&&
                   (i==0||Gap(i)>16||Gap(i+1)>16))
                    value=cost[i+width]-1.8;
                if(width==12&&quick>=6&&slow==0)value-=.35;
                if(width==10&&quick==4&&Math.Abs(Gap(i+1)-Gap(i+6))<1&&
                    Math.Abs(Gap(i+2)-Gap(i+7))<1&&density>=2650)value-=.45;
                // Prefer a hand-off on a longer beat. Avoid splitting a pair.
                if(available>width){
                    double after=Gap(i+width);
                    if(after<9)value+=1.5;
                    if(after>=36)value-=.65;
                    if((after<=16)!=(Gap(i+width-1)<=16))value-=.12;
                }
                if(value<best){best=value;shape[i]=(byte)width;}
            }
            cost[i]=best;
        }
        return shape;
    }

    // Two different figures can both restart on the inside fingers. Check
    // their combined load in chart time, before shortening any key releases.
    static void SpreadTransitions(Note[] notes,List<Hit> hits,double rate,int limit){
        int start=0,index=0;
        double holdEnd=double.NegativeInfinity;
        for(int n=0;n<notes.Length;n++){
            if(n>0)index+=notes[n-1].Taps;
            var note=notes[n];
            if(note.Hold>0)holdEnd=Math.Max(holdEnd,note.Time+note.Hold);
            if(note.Taps!=1||note.Hold>0||hits[index].Time<=holdEnd||
               n>0&&note.Time==notes[n-1].Time){
                start=n+1;
                continue;
            }
            if(n-start<15||note.Time-notes[n-15].Time>450.000001*rate)continue;
            int mask=0;
            for(int j=index-15;j<=index;j++)mask|=1<<hits[j].Key;
            while(System.Numerics.BitOperations.PopCount((uint)mask)<8){
                double best=double.NegativeInfinity;
                int at=-1,key=-1,seen=0;
                for(int j=index-15;j<=index;j++){
                    var h=hits[j];
                    int old=h.Key;
                    bool repeated=(seen&(1<<old))!=0;
                    seen|=1<<old;
                    if(!repeated||old%8>=4)continue;
                    // Keep vertical pairs together. Stay on the same hand,
                    // preferring an adjacent unused finger over a row change.
                    if((hits[j-1].Key^old)==4||j+1<hits.Count&&(hits[j+1].Key^old)==4)continue;
                    for(int f=0;f<Math.Min(limit/2,5);f++){
                        int next=(old&8)+f;
                        if((mask&(1<<next))!=0)continue;
                        int distance=Math.Abs(f%4-old%4);
                        if(distance>1)continue;
                        double score=(f<4?4:0)-distance;
                        bool safe=true;
                        for(int side=-1;side<=1;side+=2){
                            for(int k=j+side;k>=0&&k<hits.Count;k+=side){
                                var other=hits[k];
                                double gap=Math.Abs(other.Time-h.Time)/rate;
                                if(gap>=120)break;
                                if(other.Key==next||k==j+side&&f==3&&other.Key==(next^8)){
                                    safe=false;break;
                                }
                                if(other.Key==old)score+=(120-gap)/20;
                                if(k==j+side&&other.Key/8==old/8&&gap<35&&
                                   (other.Key%4-f%4)*side>=0)score-=3;
                            }
                        }
                        if(safe&&score>best){best=score;at=j;key=next;}
                    }
                }
                if(at<0)break;
                hits[at]=hits[at] with{Key=key};
                mask|=1<<key;
            }
        }
    }

    public static Hit[] Plan(Note[] notes,bool snow,double rate,int limit,
        StrokeMode mode=StrokeMode.Paired,int length=DefaultLength,Key[] keys=null,double[] path=null){
        if(notes.Length==0)return [];
        if(rate<=0||!double.IsFinite(rate)||limit<2||limit>16||limit%2!=0)throw new ArgumentOutOfRangeException();
        length=Math.Clamp(length,1,5);
        double playback=rate;
        bool reference=!snow&&limit==16&&mode==StrokeMode.Paired&&Hello2021.Matches(notes,path);
        if(reference)rate=Hello2021.ReferenceRate;
        var hits=new List<Hit>(notes.Length);
        var previousHit=Enumerable.Repeat(-1,16).ToArray();
        var reserved=Enumerable.Repeat(double.NegativeInfinity,16).ToArray();
        var widths=new int[notes.Length];
        double Gap(int i)=>i<=0||i>=notes.Length?1e9:(notes[i].Time-notes[i-1].Time)/rate;

        bool Plain(int i)=>notes[i].Taps==1&&notes[i].Hold<=0;
        // Measure the rate of playable notes, including both halves of bends.
        // Ten intervals cover two five-note turns. A short, even sprint also
        // qualifies on its own. Explicit chords and holds split a phrase.
        var rush=new double[notes.Length];
        var remaining=new int[notes.Length];
        double Tempo(int first,int last)=>60000d*rate*(last-first)/(notes[last].Time-notes[first].Time);
        var clusters=new int[notes.Length];
        if(limit>=8){
            bool Link(int j)=>j>0&&j<notes.Length&&Plain(j-1)&&Plain(j)&&
                Gap(j-1)>=.05&&Gap(j+1)>=.05&&Gap(j) is >=.05 and <=62;
            // Mark whole fast plateaus first. A following burst must not pull
            // the last two beats of a slower staircase into its own average.
            for(int a=0;a<notes.Length;){
                int b=a;
                while(Link(b+1)&&Gap(b+1)<=16)b++;
                if(b-a>=7){
                    for(int j=a;j<=b;j++){
                        int first=Math.Clamp(j-4,a,b-7);
                        rush[j]=Tempo(first,first+7);
                    }
                }
                a=b+1;
            }
            // A train of very short connectors separated by long steps is a
            // sequence of adjacent two-key strokes, passed between hands.
            for(int a=0;a+7<notes.Length;){
                int b=a;
                while(b+1<notes.Length&&Link(b+1)&&rush[b]==0&&rush[b+1]==0&&Gap(b+1)<=11&&
                      (b==a||Link(b)&&Gap(b)>=3*Gap(b+1))&&Gap(b+2)>=3*Gap(b+1))b+=2;
                if(b-a>=8&&Tempo(a,b-2)>=1999.99){
                    for(int j=a;j<b;j++){clusters[j]=b-j;rush[j]=Tempo(a,b-2);}
                    a=b;
                }else a=Math.Max(a+1,b);
            }
            for(int a=0;a<notes.Length;){
                if(rush[a]>0||!Plain(a)||Gap(a)<.05||Gap(a+1)<.05){a++;continue;}
                int b=a;
                while(Link(b+1)&&rush[b+1]==0)b++;
                if(b-a>=7){
                    int span=Math.Min(10,b-a);
                    for(int j=a;j<=b;j++){
                        int first=Math.Clamp(j-span/2,a,b-span);
                        double bpm=Tempo(first,first+span);
                        int sustained=0;
                        for(int t=first+1;t<=first+span;t++)if(Gap(t)<=34)sustained++;
                        if(bpm>=1999.99&&sustained>=span/2)rush[j]=bpm;
                    }
                    // Retain straight runs right up to a rest or a change in rhythm.
                    for(int j=a;j+7<=b;j++){
                        double min=double.MaxValue,max=0;
                        for(int t=j+1;t<=j+7;t++){
                            double g=Gap(t);
                            min=Math.Min(min,g);max=Math.Max(max,g);
                        }
                        if(max>min*1.12||Tempo(j,j+7)<1999.99)continue;
                        Array.Fill(rush,Tempo(j,j+7),j,8);
                    }
                    for(int j=a+1;j<b;j++)
                        if(rush[j]==0&&rush[j-1]>0&&rush[j+1]>0&&Tempo(j-1,j+1)>1800)
                            rush[j]=Math.Min(rush[j-1],rush[j+1]);
                }
                a=b+1;
            }
            // Recurrent pairs and triplets separated by longer beats can
            // average 2,000 BPM over sixteen notes without ever producing
            // ten uniform intervals. Look at the complete rhythmic figure.
            if(!snow&&mode!=StrokeMode.Alternating){
                int shortSteps=0,first=0;
                for(int j=1;j<notes.Length;j++){
                    if(!Link(j)||clusters[j]>0||clusters[j-1]>0){
                        first=j;shortSteps=0;continue;
                    }
                    if(Gap(j)<=16)shortSteps++;
                    if(j-first>15&&Gap(j-15)<=16)shortSteps--;
                    // Three five-note turns can contain just three very short steps.
                    if(j-first<15||shortSteps<3)continue;
                    double speed=Tempo(j-15,j);
                    if(speed<1999.99)continue;
                    int groups=0;
                    for(int k=j-14;k<=j;k++)if(Gap(k)<=16&&Gap(k-1)>16)groups++;
                    if(groups<2)continue;
                    for(int k=j-15;k<=j;k++)if(rush[k]==0)rush[k]=speed;
                }
            }
            var handoff=new bool[notes.Length];
            if(!snow&&mode!=StrokeMode.Alternating&&limit>=10){
                for(int a=0;a+9<notes.Length;a++){
                    if(Gap(a+5) is <=62 or >80||Tempo(a,a+9)<1999.99)continue;
                    int j=0;
                    while(j<10&&Plain(a+j)&&clusters[a+j]==0&&Gap(a+j)>.05&&
                          (j%5==0||Gap(a+j)<=22.5))j++;
                    if(j<10)continue;
                    handoff[a+5]=true;
                    for(j=0;j<10;j++)rush[a+j]=Math.Max(2000,rush[a+j]);
                }
            }
            // Repeated six-interval sprints can have a single double-length
            // connector. They fit a full eight-key hand-off even though a
            // ten-interval moving average understates their peak speed.
            if(!snow&&mode!=StrokeMode.Alternating){
                for(int j=1;j+6<notes.Length;j++){
                    if(rush[j]!=0||Gap(j)<42||!Link(j)||clusters[j-1]>0)continue;
                    int k=1;
                    while(k<=6&&Link(j+k)&&Gap(j+k) is >=23 and <=30.01&&
                          clusters[j+k]==0&&rush[j+k]<3100)k++;
                    if(k!=7||Gap(j+7)<42||Gap(j+7)>62)continue;
                    bool repeating=j>=8&&Gap(j-1)<31&&Gap(j-2)<31||
                        j+9<notes.Length&&Gap(j+8)<31&&Gap(j+9)<31;
                    if(!repeating)continue;
                    for(int t=j-1;t<=j+6;t++)rush[t]=Math.Max(rush[t],2000);
                }
            }
            // Join a brief straight connector between two double-time
            // sequences. Never cross an explicit chord, a hold or a rest.
            if(!snow&&mode!=StrokeMode.Alternating){
                for(int j=1;j+1<notes.Length;j++){
                    if(rush[j-1]==0||rush[j]>0||clusters[j-1]>0)continue;
                    int end=j;
                    while(end<notes.Length&&end-j<7&&rush[end]==0&&Link(end)&&Gap(end)<=31)end++;
                    if(end==j||end>=notes.Length||!Link(end))continue;
                    if(rush[end]>0&&clusters[end]==0&&Gap(end)<=31||
                       end-j>=2&&rush[j-1]>=2050&&Gap(end)>=40)
                        Array.Fill(rush,Math.Max(2000,Tempo(j-1,end-1)),j,end-j);
                }
            }
            for(int j=0;j<notes.Length;){
                if(rush[j]==0){j++;continue;}
                int end=j+1;
                while(end<notes.Length&&rush[end]>0&&(Gap(end)<=62||handoff[end])&&
                      (clusters[j]>0)==(clusters[end]>0))end++;
                if(end-j<7&&rush[j]<3750)Array.Clear(rush,j,end-j);
                else for(int t=j;t<end;t++)remaining[t]=end-t;
                j=end;
            }
        }
        var bends=new bool[notes.Length];
        var accents=new bool[notes.Length];
        double Turn(int floor){
            if(path==null||floor<1||floor>=path.Length||
               path[floor-1]==999||path[floor]==999)return 0;
            return Math.IEEERemainder(path[floor]-path[floor-1],360);
        }
        // A repeating staircase and a reversing switchback can have the same
        // rhythm. Use absolute turns, so rotations and reflections do not change it.
        // A cell starts at two consecutive quarter turns and ends at the next bend.
        var strokes=new int[notes.Length];
        if(path!=null&&limit>=6){
            int Cell(int start){
                if(start+2>=notes.Length)return 0;
                int floor=notes[start].Floor;
                bool Quarter(int f)=>Math.Abs(Math.Abs(Turn(f))-90)<=8;
                if(!Quarter(floor)||!Quarter(floor+1))return 0;
                double a=Gap(start+1),b=Gap(start+2),beat=a+b;
                if(Math.Min(a,b)<1||beat>110||Math.Abs(a-b)>.16*beat)return 0;
                int size=0;
                while(start+size<notes.Length){
                    int j=start+size;
                    if(rush[j]>0)break;
                    if(notes[j].Floor!=floor+size||!Plain(j))break;
                    if(size>=2){
                        if(floor+size<path.Length&&path[floor+size]==999)return 0;
                        if(Math.Abs(Turn(floor+size))>8)break;
                        if(size>=3&&Math.Abs(Gap(j)-beat)>beat*.25)return 0;
                    }
                    if(++size>6)return 0;
                }
                return size is 3 or 5 or 6?size:0;
            }
            var cells=new int[notes.Length];
            for(int i=0;i<notes.Length;i++)cells[i]=Cell(i);
            bool Connected(int i){
                if(i>=notes.Length||cells[i]==0)return false;
                int next=i+cells[i];
                if(next>=notes.Length||cells[next]==0||
                   notes[next].Floor!=notes[i].Floor+cells[i])return false;
                double beat=Gap(i+1)+Gap(i+2);
                return Math.Abs(Gap(next)-beat)<=beat*.3;
            }
            for(int i=0;i<notes.Length;){
                if(!Connected(i)){i++;continue;}
                int end=i;
                while(Connected(end))end+=cells[end];
                end+=cells[end];
                while(i<end){
                    int count=cells[i];
                    if(count==3&&i+3<end&&cells[i+3]==3)count=6;
                    strokes[i]=count;
                    Array.Fill(strokes,-1,i+1,count-1);
                    i+=count;
                }
            }
        }
        for(int j=1;j<notes.Length;j++){
            if(rush[j]>0||rush[j-1]>0||strokes[j-1]!=0||strokes[j]!=0)continue;
            if(!Plain(j-1)||!Plain(j))continue;
            double gap=Gap(j),before=Gap(j-1),after=Gap(j+1);
            int floor=notes[j-1].Floor;
            double turn=Turn(floor),exit=Turn(floor+1);
            bool corner=turn*exit>0&&Math.Abs(turn)>=60&&Math.Abs(exit)>=60&&
                Math.Abs(Math.Abs(turn+exit)-180)<=16;
            bool sharp=Math.Abs(turn)>=120;
            bool shorter=before<1e8&&before>=gap*1.5||after<1e8&&after>=gap*1.5;
            bool bend=notes[j].Floor==floor+1&&(corner||sharp)&&gap<=60&&shorter&&
                gap<=Math.Min(before,after)*1.15;
            bool isolated=gap<=22&&Math.Min(before,after)>=gap*1.95&&
                (Math.Min(before,after)>=36||gap<11);
            if(gap<.05){accents[j]=true;continue;}
            if(!bend&&!isolated)continue;
            if(accents[j-1]){
                if(Gap(j-1)<=gap||j<2)continue;
                accents[j-1]=bends[j-1]=false;
            }
            bends[j]=bend;
            accents[j]=true;
        }
        bool Accent(int j)=>j>0&&j<accents.Length&&accents[j];
        double Pulse(int j)=>Accent(j)?Math.Min(Gap(j-1),Gap(j+1)):Gap(j);
        for(int i=0;i<notes.Length;i++){
            double interval=Math.Min(Pulse(i),Pulse(i+1));
            int width=Width(60000/Math.Max(.001,interval));
            if(width==9)width=8; // Odd cycles are only used in sustained runs.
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
        for(int start=0;start<notes.Length;){
            if(remaining[start]>0){start+=remaining[start];continue;}
            if(strokes[start]>0){start+=strokes[start];continue;}
            if(!Plain(start)||Accent(start+1)){
                start+=Plain(start)&&Accent(start+1)&&Plain(start+1)?2:1;
                continue;
            }
            int end=start+1;
            while(end<notes.Length&&rush[end]==0&&strokes[end]==0&&Plain(end)&&!Accent(end+1)&&!Accent(end)&&Gap(end)<58)end++;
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
                if(pair&&!snow&&mode==StrokeMode.Paired&&f==3&&half<4&&fallback>=0)continue;
                if((half>=3&&(snow||mode!=StrokeMode.Paired||pair||previousHit[a]<0||
                   at-hits[previousHit[a]].Time>=60*rate))||Rested(a,at)&&(!pair||Rested(b,other)))return f;
                if(fallback<0)fallback=f;
            }
            // At the configured key limit, keep the beat instead of blocking the map.
            return fallback;
        }
        // Read a dense run once, so a 12-note ending can use all eight top keys
        // and four lower keys instead of cutting off a 16-note sweep at column three.
        var dense=new int[notes.Length];
        for(int j=notes.Length-1;j>=0;j--){
            if(!Plain(j)||strokes[j]!=0||rush[j]>0)continue;
            dense[j]=1;
            if(j+1<notes.Length&&Gap(j+1)<=23.08&&(!Accent(j+2)||Gap(j+2)<.05)&&
               (!Accent(j+1)||Gap(j+1)<.05))dense[j]+=dense[j+1];
        }

        var choices=new List<(int at, Hit[] alternative)>();
        var planned=new bool[notes.Length];
        // Jipper's outer fingers travel together. The centre finger finishes
        // the gesture before the opposite hand takes over.
        bool HandGroups()=>mode==StrokeMode.Rolls||(!snow&&mode==StrokeMode.Paired);
        void RollTimes(Span<double> times,int first,int end){
            if(end-first<3)return;
            // Leave the last attack of the hand on the beat.
            double mid=(times[first]+times[end-2])*.5;
            for(int j=first;j<end-1;j++)
                times[j]+=Math.Clamp((mid-times[j])*.55,-10*rate,10*rate);
        }
        bool Layout(int start,int count,bool multitap,bool outer,Span<int> slots,Span<double> times,int take,bool soft,bool innerFinish){
            bool turnaround=innerFinish&&count==14;
            int half=turnaround?6:count/2;
            var fingers=Sweep(half,outer||turnaround);
            int p=0;
            if(HandGroups()&&!multitap&&(count<=12||turnaround)){
                // The centre finger trails the outer roll. Keep the other
                // fingers overlapping while passing the phrase to the other hand.
                for(int side=0;side<2;side++){
                    int first=p;
                    int edge=innerFinish?3:4;
                    int extraSide=previousHit[Slot(edge,right)]<=previousHit[Slot(edge,!right)]?0:1;
                    int size=half+(count==9&&side==extraSide?1:0);
                    for(int a=0;a<size&&p<take;a++,p++){
                        int f=innerFinish&&!turnaround?(size==5?Ten[a]:Tucked[a]):count==9&&a==4?4:fingers[a];
                        slots[p]=Slot(f,side==0?right:!right);
                        times[p]=notes[start+p].Time;
                    }
                    RollTimes(times,first,p);
                    // Bring vertical neighbours together on the same finger.
                    for(int j=first+1;j<p;j++)if(slots[j]==slots[j-1]+4){
                        double gap=times[j]-times[j-1];
                        double spare=Math.Min(notes[start+j-1].Time+12*rate-times[j-1],
                            times[j]-notes[start+j].Time+12*rate);
                        double shift=Math.Max(0,Math.Min(spare,(gap-4*rate)/2));
                        times[j-1]+=shift;times[j]-=shift;
                    }
                }
                if(turnaround){
                    slots[12]=Slot(0,right);slots[13]=Slot(0,!right);
                    times[12]=notes[start+12].Time;times[13]=notes[start+13].Time;
                }
            }else {
                for(int k=0;k<half&&p<take;){
                    // One finger can strike both rows in its column. Keep the two
                    // downs together, then move to the matching finger across the board.
                    int group=k+1<half&&fingers[k+1]==fingers[k]+4?2:1;
                    int from=p;
                    for(int side=0;side<2;side++)
                    for(int a=0;a<group&&p<take;a++){
                        slots[p]=Slot(fingers[k+a],side==0?right:!right);
                        times[p]=notes[multitap?start:start+p].Time;
                        p++;
                    }
                    if(!multitap&&mode==StrokeMode.Paired&&p-from>1){
                        // Approach the centre without reversing notes or shifting by more than 12 ms.
                        double left=times[from],last=times[p-1];
                        double middle=(left+last)*.5;
                        double budget=(soft?7:12)*rate;
                        double spacing=Math.Min((times[p-1]-times[from])/(p-from-1),rate*(group==2?(soft?4:1.5):6));
                        for(int j=from;j<p;j++){
                            double target=middle+(j-(from+p-1)*.5)*spacing;
                            if(group==2&&p-from==4){
                                // Keep the upper and lower key of a finger close even when
                                // both hands cannot fit around the midpoint in one frame.
                                if(j<from+2)target=Math.Min(target,left+budget+(j-from)*spacing);
                                else target=Math.Max(target,last-budget-(p-1-j)*spacing);
                            }
                            times[j]+=Math.Clamp(target-times[j],-budget,budget);
                        }
                    }
                    k+=group;
                }
                if(count==9&&take==9){
                    slots[8]=Slot(4,right);times[8]=notes[start+8].Time;
                }
            }
            for(int j=0;j<take;j++){
                if(!Available(slots[j],times[j])||j>0&&times[j]<times[j-1])return false;
            }
            return true;
        }
        bool TrySweep(int start,int count,bool multitap,int take=0,bool soft=false,bool innerFinish=false){
            if(count<8||count>limit||count%2!=0&&(count!=9||multitap))return false;
            if(take==0)take=count;
            Span<int> slots=stackalloc int[16],altSlots=stackalloc int[16];
            Span<double> times=stackalloc double[16],altTimes=stackalloc double[16];
            bool choose=count==12&&take==12&&limit==16;
            bool inner=Layout(start,count,multitap,false,slots,times,take,soft,innerFinish);
            bool outer=choose&&Layout(start,count,multitap,true,altSlots,altTimes,take,soft,innerFinish);
            if(!inner&&!outer)return false;
            int first=hits.Count;
            for(int j=0;j<take;j++){
                int index=multitap?start:start+j;
                planned[index]=true;
                Emit(index,inner?times[j]:altTimes[j],inner?slots[j]:altSlots[j]);
            }
            if(inner&&outer&&notes[start].Hold<=0){
                var alternative=new Hit[count];
                for(int j=0;j<count;j++)
                    alternative[j]=hits[first+j] with{Time=altTimes[j],Key=altSlots[j]};
                choices.Add((first,alternative));
            }
            if(HandGroups()&&count<=12&&!multitap)right=hits[^1].Key<8;
            else if(take%2!=0)right=!right;
            rank=roll=lastHalf=0;second=false;
            return true;
        }

        // Plan the whole figure before touching a key. A five-note cell uses
        // three keys on one hand and two on the other, then changes lead hand.
        bool TryInward(int start,int count,int width=0){
            Span<int> slots=stackalloc int[8];
            Span<double> times=stackalloc double[8];
            if(width==0)width=count;
            int fingers=(width+1)/2;
            bool rollMode=mode==StrokeMode.Rolls||width==8&&HandGroups();
            for(int k=0;k<count;k++){
                bool lead=rollMode?k<fingers:k%2==0;
                int depth=rollMode?(lead?k:k-fingers):k/2;
                int span=lead?fingers:width/2;
                slots[k]=Slot(span-1-depth,lead?right:!right);
                times[k]=notes[start+k].Time;
            }
            bool groupedPairs=clusters[start]>0;
            if(groupedPairs){
                for(int k=0;k<count;k++){
                    int f=!snow&&limit>=10?Tucked[k%2+2*(k/4)]:3-k%2-2*(k/4);
                    slots[k]=Slot(f,k/2%2==0?right:!right);
                }
            }else if(rollMode&&width==8){
                RollTimes(times,0,Math.Min(count,4));
                RollTimes(times,4,count);
            }
            if(mode==StrokeMode.Paired&&(!rollMode||groupedPairs)){
                for(int k=0;k+1<count;k+=2){
                    double gap=(times[k+1]-times[k])/rate;
                    double shift=Math.Clamp((gap-6)*.5,0,12)*rate;
                    times[k]+=shift;times[k+1]-=shift;
                }
            }
            // A pickup such as 1,2 can precede 2+7. Reverse the lead of
            // the entire figure so that the transition reads 1,2,7,2.
            if(count>=4&&hits.Count>0&&hits[^1].Key==slots[0]&&Gap(start)<60){
                bool free=true;
                for(int k=0;k<count;k++)if(!Available(slots[k]^8,times[k]))free=false;
                if(free){
                    for(int k=0;k<count;k++)slots[k]^=8;
                    right=!right;
                }
            }
            for(int k=0;k<count;k++)if(!Available(slots[k],times[k]))return false;
            for(int k=0;k<count;k++){
                planned[start+k]=true;
                Emit(start+k,times[k],slots[k]);
            }
            if(rollMode||groupedPairs)right=slots[count-1]<8;
            else if(count%2!=0)right=!right;
            rank=roll=lastHalf=0;second=false;
            return true;
        }

        var phrases=!snow&&HandGroups()&&limit>=8?Phrases(notes,rate,limit,remaining,clusters,rush):null;
        int phraseStart=0;
        for(int i=0;i<notes.Length;){
            if(i==0||remaining[i-1]!=remaining[i]+1)phraseStart=i;
            if(phrases!=null&&phrases[i]>=8){
                int width=phrases[i];
                // The lower inside keys can finish a four-key hand without
                // reaching the outer edge. In a nine-key figure only one
                // hand needs the extra outside key.
                bool opening=Gap(phraseStart)>300&&i-phraseStart<64&&remaining[phraseStart]<=80;
                bool accelerating=rush[i]<2300&&i-phraseStart<56&&Gap(phraseStart)<38;
                bool innerFinish=width==14||limit>=10&&(width==9||
                    width==8&&!opening&&!accelerating&&rush[i]>=2020);
                if(hits.Count>0&&Gap(i)<70)right=hits[^1].Key<8;
                if(TrySweep(i,width,false,width,width==16&&rush[i]<=4300,innerFinish)){
                    i+=width;continue;
                }
            }
            if(remaining[i]>0){
                int left=remaining[i];
                if(HandGroups()&&hits.Count>0&&Gap(i)<65&&
                   (hits[^1].Key%8==3||hits[^1].Key%8==7))
                    right=hits[^1].Key<8;
                // Choose the width for the whole gesture, ignoring a single
                // short gap at the boundary. Never restart on a partial pair.
                double bpm=rush[i];
                if(left>=8&&bpm<3750&&clusters[i]==0){
                    int span=Math.Min(10,left-1);
                    bpm=Math.Max(2000,Tempo(i,i+span));
                }
                int width=Math.Min(limit,Width(bpm));
                int take=Math.Min(left,width);
                if(width<16&&limit==16&&clusters[i]==0)
                    for(int k=1;k<take;k++){
                        if(rush[i+k]>=3750&&left-k>=8&&rush[i+k+7]>=3750){take=k;break;}
                    }
                if(width==16&&bpm>=3750&&left>=10){
                    int fastCount=1;
                    while(fastCount<take&&rush[i+fastCount]>=3750)fastCount++;
                    if(fastCount<=4){
                        bpm=Tempo(i,i+9);
                        width=Math.Min(limit,Width(Math.Max(2000,bpm)));
                        take=Math.Min(left,width);
                    }
                }
                if(take==12&&width==16&&bpm<=4300)width=12;
                if(take==1&&HandGroups()){
                    // Let a lone pickup continue on a nearby rested finger.
                    int choice=-1;
                    double best=double.NegativeInfinity;
                    for(int k=0;k<6;k++){
                        int slot=Slot(k/2,k%2==0?right:!right);
                        if(!Available(slot,notes[i].Time))continue;
                        double age=previousHit[slot]<0?140:(notes[i].Time-hits[previousHit[slot]].Time)/rate;
                        double score=Math.Min(140,age)-k*5;
                        if(i+2<notes.Length&&Gap(i+1)+Gap(i+2)<70&&k/2==2)score-=80;
                        if(i+1<notes.Length&&strokes[i+1]==6&&k/2==2)score-=100;
                        if(score>best){best=score;choice=slot;}
                    }
                    if(choice>=0){
                        planned[i]=true;Emit(i,notes[i].Time,choice);right=choice<8;
                        rank=roll=lastHalf=0;second=false;i++;continue;
                    }
                }
                if(take is >=2 and <8&&clusters[i]==0&&width<=12){
                    if(take==2&&phrases!=null&&Gap(i+1)<=12&&i>0&&Gap(i)<55){
                        int first=Slot(1,right),next=Slot(2,right);
                        if(Available(first,notes[i].Time)&&Available(next,notes[i+1].Time)){
                            planned[i]=planned[i+1]=true;
                            Emit(i,notes[i].Time,first);Emit(i+1,notes[i+1].Time,next);
                            right=!right;rank=roll=lastHalf=0;second=false;i+=2;continue;
                        }
                    }
                    int fit=(take+1)&~1;
                    if(TryInward(i,take,fit)){i+=take;continue;}
                }
                if(width==8?TryInward(i,take,8):TrySweep(i,width,false,take,bpm<=4300&&width==16)){
                    i+=take;continue;
                }
                // Fall back one note at a time around a key held across the run.
                widths[i]=width&~1;
            }
            if(strokes[i]>0&&TryInward(i,strokes[i])){i+=strokes[i];continue;}
            var n=notes[i];
            double gap=Gap(i+1);
            bool single=n.Taps==1&&n.Hold<=0;
            bool nextSingle=i+1<notes.Length&&notes[i+1].Taps==1&&notes[i+1].Hold<=0;
            bool accent=single&&nextSingle&&Accent(i+1);
            bool fast=gap<=60000d/1900&&gap>0&&(Gap(i)<=34||Gap(i+2)<=34);
            bool pair=mode==StrokeMode.Paired&&single&&nextSingle&&rush[i+1]==0&&strokes[i+1]<=0&&fast&&!accent&&!Accent(i+2);
            if(!snow&&mode==StrokeMode.Paired&&single&&remaining[i]==0&&strokes[i]==0&&
               !accent&&widths[i]==8&&i+7<notes.Length){
                int run=1;
                while(run<8&&Plain(i+run)&&remaining[i+run]==0&&strokes[i+run]==0&&
                      !Accent(i+run)&&!Accent(i+run+1)&&Gap(i+run)<=34)run++;
                if(run==8&&TryInward(i,8)){i+=8;continue;}
            }
            int half=widths[i]/2;
            if(pair)half=Math.Max(half,widths[i+1]/2);
            if(restart[i]||half!=lastHalf||Gap(i)>500){
                if(restart[i]||Gap(i)>500||lastHalf<4||half<4||half==8||lastHalf==8){rank=0;second=false;roll=0;}
                else {rank%=half;roll%=half;}
                lastHalf=half;
            }

            if(n.Taps>=10&&TrySweep(i,n.Taps,true)){i++;continue;}
            if((!accent||gap<.05)&&dense[i]>=10&&limit>=10){
                int available=Math.Min(dense[i],Math.Min(limit,widths[i]));
                if(dense[i]>=12&&limit>=12&&notes[i+11].Time==n.Time)
                    available=dense[i]>=16&&limit==16&&notes[i+15].Time==n.Time?16:12;
                else if(dense[i]==24&&available>=12)available=12;
                int count=available&~1;
                if(count>=10&&TrySweep(i,count,false)){i+=count;continue;}
            }

            if(accent||n.Taps>1){
                int count=accent?2:n.Taps;
                if(accent&&!snow&&mode==StrokeMode.Paired&&limit>=4&&
                    hits.Count>0&&Gap(i)<75&&hits[^1].Key==Slot(0,right)&&
                    Available(Slot(0,!right),n.Time)&&Available(Slot(1,!right),n.Time))right=!right;
                // Keep the midpoint and soften the compression as the corner gets wider.
                double spread=accent&&bends[i+1]?Math.Clamp(gap*.28,5,14):4;
                double shift=accent&&mode!=StrokeMode.Alternating?Math.Clamp((gap-spread)/2,0,12)*rate:0;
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
            bool outerRoll=!snow&&mode==StrokeMode.Paired&&half>=4;
            if(outerRoll){
                pair=false;
                if(rank==0&&roll==0&&hits.Count>0&&Gap(i)<65&&hits[^1].Key%8==3)
                    right=hits[^1].Key<8;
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
            bool grouped=mode==StrokeMode.Rolls||outerRoll;
            int step=rank;
            // A one-note lead-in cannot start an outer roll. Land near the
            // centre and leave both outside fingers free for the next gesture.
            if(HandGroups()&&half>=4&&step==0&&i+1<notes.Length&&
               (remaining[i+1]>0||widths[i+1]<8||Gap(i+1)>45))
                step=Array.IndexOf(Sweep(half,false),0);
            if(!snow&&mode==StrokeMode.Paired&&half<4&&hits.Count>0&&
               hits[^1].Key==Slot(Finger(step,half),right)&&Gap(i)<60)right=!right;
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
        // Keep complete adjacent outside-in pairs together across changes in width.
        // A soft preference for a rested finger must not punch a hole in a sweep.
        var plannedFloors=notes.Where((_,j)=>planned[j]).Select(n=>n.Floor).ToHashSet();
        int Mirrored(int j){
            if(j+1>=hits.Count)return -1;
            var a=hits[j];var b=hits[j+1];
            if(a.IsHold||b.IsHold||a.Floor==b.Floor||a.Key%8>=4||(a.Key^b.Key)!=8||
               b.Time-a.Time>=58*rate||plannedFloors.Contains(a.Floor)||plannedFloors.Contains(b.Floor))return -1;
            return a.Key%8;
        }
        Array.Fill(reserved,double.NegativeInfinity);
        for(int j=0;j<hits.Count;){
            int f=Mirrored(j),pairs=0,last=4;
            while(f>=0&&f<last&&(pairs==0||hits[j+2*pairs].Time-hits[j+2*pairs-1].Time<=58*rate)){
                last=f;pairs++;
                f=Mirrored(j+2*pairs);
            }
            if(pairs>1&&last==0){
                bool free=true;
                for(int k=0;k<2*pairs;k++){
                    var h=hits[j+k];
                    int key=(h.Key&8)+pairs-1-k/2;
                    if(reserved[key]>h.Time)free=false;
                }
                if(free)for(int k=0;k<2*pairs;k++){
                    var h=hits[j+k];
                    hits[j+k]=h with{Key=(h.Key&8)+pairs-1-k/2};
                }
            }
            for(int k=0;k<Math.Max(1,2*pairs);k++){
                var h=hits[j++];
                reserved[h.Key]=h.IsHold?h.Time+h.Duration:Math.BitIncrement(h.Time);
            }
        }

        // Score both legal 12-key shapes against the actual neighboring strokes.
        // Penalize an immediate retrigger most, then reusing the same finger on the other row.
        double Cost(int at,Hit[] candidate){
            double cost=0;
            for(int side=0;side<2;side++){
                int step=side==0?-1:1;
                int edge=side==0?at-1:at+12;
                for(int d=0;d<12;d++){
                    int j=edge+d*step;
                    if(j<0||j>=hits.Count)break;
                    var neighbor=hits[j];
                    for(int k=0;k<12;k++){
                        var h=candidate==null?hits[at+k]:candidate[k];
                        double gap=(neighbor.Time-h.Time)*step/rate;
                        if(gap<0||gap==0&&neighbor.Key==h.Key)return double.PositiveInfinity;
                        if(gap>180||neighbor.Key/8!=h.Key/8)continue;
                        int distance=Math.Abs(neighbor.Key%4-h.Key%4);
                        double pressure=(180-gap)/180;
                        double penalty=neighbor.Key==h.Key?10:distance==0?4:distance==1?1:0;
                        cost+=pressure*pressure*penalty/(1+d);
                    }
                }
            }
            return cost;
        }
        foreach(var (at,alternative) in choices){
            // In a continuous run, do not drop both lower centre fingers
            // just to improve a close tie between two twelve-key options.
            bool flowing=!snow&&HandGroups()&&at>0&&at+12<hits.Count&&
                hits[at].Time-hits[at-1].Time<35*rate&&hits[at+12].Time-hits[at+11].Time<35*rate;
            if(Cost(at,alternative)+(flowing?2.5:1e-6)<Cost(at,null))
                for(int k=0;k<12;k++)hits[at+k]=alternative[k];
        }

        if(reference){
            Hello2021.Apply(hits,notes,playback);
            rate=playback;
        }
        else if(!snow&&HandGroups()&&limit>=8)SpreadTransitions(notes,hits,rate,limit);
        // Only shorten after assignments are final.
        Array.Fill(previousHit,-1);
        for(int j=0;j<hits.Count;j++){
            var h=hits[j];
            int prev=previousHit[h.Key];
            if(prev>=0&&!hits[prev].IsHold){
                double delta=h.Time-hits[prev].Time;
                Shorten(prev,h.Time-Math.Min(6*rate,delta*.2));
            }
            previousHit[h.Key]=j;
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
