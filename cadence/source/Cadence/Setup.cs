using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Cadence;
static class Setup {
    public const string Exe=Player.Game+".exe";
    public static string Locate(){
        string root=(string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null);
        if(string.IsNullOrEmpty(root))return "";
        var paths=new List<string>{root};
        string library=Path.Combine(root,"steamapps","libraryfolders.vdf");
        if(File.Exists(library))
            foreach(Match match in Regex.Matches(File.ReadAllText(library),"\"path\"\\s+\"([^\"]+)\""))
                paths.Add(match.Groups[1].Value.Replace(@"\\",@"\"));
        return paths.Select(path=>Path.Combine(path,"steamapps","common",Player.Game)).FirstOrDefault(path=>File.Exists(Path.Combine(path,Exe)))??"";
    }
    const string Plugin=@"BepInEx\plugins\CadenceLink.dll";
    public static bool Installed(string root)=>File.Exists(Path.Combine(root,Plugin));
    public static async Task Install(string root){
        if(!File.Exists(Path.Combine(root,Exe)))throw new Exception("얼불춤 실행 파일을 선택하세요.");
        if(Player.Running())throw new Exception("얼불춤 종료 후 설치하세요.");
        if(Installed(root))throw new Exception("이미 설치되어 있습니다.");
        var created=new List<string>();
        void Write(string name,Stream src){
            string file=Path.GetFullPath(Path.Combine(root,name));
            if(!file.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using var dest=new FileStream(file,FileMode.CreateNew,FileAccess.Write);
            created.Add(file);src.CopyTo(dest);
        }
        try{
            if(!File.Exists(Path.Combine(root,@"BepInEx\core\BepInEx.dll"))){
                if(new[]{"doorstop_config.ini","winhttp.dll","version.dll","BepInEx",@"A Dance of Fire and Ice_Data\Managed\UnityModManager"}.Any(n=>File.Exists(Path.Combine(root,n))||Directory.Exists(Path.Combine(root,n))))
                    throw new Exception("기존 모드 로더가 감지되어 설치를 취소했습니다.");
                using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(60)};
                var zip=await http.GetByteArrayAsync("https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip");
                if(Convert.ToHexString(SHA256.HashData(zip))!="6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755")throw new Exception("BepInEx 파일 검증 실패");
                using var archive=new ZipArchive(new MemoryStream(zip));
                foreach(var item in archive.Entries.Where(e=>e.Name!=""&&e.Name!="changelog.txt")){
                    using var data=item.Open();
                    Write(item.FullName,data);
                }
            }
            using var plugin=Assembly.GetExecutingAssembly().GetManifestResourceStream("CadenceLink.dll");
            Write(Plugin,plugin);
        }catch{
            foreach(string file in created.AsEnumerable().Reverse())File.Delete(file);
            throw;
        }
    }
    public static void Remove(string root){
        if(Player.Running())throw new Exception("얼불춤 종료 후 제거하세요.");
        using var plugin=Assembly.GetExecutingAssembly().GetManifestResourceStream("CadenceLink.dll");
        var path=Path.Combine(root,Plugin);
        if(!SHA256.HashData(plugin).SequenceEqual(SHA256.HashData(File.ReadAllBytes(path))))throw new Exception("설치된 파일 버전이 달라 직접 확인이 필요합니다.");
        File.Delete(path);
    }
}
