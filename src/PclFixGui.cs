// ============================================================================
// PclFixGui - PCL2 原版游戏下载修复器（图形界面版）
// WinForms + .NET Framework 4.x，系统自带 csc.exe 编译，零第三方依赖
// 许可：MIT License
// ============================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using PclFixCore;

namespace PclFixGui
{
    public static class Entry
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string initial = args.Length > 0 ? args[0] : null;
            Application.Run(new MainForm(initial));
            return 0;
        }
    }

    public sealed class MainForm : Form
    {
        TextBox pathBox;
        Label statusLabel;
        Label infoLabel;
        Button btnPatch, btnRestore, btnRefresh, btnBrowse, btnGithub;
        TextBox logBox;
        string currentPath;
        PclFixResult last;

        public MainForm(string initial)
        {
            Text = "PCL2 原版下载修复器";
            ClientSize = new Size(640, 480);
            MinimumSize = new Size(640, 480);
            Font = new Font("Microsoft YaHei UI", 9F);
            BuildUi();
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            string auto = null;
            if (initial != null && File.Exists(initial)) auto = initial;
            if (auto == null) auto = AutoDetect();
            if (auto != null)
            {
                pathBox.Text = auto;
                RefreshState();
            }
            else
            {
                SetState(PatchState.NotApplicable, "未找到 PCL 主程序：请拖入或浏览选择 Plain Craft Launcher 2.exe", "");
            }
        }

        // ---------------- UI ----------------
        void BuildUi()
        {
            var lblPath = new Label { Text = "PCL 主程序路径：", Location = new Point(16, 18), AutoSize = true };
            Controls.Add(lblPath);

            pathBox = new TextBox
            {
                Location = new Point(16, 40),
                Width = 470,
                Height = 26,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(pathBox);

            btnBrowse = new Button
            {
                Text = "浏览…",
                Location = new Point(496, 38),
                Width = 60,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnBrowse.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Filter = "PCL 主程序|Plain Craft Launcher 2*.exe|EXE 文件|*.exe|所有文件|*.*";
                    dlg.Title = "选择 PCL 主程序";
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        pathBox.Text = dlg.FileName;
                        RefreshState();
                    }
                }
            };
            Controls.Add(btnBrowse);

            btnRefresh = new Button
            {
                Text = "重新检测",
                Location = new Point(562, 38),
                Width = 66,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnRefresh.Click += (s, e) => RefreshState();
            Controls.Add(btnRefresh);

            // 状态面板
            var pan = new Panel
            {
                Location = new Point(16, 76),
                Size = new Size(612, 96),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.FromArgb(248, 249, 250)
            };
            statusLabel = new Label
            {
                Location = new Point(20, 14),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold),
                Text = "请选择 PCL 主程序"
            };
            pan.Controls.Add(statusLabel);
            infoLabel = new Label
            {
                Location = new Point(20, 56),
                AutoSize = true,
                ForeColor = Color.FromArgb(90, 90, 90),
                Text = ""
            };
            pan.Controls.Add(infoLabel);
            Controls.Add(pan);

            // 按钮行
            btnPatch = new Button
            {
                Text = "打 补 丁",
                Location = new Point(16, 186),
                Size = new Size(140, 44),
                Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
                Enabled = false
            };
            btnPatch.Click += OnPatchClick;
            Controls.Add(btnPatch);

            btnRestore = new Button
            {
                Text = "还原备份",
                Location = new Point(166, 186),
                Size = new Size(110, 44),
                Enabled = false
            };
            btnRestore.Click += OnRestoreClick;
            Controls.Add(btnRestore);

            btnGithub = new Button
            {
                Text = "GitHub 项目主页",
                Location = new Point(286, 186),
                Size = new Size(140, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            btnGithub.Click += (s, e) =>
            {
                try { Process.Start("https://github.com/tbzuowen-max/PCL2-Download-Fix-2.99.2.0"); }
                catch (Exception ex) { Log("打开浏览器失败：" + ex.Message); }
            };
            Controls.Add(btnGithub);

            // 日志框
            logBox = new TextBox
            {
                Location = new Point(16, 244),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White,
                Font = new Font("Consolas", 9F)
            };
            logBox.Size = new Size(612, 220);
            Controls.Add(logBox);
        }

        // ---------------- 行为 ----------------
        void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            pathBox.Text = files[0];
            RefreshState();
        }

        static string AutoDetect()
        {
            var candidates = new List<string>();
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(Application.StartupPath, "Plain Craft Launcher 2.exe"));
            candidates.Add(Path.Combine(desktop, "Minecraft", "PCL", "Plain Craft Launcher 2.exe"));
            candidates.Add(Path.Combine(desktop, "Minecraft", "Plain Craft Launcher 2.exe"));
            candidates.Add(Path.Combine(profile, "Downloads", "Plain Craft Launcher 2.exe"));
            candidates.Add(Path.Combine(profile, "Downloads", "Plain Craft Launcher 2.99.2.0.exe"));
            foreach (var p in candidates)
                if (File.Exists(p)) return p;
            return null;
        }

        void RefreshState()
        {
            currentPath = pathBox.Text.Trim();
            logBox.Clear();
            if (string.IsNullOrEmpty(currentPath) || !File.Exists(currentPath))
            {
                SetState(PatchState.Error, "文件不存在或未选择", "");
                return;
            }
            Log("正在分析：" + currentPath);
            last = PclFixEngine.Analyze(currentPath);
            foreach (var d in last.Details) Log(d);
            SetState(last.State, last.Message, currentPath);
            Log("完成。");
        }

        void SetState(PatchState state, string message, string path)
        {
            Color c;
            switch (state)
            {
                case PatchState.Patched: c = Color.FromArgb(39, 174, 96); break;
                case PatchState.NotPatched: c = Color.FromArgb(230, 126, 34); break;
                case PatchState.NotApplicable: c = Color.FromArgb(127, 140, 141); break;
                default: c = Color.FromArgb(192, 57, 43); break;
            }
            statusLabel.ForeColor = c;
            statusLabel.Text = message;
            btnPatch.Enabled = state == PatchState.NotPatched;
            btnRestore.Enabled = File.Exists(Path.GetFullPath(path) + ".bak");
            if (last != null)
            {
                string sha = last.Sha256.Length >= 12 ? last.Sha256.Substring(0, 12) : last.Sha256;
                infoLabel.Text = string.Format("版本 {0} ｜ 大小 {1:N0} 字节 ｜ SHA-256 {2}… ｜ {3}",
                    string.IsNullOrEmpty(last.AssemblyVersion) ? "?" : last.AssemblyVersion,
                    last.FileSize, sha, path);
            }
        }

        void OnPatchClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(currentPath)) return;
            Log("开始打补丁……");
            btnPatch.Enabled = false;
            try
            {
                last = PclFixEngine.ApplyPatch(currentPath);
                foreach (var d in last.Details) Log(d);
                Log(last.Message);
                SetState(last.State, last.Message, currentPath);
            }
            catch (Exception ex)
            {
                Log("异常：" + ex.Message);
                SetState(PatchState.Error, "打补丁异常：" + ex.Message, currentPath);
            }
        }

        void OnRestoreClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(currentPath)) return;
            var answer = MessageBox.Show(this,
                "确定要从备份还原吗？\n\n将用 " + currentPath + ".bak\n覆盖当前文件。",
                "确认还原", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (answer != DialogResult.OK) return;
            Log("开始还原备份……");
            last = PclFixEngine.RestoreBackup(currentPath);
            foreach (var d in last.Details) Log(d);
            Log(last.Message);
            SetState(last.State, last.Message, currentPath);
        }

        void Log(string text)
        {
            logBox.AppendText(text + Environment.NewLine);
        }
    }
}
