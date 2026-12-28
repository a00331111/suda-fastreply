using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace SuDaSetup
{
    internal static class Program
    {
        internal const string AppName = "速答";
        internal const string AppVer = "3.1";
        internal const string ResName = "payload.zip";
        internal const string ExeName = "FastReply.exe";

        [STAThread]
        internal static void Main(string[] args)
        {
            bool silent = false;
            string dir = null;
            foreach (string a in args)
            {
                string t = (a ?? "").Trim();
                if (t == "/S" || t == "-s" || t == "/silent") silent = true;
                else if (t.StartsWith("/D=")) dir = t.Substring(3).Trim('"');
            }
            if (string.IsNullOrEmpty(dir)) dir = DefaultDir();

            if (silent)
            {
                try
                {
                    Install(dir, false, false, null);
                }
                catch (Exception ex)
                {
                    try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "suda_setup.log"), ex.ToString()); }
                    catch { }
                }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(dir));
        }

        internal static string DefaultDir()
        {
            if (Directory.Exists("D:\\")) return "D:\\fastreply";
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FastReply");
        }

        internal static Stream Res()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(ResName);
        }

        internal static Icon LoadAppIcon()
        {
            try
            {
                using (Stream s = Res())
                using (ZipArchive za = new ZipArchive(s))
                {
                    ZipArchiveEntry e = za.GetEntry("app_f.ico");
                    if (e == null) return null;
                    using (Stream es = e.Open())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        es.CopyTo(ms);
                        ms.Position = 0;
                        return new Icon(ms);
                    }
                }
            }
            catch { return null; }
        }

        // 解压载荷到目标目录；返回释放的文件数
        internal static int Install(string dir, bool desktopShortcut, bool addStartMenu, Action<int, string> progress)
        {
            Directory.CreateDirectory(dir);
            int done = 0;
            using (Stream s = Res())
            using (ZipArchive za = new ZipArchive(s))
            {
                int total = 0;
                foreach (ZipArchiveEntry e in za.Entries) if (!e.FullName.EndsWith("/")) total++;
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;
                    string name = Path.GetFileName(e.FullName.Replace('/', '\\'));
                    if (string.IsNullOrEmpty(name)) continue;
                    if (string.Equals(name, "FastReply.config.xml", StringComparison.OrdinalIgnoreCase)) continue;

                    string dst = Path.Combine(dir, name);

                    // 已有的卸载器不覆盖，避免替换用户机器上正在使用的卸载逻辑
                    if (string.Equals(name, "uninstall.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(dst))
                    {
                        done++;
                        if (progress != null) progress(done * 100 / Math.Max(1, total), name);
                        continue;
                    }

                    if (File.Exists(dst))
                    {
                        try { File.SetAttributes(dst, FileAttributes.Normal); } catch { }
                    }

                    // 覆盖主程序前留一份旧版备份
                    if (string.Equals(name, ExeName, StringComparison.OrdinalIgnoreCase) && File.Exists(dst))
                    {
                        try { File.Copy(dst, dst + ".bak", true); } catch { }
                    }

                    using (Stream es = e.Open())
                    using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        es.CopyTo(fs);
                    }

                    done++;
                    if (progress != null) progress(done * 100 / Math.Max(1, total), name);
                }
            }

            string exe = Path.Combine(dir, ExeName);
            string ico = Path.Combine(dir, "app_f.ico");
            string iconRef = File.Exists(ico) ? ico + ",0" : exe + ",0";

            if (desktopShortcut)
            {
                string desk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
                ShellLink.Create(desk, exe, "", iconRef, AppName + " - 客服话术速答", dir);
            }

            if (addStartMenu)
            {
                string group = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName);
                Directory.CreateDirectory(group);
                ShellLink.Create(Path.Combine(group, AppName + ".lnk"), exe, "", iconRef, AppName + " - 客服话术速答", dir);
                string uninst = Path.Combine(dir, "uninstall.exe");
                if (File.Exists(uninst))
                    ShellLink.Create(Path.Combine(group, "卸载" + AppName + ".lnk"), uninst, "", uninst + ",0", "卸载" + AppName, dir);
            }

            try { File.WriteAllText(Path.Combine(dir, "__fr_uninst_flag__.txt"), "uninstaller"); } catch { }

            return done;
        }
    }

    internal static class ShellLink
    {
        internal static void Create(string lnkPath, string target, string args, string iconPath, string desc, string workDir)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return;
                object shell = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { args ?? "" });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir ?? "" });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { iconPath ?? "" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { desc ?? "" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch { }
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly string _defaultDir;
        private TextBox _pathBox;
        private CheckBox _desk;
        private CheckBox _startMenu;
        private CheckBox _launch;
        private ProgressBar _bar;
        private Label _status;
        private Button _go;
        private Button _cancel;
        private bool _busy;
        private bool _done;

        internal SetupForm(string dir)
        {
            _defaultDir = dir;
            Text = "速答 安装程序";
            try { Icon ic = Program.LoadAppIcon(); if (ic != null) Icon = ic; } catch { }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 372);
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei", 9.5f);
            DoubleBuffered = true;

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 92;
            head.Paint += HeadPaint;
            Controls.Add(head);

            Label t = MakeLabel("速答", 24f, FontStyle.Bold, Color.White, 24, 18);
            t.Parent = head;
            Label sub = MakeLabel("安装程序  v" + Program.AppVer + " · 完整版   图文话术 · 单文件话术库", 9f, FontStyle.Regular, Color.FromArgb(226, 234, 252), 26, 56);
            sub.Parent = head;

            Label l1 = MakeLabel("安装位置", 9.5f, FontStyle.Regular, Color.FromArgb(120, 128, 140), 26, 112);
            Controls.Add(l1);

            _pathBox = new TextBox();
            _pathBox.Text = _defaultDir;
            _pathBox.SetBounds(26, 134, 380, 26);
            _pathBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_pathBox);

            Button browse = FlatButton("浏览...", false);
            browse.SetBounds(416, 133, 78, 28);
            browse.Click += delegate
            {
                using (FolderBrowserDialog fb = new FolderBrowserDialog())
                {
                    fb.Description = "选择速答的安装位置";
                    fb.SelectedPath = Directory.Exists(_pathBox.Text) ? _pathBox.Text : Program.DefaultDir();
                    if (fb.ShowDialog(this) == DialogResult.OK) _pathBox.Text = fb.SelectedPath;
                }
            };
            Controls.Add(browse);

            _desk = MakeCheck("创建桌面快捷方式", 26, 176, true);
            _startMenu = MakeCheck("添加到开始菜单", 26, 202, true);
            _launch = MakeCheck("安装完成后启动速答", 26, 228, true);
            Controls.Add(_desk);
            Controls.Add(_startMenu);
            Controls.Add(_launch);

            _bar = new ProgressBar();
            _bar.SetBounds(26, 266, 468, 8);
            _bar.Style = ProgressBarStyle.Continuous;
            Controls.Add(_bar);

            _status = MakeLabel("将安装 28 个文件：主程序、图标、卸载程序、使用说明书与 .fkb 规范、23 个话术库（不覆盖已有的 FastReply.config.xml）",
                8.5f, FontStyle.Regular, Color.FromArgb(140, 147, 159), 26, 280);
            _status.AutoSize = false;
            _status.SetBounds(26, 280, 468, 36);
            Controls.Add(_status);

            _go = FlatButton("开始安装", true);
            _go.SetBounds(306, 322, 96, 34);
            _go.Click += delegate
            {
                if (_done)
                {
                    if (_launch.Checked) Launch((_pathBox.Text ?? "").Trim());
                    Close();
                    return;
                }
                StartInstall();
            };
            Controls.Add(_go);

            _cancel = FlatButton("取消", false);
            _cancel.SetBounds(410, 322, 84, 34);
            _cancel.Click += delegate { if (!_busy) Close(); };
            Controls.Add(_cancel);
        }

        private void HeadPaint(object sender, PaintEventArgs e)
        {
            Panel p = (Panel)sender;
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, p.Width, p.Height),
                Color.FromArgb(43, 108, 246), Color.FromArgb(86, 140, 250), 0f))
                e.Graphics.FillRectangle(b, p.ClientRectangle);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                e.Graphics.FillRectangle(b, 0, p.Height - 1, p.Width, 1);
        }

        private Label MakeLabel(string text, float size, FontStyle style, Color color, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Microsoft YaHei", size, style);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            return l;
        }

        private CheckBox MakeCheck(string text, int x, int y, bool check)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Checked = check;
            c.ForeColor = Color.FromArgb(60, 68, 82);
            c.Location = new Point(x, y);
            return c;
        }

        private Button FlatButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(214, 219, 228);
            b.BackColor = primary ? Color.FromArgb(43, 108, 246) : Color.White;
            b.ForeColor = primary ? Color.White : Color.FromArgb(70, 78, 92);
            b.Font = new Font("Microsoft YaHei", 9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private void StartInstall()
        {
            if (_busy) return;
            string dir = (_pathBox.Text ?? "").Trim();
            if (dir.Length == 0)
            {
                MessageBox.Show(this, "请填写安装位置。", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try { dir = Path.GetFullPath(dir); }
            catch
            {
                MessageBox.Show(this, "安装位置路径不合法。", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _busy = true;
            _pathBox.Enabled = false;
            _desk.Enabled = false;
            _startMenu.Enabled = false;
            _launch.Enabled = false;
            _go.Enabled = false;
            _cancel.Enabled = false;
            _bar.Value = 0;

            BackgroundWorker bw = new BackgroundWorker();
            bw.DoWork += delegate(object o, DoWorkEventArgs ea)
            {
                try
                {
                    string d = (string)ea.Argument;
                    Program.Install(d, _desk.Checked, _startMenu.Checked, delegate(int pct, string name)
                    {
                        try { BeginInvoke((MethodInvoker)delegate { _bar.Value = Math.Max(0, Math.Min(100, pct)); _status.Text = "正在释放：" + name; }); }
                        catch { }
                    });
                }
                catch (Exception ex) { ea.Result = ex; }
            };
            bw.RunWorkerCompleted += delegate(object o, RunWorkerCompletedEventArgs ea)
            {
                _busy = false;
                _cancel.Enabled = true;
                Exception err = ea.Result as Exception;
                if (err != null)
                {
                    _go.Enabled = true;
                    _pathBox.Enabled = true;
                    _desk.Enabled = true;
                    _startMenu.Enabled = true;
                    _launch.Enabled = true;
                    _status.Text = "安装失败：" + err.Message;
                    MessageBox.Show(this, "安装没有完成：\r\n\r\n" + err.Message
                        + "\r\n\r\n如果提示文件被占用，请先在托盘退出速答再装一次。", Program.AppName,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _done = true;
                _bar.Value = 100;
                _status.Text = "安装完成，位置：" + dir;
                _go.Text = "完成";
                _cancel.Visible = false;
                if (_launch.Checked) Launch(dir);
            };
            bw.RunWorkerAsync(dir);
        }

        private void Launch(string dir)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(dir, Program.ExeName));
                psi.WorkingDirectory = dir;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "启动失败：" + ex.Message + "\r\n可以直接双击目录里的 " + Program.ExeName + "。",
                    Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
