using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly:AssemblyTitle("初音未来桌宠 · 试玩版")]
[assembly:AssemblyProduct("初音未来桌宠")]
[assembly:AssemblyVersion("1.0.0.0")]

static class MikuLauncher
{
    const string Title="初音未来桌宠";
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Engine=Path.Combine(Root,"MateEngine","MateEngineX.exe");
    static readonly string Avatar=Path.Combine(Root,"avatar","YYB-Miku-Desktop.vrm");
    static readonly string Defaults=Path.Combine(Root,"profile");
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();

    static class PersonalLibrary
    {
        public static void Ensure(string profile)
        {
            string digest=File.ReadAllText(Path.Combine(Defaults,"曲包校验.txt")).Trim().ToLowerInvariant();
            if(digest.Length!=64 || Array.Exists(digest.ToCharArray(),c=>!Uri.IsHexDigit(c)))
                throw new InvalidDataException("五首曲包的校验文件有误，请重新解压试玩包。");
            string pointer=Path.Combine(profile,"active-music.txt");
            string list=Path.Combine(profile,"packs",digest,"music","playlist.json");
            if(File.Exists(list) && File.Exists(pointer) && String.Equals(File.ReadAllText(pointer).Trim(),digest,StringComparison.OrdinalIgnoreCase))return;
            string importer=Path.Combine(Root,"导入曲包.exe");
            string pack=Path.Combine(new DirectoryInfo(Root).Parent.FullName,"个人自用","初音桌宠·五首个人曲包.mikupack");
            if(!File.Exists(importer) || !File.Exists(pack))
                throw new FileNotFoundException("首次启动需要「个人自用」里的五首曲包与试玩版里的「导入曲包.exe」。请将两个文件夹放在一起。");
            using(var process=Process.Start(new ProcessStartInfo(importer,"--import \""+pack+"\" \""+profile+"\""){WorkingDirectory=Root,UseShellExecute=false})){
                process.WaitForExit();
                if(process.ExitCode!=0 || !File.Exists(list))throw new InvalidDataException("五首曲包导入失败，请检查压缩包是否完整、个人存档所在磁盘是否有足够空间。");
            }
        }
    }

    static string Check()
    {
        string managed=Path.Combine(Root,"MateEngine","MateEngineX_Data","Managed");
        if(!File.Exists(Engine) || !File.Exists(Path.Combine(managed,"MikuTrialPaths.dll")) ||
            !File.Exists(Path.Combine(managed,"YYBDesktop.dll")))
            return "缺少桌宠运行文件。请先将整个压缩包解压到一个文件夹，再从该文件夹双击「启动初音桌宠」。";
        if(!File.Exists(Avatar))return "缺少角色文件 avatar\\YYB-Miku-Desktop.vrm。请检查试玩包是否已完整解压。";
        using(var reader=new BinaryReader(File.OpenRead(Avatar))){
            if(reader.BaseStream.Length<20 || reader.ReadUInt32()!=0x46546c67 || reader.ReadUInt32()!=2 || reader.ReadUInt32()!=reader.BaseStream.Length)
                return "角色文件不完整，请重新解压试玩包。";
        }
        if(!File.Exists(Path.Combine(Defaults,"settings.json")) || !File.Exists(Path.Combine(Defaults,"初音人设.txt")))
            return "缺少初始设置或角色人设，请完整解压试玩包。";
        return null;
    }

    static void SaveSettings(string path,Dictionary<string,object> settings)
    {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,Json.Serialize(settings),new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static void Prepare(string profile)
    {
        Directory.CreateDirectory(profile);
        string path=Path.Combine(profile,"settings.json");
        var settings=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(File.Exists(path)?path:Path.Combine(Defaults,"settings.json")));
        if(settings==null)throw new InvalidDataException("设置文件为空。");
        settings["selectedModelPath"]=Avatar;settings["enableRandomAvatar"]=false;
        SaveSettings(path,settings);
        string prompt=Path.Combine(profile,"初音人设.txt");
        if(!File.Exists(prompt))File.Copy(Path.Combine(Defaults,"初音人设.txt"),prompt);
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool builtin=File.Exists(Path.Combine(Defaults,"builtin-five"));
        bool personal=builtin || Array.IndexOf(args,"--personal")>=0;
        string userFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),personal?"YYB-Miku-Desktop-Personal":"YYB-Miku-Desktop-Trial");
        bool check=args.Length==2 && args[0]=="--check-package";
        bool prepare=args.Length==2 && args[0]=="--prepare-profile";
        bool preparePersonal=args.Length==2 && args[0]=="--prepare-personal-profile";
        try{
            var issue=Check();
            if(check){
                File.WriteAllText(args[1],Json.Serialize(new{ready=issue==null,error=issue,avatar=Avatar,engine=Engine,profile=userFolder}),new UTF8Encoding(false));
                return issue==null?0:2;
            }
            if(issue!=null)throw new InvalidDataException(issue);
            if(prepare || preparePersonal){
                string target=Path.GetFullPath(args[1]);Prepare(target);
                if(preparePersonal && !builtin)PersonalLibrary.Ensure(target);
                return 0;
            }
            bool first;
            using(var gate=new Mutex(true,personal?@"Local\YYB.Miku.Desktop.Personal":@"Local\YYB.Miku.Desktop.Trial",out first)){
                if(!first)return 0;
                Prepare(userFolder);
                if(personal && !builtin)PersonalLibrary.Ensure(userFolder);
                var start=new ProcessStartInfo(Engine,"--datadir \""+userFolder+"\" -logFile \""+Path.Combine(userFolder,"桌宠运行.log")+"\""+(personal?" --yyb-personal":"")){
                    WorkingDirectory=Path.GetDirectoryName(Engine),UseShellExecute=false};
                using(var player=Process.Start(start)){player.WaitForExit();return player.ExitCode;}
            }
        }catch(Exception ex){
            if(!check && !prepare && !preparePersonal)MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 1;
        }
    }
}
