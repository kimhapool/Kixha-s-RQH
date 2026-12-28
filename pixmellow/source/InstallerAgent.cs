// Windows .NET Framework 4.8 helper, embedded in the main assembly.
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
internal static class InstallerAgent {
    [STAThread] static int Main(string[] args){
        if(args.Length!=4)return 2;
        string path=args[1],exe=args[3],log=path+".agent.log";
        try{
            File.AppendAllText(log,"Starting Pixmellow installer\n");
            try{
                using(var parent=Process.GetProcessById(Int32.Parse(args[0]))){
                    if(!parent.WaitForExit(90000))throw new IOException("Pixmellow 종료 대기 시간을 초과했습니다.");
                }
            }catch(ArgumentException){}
            using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                using(var hash=SHA256.Create()){
                    if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=args[2])
                        throw new IOException("MSI 확인에 실패했습니다.");
                }
                string parms="/i \""+path+"\" /passive /norestart /log \""+path+".log\"";
                using(var installer=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),parms){UseShellExecute=false})){
                    installer.WaitForExit();
                    File.AppendAllText(log,"msiexec "+installer.ExitCode+"\n");
                    if(installer.ExitCode==3010){MessageBox.Show("Windows를 다시 시작하면 업데이트가 완료됩니다.","Pixmellow");return 0;}
                    if(installer.ExitCode!=0)throw new IOException("Windows Installer 오류 "+installer.ExitCode);
                }
            }
            Process.Start(new ProcessStartInfo(exe){UseShellExecute=false});
            File.AppendAllText(log,"Relaunched\n");return 0;
        }catch(Exception e){
            File.AppendAllText(log,e.ToString());
            MessageBox.Show("Pixmellow 업데이트 실패\n"+e.Message,"Pixmellow",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}

