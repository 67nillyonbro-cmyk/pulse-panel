using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
[assembly:AssemblyTitle("Pulse Panel Setup")]
[assembly:AssemblyProduct("Pulse Panel")]
[assembly:AssemblyVersion("2.0.0.0")]
class Setup {
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        if(MessageBox.Show("Install or update Pulse Panel 2.0 for all users on this PC?\n\nWindows will request administrator permission. You can remove Pulse Panel later in Settings > Apps.","Pulse Panel Setup",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 0;
        string path=Path.Combine(Path.GetTempPath(),"PulsePanel-"+Guid.NewGuid().ToString("N")+".msi");
        try{
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload"))
            using(var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.CopyTo(dest);
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/i \""+path+"\" /qb /norestart"){UseShellExecute=true,Verb="runas"})){
                p.WaitForExit();int code=p.ExitCode;
                if(code==0||code==3010)MessageBox.Show("Installation complete. Open Pulse Panel from the Start menu.","Pulse Panel Setup");
                else if(code!=1602)MessageBox.Show("Windows Installer returned code "+code+".","Pulse Panel Setup");
                return code;
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Pulse Panel Setup");return 1;}
        finally{try{File.Delete(path);}catch(IOException){}}
    }
}


