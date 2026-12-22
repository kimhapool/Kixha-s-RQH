using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Cadence;

// Keep WPF key numbers for old settings. The extra range preserves VKs WPF cannot name.
public static class KeyMap {
    public const Key PadEnter=(Key)0x2000;
    const int Raw=0x1000;
    [DllImport("user32",EntryPoint="MapVirtualKeyW")]
    static extern uint Map(uint code,uint mode);

    public static int Virtual(Key k)=>k==PadEnter?13:(int)k>=Raw?(int)k-Raw:KeyInterop.VirtualKeyFromKey(k);
    public static Key FromVirtual(int vk){
        if(vk is <3 or >254 or 4 or 5 or 6 or 7 or 0xE5 or 0xE7)return Key.None;
        Key k=KeyInterop.KeyFromVirtualKey(vk);
        return k!=Key.None&&Virtual(k)==vk?k:(Key)(Raw+vk);
    }
    public static bool Valid(Key k){
        if(k==PadEnter)return true;
        if((int)k<1||((int)k<Raw&&!Enum.IsDefined(k))||(int)k>Raw+254)return false;
        int vk=Virtual(k);
        return vk!=0&&FromVirtual(vk)==k;
    }

    public static Key FromPress(int vk,int scan,bool extended){
        if(vk==13&&extended)return PadEnter;
        if(vk==16)return scan==0x36?Key.RightShift:Key.LeftShift;
        if(vk==17)return extended?Key.RightCtrl:Key.LeftCtrl;
        if(vk==18)return extended?Key.RightAlt:Key.LeftAlt;
        // Some Korean layouts translate Alt(R) / Ctrl(R) to Hangul / Hanja.
        if(extended&&scan==0x38&&vk==0x15)return Key.RightAlt;
        if(extended&&scan==0x1d&&vk==0x19)return Key.RightCtrl;
        if(!extended&&vk is >=0x21 and <=0x28 or 0x2d or 0x2e or 12){
            int number=scan switch {0x52=>0,0x4f=>1,0x50=>2,0x51=>3,0x4b=>4,0x4c=>5,0x4d=>6,0x47=>7,0x48=>8,0x49=>9,_=>-1};
            if(number>=0)return Key.NumPad0+number;
            if(scan==0x53)return Key.Decimal;
        }
        return FromVirtual(vk);
    }

    public static bool Modifier(Key k)=>k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.LeftShift or Key.RightShift;
    public static int StopKey(Key[] keys){
        var used=keys.Select(Virtual).ToHashSet();
        return new[]{0x77,0x78,0x79,0x7a,0x7b,0x76,0x74,0x73,0x72,0x71,0x70,0x91,0x13,0x2d,0x24,0x23,0x21,0x22}.First(v=>!used.Contains(v));
    }
    public static string Label(Key k){
        if(k==PadEnter)return "Num ↵";
        if(k>=Key.D0&&k<=Key.D9)return (k-Key.D0).ToString();
        if(k>=Key.NumPad0&&k<=Key.NumPad9)return "Num "+(k-Key.NumPad0);
        return Virtual(k) switch{
            0x08=>"Back",0x0D=>"Enter",0x13=>"Pause",0x14=>"Caps",0x15=>"한/영",0x19=>"한자",0x1b=>"Esc",0x20=>"Space",
            0x21=>"PgUp",0x22=>"PgDn",0x25=>"←",0x26=>"↑",0x27=>"→",0x28=>"↓",0x2c=>"PrtSc",0x2d=>"Ins",0x2e=>"Del",
            0x5b=>"Win(L)",0x5c=>"Win(R)",0x5d=>"Menu",0x6a=>"Num *",0x6b=>"Num +",0x6d=>"Num -",0x6e=>"Num .",0x6f=>"Num /",
            0x90=>"NumLock",0x91=>"ScrLk",0xa0=>"Shift(L)",0xa1=>"Shift(R)",0xa2=>"Ctrl(L)",0xa3=>"Ctrl(R)",0xa4=>"Alt(L)",0xa5=>"Alt(R)",
            0xa6=>"Web ←",0xa7=>"Web →",0xa8=>"Refresh",0xa9=>"Web Stop",0xaa=>"Search",0xab=>"Fav",0xac=>"Web Home",
            0xad=>"Mute",0xae=>"Vol −",0xaf=>"Vol +",0xb0=>"Next",0xb1=>"Prev",0xb2=>"Stop",0xb3=>"Play / Ⅱ",0xb4=>"Mail",0xb5=>"Media",0xb6=>"App 1",0xb7=>"App 2",
            0xba=>";",0xbb=>"=",0xbc=>",",0xbd=>"-",0xbe=>".",0xbf=>"/",0xc0=>"\u0060",0xdb=>"[",0xdc=>"\\",0xdd=>"]",0xde=>"'",0xe2=>"ISO \\",
            _=>(int)k>=Raw?$"VK {Virtual(k):X2}":k.ToString()
        };
    }

    public static IEnumerable<(string Group,Key[] Keys)> Groups(){
        static Key[] Set(params int[] ids)=>ids.Select(FromVirtual).Where(Valid).ToArray();
        yield return ("Ctrl · Alt · Shift · Win",Set(0xa2,0xa3,0xa4,0xa5,0xa0,0xa1,0x5b,0x5c,0x5d));
        yield return ("Enter · Tab · Esc", [Key.Enter,PadEnter,Key.Tab,Key.Space,Key.Back,Key.Escape,Key.CapsLock,Key.NumLock,Key.Scroll,Key.PrintScreen,Key.Pause]);
        yield return ("기호",Set(0xc0,0xbd,0xbb,0xdb,0xdd,0xdc,0xba,0xde,0xbc,0xbe,0xbf,0xe2));
        yield return ("방향 · 편집",Set(0x25,0x26,0x27,0x28,0x2d,0x2e,0x24,0x23,0x21,0x22));
        yield return ("숫자 키패드",[..Set(Enumerable.Range(0x60,16).ToArray()),PadEnter]);
        yield return ("한영 · 한자 · IME",Set(0x15,0x19,0x1c,0x1d,0x1e,0x1f,0x16,0x17,0x18,0x1a));
        yield return ("F1 – F12",Set(Enumerable.Range(112,12).ToArray()));
        yield return ("F13 – F24",Set(Enumerable.Range(124,12).ToArray()));
        yield return ("미디어 · 브라우저",Set(Enumerable.Range(166,18).ToArray()));
        yield return ("0 – 9",Set(Enumerable.Range(48,10).ToArray()));
        yield return ("A – M",Set(Enumerable.Range(65,13).ToArray()));
        yield return ("N – Z",Set(Enumerable.Range(78,13).ToArray()));
    }

    // Windows x64 INPUT. A scan code with an E0 prefix needs KEYEVENTF_EXTENDEDKEY.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    public struct Packet {
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public int Flags;
    }
    public static Packet Encode(Key k,bool up){
        if(!Valid(k))throw new InvalidDataException("사용할 수 없는 키입니다.");
        int vk=Virtual(k);
        int scan=k==PadEnter?0xe01c:vk switch{
            0xa0=>0x2a,0xa1=>0x36,0xa2=>0x1d,0xa3=>0xe01d,0xa4=>0x38,0xa5=>0xe038,
            0x09=>0x0f,0x0d=>0x1c,0x90=>0xe045,0x6f=>0xe035,
            // Korean keyboard layouts can return the same unprefixed codes as NumPad.
            0x21=>0xe049,0x22=>0xe051,0x23=>0xe04f,0x24=>0xe047,
            0x25=>0xe04b,0x26=>0xe048,0x27=>0xe04d,0x28=>0xe050,0x2d=>0xe052,0x2e=>0xe053,
            0x13 or 0x2c or 0x15 or 0x19=>0,
            _=>(int)Map((uint)vk,4)
        };
        if(scan==0||(scan>>8)==0xe1)return new Packet{Type=1,Vk=(ushort)vk,Flags=up?2:0};
        return new Packet{Type=1,Scan=(byte)scan,Flags=8|((scan>>8)==0xe0?1:0)|(up?2:0)};
    }
}
