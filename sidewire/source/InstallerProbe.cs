using System;
using System.IO;
using System.Reflection;
#if NEXT
[assembly:AssemblyFileVersion("1.4.1.0")]
#else
[assembly:AssemblyFileVersion("1.4.0.0")]
#endif
class Probe {
    static void Main(string[] args){
        File.WriteAllText(Path.Combine(Path.GetTempPath(),"SidewireInstallerQA-"+System.Diagnostics.Process.GetCurrentProcess().SessionId+".txt"),String.Join(" ",args));
    }
}
