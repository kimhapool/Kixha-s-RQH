using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Copycat;

record Device(string Root,string Type,bool Slow,long Free,string Format,bool Removable=false)
{
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr attr,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle handle,uint code,byte[] input,int ilen,byte[] output,int olen,out int len,IntPtr ptr);
    public static Device Read(string path)
    {
        string root=Path.GetPathRoot(path)!;
        if(root.StartsWith(@"\\")) return new(root,"네트워크",true,-1,"");
        var disk=new DriveInfo(root);
        bool slow=disk.DriveType!=DriveType.Fixed;
        string kind=disk.DriveType switch { DriveType.Removable=>"USB",DriveType.Network=>"네트워크",_=>"디스크" };
        using var h=CreateFileW(@"\\.\"+root[..2],0,7,0,3,0,0);
        if(!h.IsInvalid){
            byte[] q=new byte[12], result=new byte[1024];
            bool query(byte id,int required){
                q[0]=id;
                return DeviceIoControl(h,0x2D1400,q,q.Length,result,result.Length,out int len,0) && len>=required;
            }
            int bus=query(0,32)?BitConverter.ToInt32(result,28):0;
            bool? seek=query(7,9)?result[8]!=0:null;
            if(bus==7) { kind="USB"; slow=true; }
            else if(bus==17) kind="NVMe";
            else if(seek==true){kind="HDD";slow=true;}
            else if(seek==false&&!slow)kind="SSD";
        }
        return new(root,kind,slow,disk.AvailableFreeSpace,disk.DriveFormat,disk.DriveType==DriveType.Removable);
    }
}

static class Paths
{
    public static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    public static string Describe(Exception error)=>error switch {
        FileNotFoundException=>"원본 파일을 찾을 수 없습니다.",
        DirectoryNotFoundException=>"폴더를 찾을 수 없습니다. 경로를 확인하세요.",
        UnauthorizedAccessException=>"이 항목에 접근할 권한이 없습니다.",
        PathTooLongException=>"경로가 너무 깁니다.",
        IOException io when (io.HResult&0xffff) is 32 or 33=>"다른 프로그램에서 사용 중인 파일입니다.",
        _=>error.Message
    };
    public static string Full(string s){
        if(!Path.IsPathFullyQualified(s)||s.StartsWith(@"\\?\")||s.StartsWith(@"\\.\")||s.IndexOf(':',2)>=0)
            throw new IOException("일반 드라이브 또는 공유 폴더의 전체 경로를 입력하세요.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(s));
    }
    public static string Native(string path)=>path.StartsWith(@"\\")?@"\\?\UNC\"+path[2..]:@"\\?\"+path;
    public static bool Inside(string a,string b)=>Names.Equals(a,b)||a.StartsWith(Path.TrimEndingDirectorySeparator(b)+@"\",StringComparison.OrdinalIgnoreCase);
    public static bool Exists(string s)=>File.Exists(s)||Directory.Exists(s);
    public static void Check(string path){
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p))
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new IOException("연결 폴더 및 온라인 전용 항목은 지원하지 않습니다. "+p);
    }
    public static string Child(string dir,string name){
        if(name.Trim()!=name||name.EndsWith('.')||name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           System.Text.RegularExpressions.Regex.IsMatch(name,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new IOException("Windows에서 사용할 수 없는 이름입니다.");
        return Path.Combine(dir,name);
    }
    public static string Unique(string path,bool dir,HashSet<string>? reserved=null){
        string ext=dir?"":Path.GetExtension(path);
        string stem=path[..(path.Length-ext.Length)];
        for(int n=2;;n++){
            string next=$"{stem} ({n}){ext}";
            if(!Exists(next)&&reserved?.Contains(next)!=true)return next;
        }
    }
}
