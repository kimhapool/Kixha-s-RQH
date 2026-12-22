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
    const string Plugin=@"Mods\CadenceLink";
    static readonly string[] Files={"CadenceLink.dll","Info.json"};
    public static bool Installed(string root)=>Files.All(f=>File.Exists(Path.Combine(root,Plugin,f)));
    public static bool HasManager(string root)=>File.Exists(Path.Combine(root,Player.Game+"_Data","Managed","UnityModManager","UnityModManager.dll"));
    static Stream Resource(string name)=>typeof(Setup).Assembly.GetManifestResourceStream(name)??throw new FileNotFoundException(name);
    static void CheckFolder(string root){
        if(!File.Exists(Path.Combine(root,Exe)))throw new Exception("얼불춤 실행 파일을 선택하세요.");
        foreach(var p in Process.GetProcessesByName(Player.Game)){
            using(p){
                if(string.Equals(p.MainModule?.FileName,Path.GetFullPath(Path.Combine(root,Exe)),StringComparison.OrdinalIgnoreCase))
                    throw new Exception("얼불춤 종료 후 진행하세요.");
            }
        }
        foreach(var path in new[]{Path.Combine(root,"Mods"),Path.Combine(root,Plugin)})
            if(Directory.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("연결된 Mods 폴더에는 UMM에서 ZIP으로 설치하세요.");
    }
    public static void Install(string root){
        CheckFolder(root);
        if(!HasManager(root))throw new Exception("먼저 Unity Mod Manager에서 ADOFAI를 설치하세요.");
        string target=Path.Combine(root,Plugin);
        if(Files.Any(name=>File.Exists(Path.Combine(target,name))))throw new IOException("기존 CadenceLink 파일을 확인하세요. 덮어쓰지 않았습니다.");
        string tmp=Path.Combine(root,"Mods",".Cadence-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try{
            foreach(string file in Files){
                using var src=Resource(file);
                using var dest=new FileStream(Path.Combine(tmp,file),FileMode.CreateNew,FileAccess.Write);
                src.CopyTo(dest);
            }
            if(!Directory.Exists(target))Directory.Move(tmp,target);
            else{
                // UMM keeps a versioned cache in the mod directory after removal.
                var created=new List<string>();
                try{
                    foreach(string name in Files){
                        string path=Path.Combine(target,name);
                        File.Move(Path.Combine(tmp,name),path);
                        created.Add(path);
                    }
                }catch{foreach(string path in created)File.Delete(path);throw;}
            }
        }finally{
            if(Directory.Exists(tmp)){
                foreach(string name in Files)File.Delete(Path.Combine(tmp,name));
                Directory.Delete(tmp);
            }
        }
    }
    public static void Remove(string root){
        CheckFolder(root);
        foreach(string file in Files){
            using var src=Resource(file);
            string path=Path.Combine(root,Plugin,file);
            if(!SHA256.HashData(src).SequenceEqual(SHA256.HashData(File.ReadAllBytes(path))))throw new Exception("설치된 버전이 다릅니다. UMM에서 제거하세요.");
        }
        foreach(string file in Files)File.Delete(Path.Combine(root,Plugin,file));
        string dir=Path.Combine(root,Plugin);
        if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
}
