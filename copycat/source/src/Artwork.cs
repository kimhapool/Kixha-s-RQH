using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
namespace Copycat;

static class Artwork {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfoData {
        public IntPtr icon;
        public int index;
        public uint attr;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfoW(string path,uint attrs,out FileInfoData data,uint size,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    static readonly ConcurrentDictionary<string,string> known=new(StringComparer.OrdinalIgnoreCase);
    static readonly SemaphoreSlim permits=new(3);
    static string Encode(Bitmap bmp){
        using var mem=new MemoryStream();
        bmp.Save(mem,ImageFormat.Png);
        return "data:image/png;base64,"+Convert.ToBase64String(mem.ToArray());
    }
    static string ShellIcon(string ext){
        if(SHGetFileInfoW("item"+ext,128,out var file,(uint)Marshal.SizeOf<FileInfoData>(),0x110)==0||file.icon==0)return "";
        try{using var icon=Icon.FromHandle(file.icon);using var bmp=icon.ToBitmap();return Encode(bmp);}
        finally{DestroyIcon(file.icon);}
    }
    public static async Task<string> Load(string path,bool thumbnail){
        string ext=Path.GetExtension(path).ToLowerInvariant();
        await permits.WaitAsync();
        try{
            if(thumbnail&&ext is ".png" or ".jpeg" or ".jpg" or ".bmp" or ".gif"){
                try{
                    var file=new FileInfo(path);
                    if(file.Length>0&&file.Length<32L*1024*1024&&!path.StartsWith(@"\\")&&(file.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))==0){
                        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                        using var im=Image.FromStream(stream,false,false);
                        if((long)im.Width*im.Height<=36000000){
                            double f=Math.Min(1,192d/Math.Max(im.Width,im.Height));
                            using var bmp=new Bitmap(im,new Size(Math.Max(1,(int)(im.Width*f)),Math.Max(1,(int)(im.Height*f))));
                            return Encode(bmp);
                        }
                    }
                }catch{}
            }
            return known.GetOrAdd(ext,ShellIcon);
        }catch{return "";}
        finally{permits.Release();}
    }
}
