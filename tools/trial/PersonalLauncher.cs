using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly:AssemblyTitle("初音未来桌宠 · 个人五首版")]
[assembly:AssemblyVersion("1.0.0.0")]

static class PersonalLauncher
{
    [STAThread]
    static int Main(string[] args)
    {
        try{
            string root=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory).Parent.FullName;
            string launcher=Path.Combine(root,"初音未来桌宠试玩版","启动初音桌宠.exe");
            if(!File.Exists(launcher))
                throw new FileNotFoundException("请把「个人自用」和解压好的「初音未来桌宠试玩版」放在同一个文件夹里，再打开个人五首版。");
            bool verify=args.Length==2 && args[0]=="--prepare-profile";
            string arguments=verify?"--prepare-personal-profile \""+Path.GetFullPath(args[1])+"\"":"--personal";
            using(var process=Process.Start(new ProcessStartInfo(launcher,arguments){WorkingDirectory=Path.GetDirectoryName(launcher),UseShellExecute=false})){
                if(verify){process.WaitForExit();return process.ExitCode;}
            }
            return 0;
        }catch(Exception ex){
            MessageBox.Show(ex.Message,"初音未来桌宠",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 1;
        }
    }
}
