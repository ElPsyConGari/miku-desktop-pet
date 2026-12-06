using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

static class MusicImport
{
    static readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YYB-Miku-Desktop-Trial");
    static readonly string fingerprint = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profile", "曲包校验.txt");
    const string title = "初音桌宠 · 曲包";
    static string Active(string storage) { return Path.Combine(storage, "active-music.txt"); }

    public static void Import(string file, string storage)
    {
        string expected = File.ReadAllText(fingerprint).Trim();
        using (var source = File.OpenRead(file))
        using (var crypto = SHA256.Create()) {
            string digest = BitConverter.ToString(crypto.ComputeHash(source)).Replace("-", "").ToLowerInvariant();
            if (!String.Equals(digest, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("这个文件与本版配套的五首曲包不符，可能选错了文件或复制不完整。");
            source.Position = 0;
            string packs = Path.Combine(storage, "packs");
            Directory.CreateDirectory(packs);
            string target = Path.Combine(packs, digest);
            string temp = Path.Combine(packs, ".import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string pointer = Active(storage);
            string newPointer = pointer + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var archive = new ZipArchive(source, ZipArchiveMode.Read, true)) {
                    foreach (var item in archive.Entries) {
                        if (item.FullName.EndsWith("/")) continue;
                        if (item.FullName.Contains("\\") || item.FullName.Contains(":") ||
                            item.FullName.Split('/').Any(s => s.Length == 0 || s == "." || s == ".."))
                            throw new InvalidDataException("曲包路径无效。");
                        string entryPath = Path.GetFullPath(Path.Combine(temp, item.FullName));
                        if (!entryPath.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("曲包路径越界。");
                        Directory.CreateDirectory(Path.GetDirectoryName(entryPath));
                        item.ExtractToFile(entryPath, false);
                    }
                }
                if (!Directory.Exists(target)) Directory.Move(temp, target);
                File.WriteAllText(newPointer, digest, new UTF8Encoding(false));
                if (File.Exists(pointer)) File.Replace(newPointer, pointer, null); else File.Move(newPointer, pointer);
            } finally {
                if (File.Exists(newPointer)) File.Delete(newPointer);
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }
    }
    static string Status() { return File.Exists(Active(root)) ? "当前曲库　个人五首曲包" : "当前曲库　尚未导入歌曲"; }

    [STAThread] static int Main(string[] args)
    {
        try {
            if (args.Length == 3 && args[0] == "--import") { Import(args[1], Path.GetFullPath(args[2])); return 0; }
            if (args.Length == 2 && args[0] == "--restore") { File.Delete(Active(Path.GetFullPath(args[1]))); return 0; }
            Application.EnableVisualStyles();
            var form = new Form { Text = title, Width = 430, Height = 205, MaximizeBox = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen };
            var status = new Label { Left = 20, Top = 17, Width = 380, Text = Status() };
            var hint = new Label { Left = 20, Top = 48, Width = 385, Height = 36, Text = "退出桌宠后选好曲库，下次打开就能播放。" };
            var import = new Button { Left = 20, Top = 99, Width = 180, Height = 35, Text = "选择五首曲包…" };
            var restore = new Button { Left = 210, Top = 99, Width = 176, Height = 35, Text = "停用当前曲包" };
            import.Click += async delegate {
                using (var dialog = new OpenFileDialog { Title = "选择个人五首曲包", Filter = "初音桌宠曲包 (*.mikupack)|*.mikupack" }) {
                    if (dialog.ShowDialog(form) != DialogResult.OK) return;
                    import.Enabled = restore.Enabled = false;
                    status.Text = "正在校验并导入…";
                    try { await Task.Run(() => Import(dialog.FileName, root)); status.Text = Status(); hint.Text = "导入完成。重新打开桌宠即可播放五首歌。"; }
                    catch (Exception ex) { status.Text = Status(); MessageBox.Show(form, ex.Message, title); }
                    finally { import.Enabled = restore.Enabled = true; }
                }
            };
            restore.Click += delegate {
                try { if (File.Exists(Active(root))) File.Delete(Active(root)); status.Text = Status(); hint.Text = "重开桌宠后生效。需要时可以再次导入五首曲包。"; }
                catch (Exception ex) { MessageBox.Show(form, ex.Message, title); }
            };
            form.Controls.AddRange(new Control[] { status, hint, import, restore });
            Application.Run(form); return 0;
        } catch (Exception ex) { if (args.Length == 0) MessageBox.Show(ex.Message, title); return 1; }
    }
}
