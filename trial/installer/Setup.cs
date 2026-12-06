using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("初音桌宠安装器")]
[assembly: AssemblyProduct("初音未来桌宠")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

sealed class Package
{
    public string tag { get; set; }
    public string sha256 { get; set; }
    public string folder { get; set; }
    public long size { get; set; }
    public bool personal { get; set; }
    public string AppName { get { return personal ? "初音未来桌宠 · 个人五首版" : "初音未来桌宠"; } }
    public string ProgramFolder { get { return personal ? "MikuDesktopPersonal" : "MikuDesktopTrial"; } }

    public static Package Read()
    {
        using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("package.json"))
        using(var reader=new StreamReader(resource))
            return new JavaScriptSerializer().Deserialize<Package>(reader.ReadToEnd());
    }
}

sealed class Installer
{
    const int Block=256*1024;
    const string LauncherName="启动初音桌宠.exe";
    readonly string folder;
    readonly Package package;
    readonly Action<string,long,long> update;
    readonly CancellationToken cancel;
    readonly byte[] buffer=new byte[Block];
    readonly Stopwatch timer=Stopwatch.StartNew();
    string phase;

    public Installer(Package package,string folder,Action<string,long,long> update,CancellationToken cancel)
    {
        this.package=package;this.folder=Path.GetFullPath(folder);this.update=update;this.cancel=cancel;
    }

    void Progress(string step,long value,long total)
    {
        cancel.ThrowIfCancellationRequested();
        if(phase==step && value!=total && timer.ElapsedMilliseconds<160)return;
        phase=step;timer.Restart();update(step,value,total);
    }

    static string Hex(byte[] bytes)
    {
        return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
    }

    static string Extended(string absolute)
    {
        if(absolute.StartsWith(@"\\?\",StringComparison.Ordinal))return absolute;
        if(absolute.StartsWith(@"\\",StringComparison.Ordinal))return @"\\?\UNC\"+absolute.Substring(2);
        return @"\\?\"+absolute;
    }

    void Verify(Stream file)
    {
        if(file==null || file.Length!=package.size)throw new InvalidDataException("安装包不完整，请重新复制此 EXE。");
        using(var sha=SHA256.Create()){
            for(int n;(n=file.Read(buffer,0,Block))>0;){
                sha.TransformBlock(buffer,0,n,buffer,0);
                Progress("校验内置桌宠",file.Position,file.Length);
            }
            sha.TransformFinalBlock(buffer,0,0);
            if(Hex(sha.Hash)!=package.sha256)throw new InvalidDataException("安装包校验失败，请重新复制此 EXE。");
        }
    }

    void Extract(Stream file,string stage)
    {
        string root=Path.GetFullPath(stage)+Path.DirectorySeparatorChar;
        string prefix=package.folder+"/";
        file.Position=0;
        using(var zip=new ZipArchive(file,ZipArchiveMode.Read,true)){
            long total=zip.Entries.Sum(e=>e.Length),done=0;
            foreach(var entry in zip.Entries){
                if(!entry.FullName.StartsWith(prefix,StringComparison.Ordinal) || entry.FullName.Contains("\\") ||
                    entry.FullName.Contains(":") || entry.FullName.Split('/').Any(s=>s==".." || s=="."))
                    throw new InvalidDataException("安装包文件目录有误。");
                if(entry.Name.Length==0)continue;
                string path=Path.GetFullPath(Path.Combine(stage,entry.FullName.Substring(prefix.Length)));
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("安装包文件目录有误。");
                Directory.CreateDirectory(Extended(Path.GetDirectoryName(path)));
                using(var input=entry.Open())
                using(var output=new FileStream(Extended(path),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    for(int n;(n=input.Read(buffer,0,Block))>0;){
                        output.Write(buffer,0,n);done+=n;Progress("正在解压初音桌宠",done,total);
                    }
                }
            }
        }
        if(!File.Exists(Path.Combine(stage,LauncherName)))throw new InvalidDataException("安装包缺少初音桌宠启动器。");
    }

    public string Install()
    {
        Directory.CreateDirectory(folder);
        string version=package.tag+"-"+package.sha256.Substring(0,12);
        string target=Path.Combine(folder,version);
        string exe=Path.Combine(target,LauncherName);
        string marker=Path.Combine(target,".installed-sha256");
        if(File.Exists(exe) && File.Exists(marker) && File.ReadAllText(marker)==package.sha256)return exe;
        string stage=Path.Combine(folder,".s-"+Guid.NewGuid().ToString("N").Substring(0,16));
        Directory.CreateDirectory(stage);
        try{
            using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("player.zip")){
                Verify(file);
                Extract(file,stage);
            }
            File.WriteAllText(Path.Combine(stage,".installed-sha256"),package.sha256);
            string backup=null;
            if(Directory.Exists(target)){
                backup=target+".previous-"+Guid.NewGuid().ToString("N");
                Directory.Move(target,backup);
            }
            try{Directory.Move(stage,target);}
            catch{if(backup!=null && !Directory.Exists(target))Directory.Move(backup,target);throw;}
            return exe;
        }finally{
            if(Directory.Exists(stage))Directory.Delete(Extended(stage),true);
        }
    }
}

sealed class SetupForm : Form
{
    readonly Label status=new Label();
    readonly ProgressBar bar=new ProgressBar();
    readonly Button action=new Button();
    readonly CheckBox shortcut=new CheckBox();
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    readonly Package package;
    readonly string folder;
    bool busy;

    public SetupForm(Package package,string folder)
    {
        this.package=package;this.folder=folder;
        Text=package.AppName+"安装器";ClientSize=new Size(430,185);
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",9.5f);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        status.SetBounds(22,18,386,48);status.Text=package.personal ? "这个个人版包含你的五首歌。安装后从个人版桌面快捷方式打开。" : "桌宠已包含在此文件中。点击下方按钮即可安装到当前 Windows 账户并启动。";
        bar.SetBounds(22,72,386,12);bar.Maximum=1000;
        shortcut.SetBounds(22,105,210,34);shortcut.Text="创建桌面快捷方式";shortcut.Checked=true;
        action.SetBounds(257,107,151,40);action.Text="安装并启动";
        action.Click+=async delegate{await Run();};
        Controls.AddRange(new Control[]{status,bar,shortcut,action});
        FormClosing+=delegate{cancel.Cancel();};
        AcceptButton=action;
    }

    void DesktopShortcut(string exe)
    {
        var shellType=Type.GetTypeFromProgID("WScript.Shell",true);
        var shell=Activator.CreateInstance(shellType);
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),package.AppName+".lnk");
        var link=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
        try{
            var t=link.GetType();
            t.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{exe});
            t.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Path.GetDirectoryName(exe)});
            t.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
        }finally{
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }

    async Task Run()
    {
        if(busy)return;
        busy=true;action.Enabled=false;shortcut.Enabled=false;
        try{
            var progress=new Progress<Tuple<string,long,long>>(p=>{
                if(IsDisposed)return;
                int pct=p.Item3>0?(int)(1000.0*p.Item2/p.Item3):0;
                bar.Value=Math.Max(0,Math.Min(1000,pct));status.Text=p.Item1+"　"+(pct/10)+"%";
            });
            var setup=new Installer(package,folder,(phase,value,total)=>
                ((IProgress<Tuple<string,long,long>>)progress).Report(Tuple.Create(phase,value,total)),cancel.Token);
            string exe=await Task.Run(()=>setup.Install());
            if(IsDisposed || cancel.IsCancellationRequested)return;
            if(shortcut.Checked){
                try{DesktopShortcut(exe);}
                catch(Exception){MessageBox.Show(this,"桌宠已安装。桌面快捷方式创建失败，下次可以重新打开安装器启动。","初音桌宠");}
            }
            Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false});
            Close();
        }catch(Exception ex){
            if(!IsDisposed && !cancel.IsCancellationRequested){
                status.Text=ex.Message;action.Text="重试";action.Enabled=true;shortcut.Enabled=true;busy=false;
            }
        }
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
        bool test=args.Length==2 && args[0]=="--prepare-only";
        try{
            var package=Package.Read();
            string folder=test?args[1]:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",package.ProgramFolder);
            using(var gate=new Mutex(false,@"Local\MikuDesktopSetup."+package.ProgramFolder+"."+package.sha256.Substring(0,16))){
                if(!gate.WaitOne(0))return 2;
                if(test){new Installer(package,folder,(s,v,t)=>{},CancellationToken.None).Install();return 0;}
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new SetupForm(package,folder));return 0;
            }
        }catch(Exception ex){
            if(test)Console.Error.WriteLine(ex.Message);
            else MessageBox.Show(ex.Message,"初音桌宠安装器",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 1;
        }
    }
}
