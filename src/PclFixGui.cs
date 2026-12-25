// ============================================================================
// PclFixGui - PCL2 原版游戏下载修复器（图形界面版 · Material Design 3 风格）
// WinForms + .NET Framework 4.x，系统自带 csc.exe 编译，零第三方依赖
// 许可：MIT License
// ============================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using PclFixCore;

namespace PclFixGui
{
    // ---------------- MD3 配色（蓝色 seed，light scheme） ----------------
    static class Md
    {
        public static readonly Color Primary = Color.FromArgb(0x2B, 0x5C, 0xD7);
        public static readonly Color OnPrimary = Color.White;
        public static readonly Color PrimaryHover = Color.FromArgb(0x3B, 0x69, 0xE2);
        public static readonly Color PrimaryPressed = Color.FromArgb(0x22, 0x50, 0xB4);
        public static readonly Color PrimaryContainer = Color.FromArgb(0xDD, 0xE1, 0xFF);
        public static readonly Color OnPrimaryContainer = Color.FromArgb(0x00, 0x12, 0x57);
        public static readonly Color SecondaryContainer = Color.FromArgb(0xE0, 0xE1, 0xF9);
        public static readonly Color SecondaryContainerHover = Color.FromArgb(0xD4, 0xD7, 0xF7);
        public static readonly Color OnSecondaryContainer = Color.FromArgb(0x1A, 0x1C, 0x32);
        public static readonly Color Surface = Color.FromArgb(0xFB, 0xF8, 0xFF);
        public static readonly Color SurfaceContainer = Color.FromArgb(0xEF, 0xED, 0xF4);
        public static readonly Color SurfaceContainerHigh = Color.FromArgb(0xE9, 0xE7, 0xEE);
        public static readonly Color OnSurface = Color.FromArgb(0x1B, 0x1B, 0x21);
        public static readonly Color OnSurfaceVariant = Color.FromArgb(0x46, 0x46, 0x4F);
        public static readonly Color Outline = Color.FromArgb(0x76, 0x76, 0x80);
        public static readonly Color Error = Color.FromArgb(0xBA, 0x1A, 0x1A);
        public static readonly Color Success = Color.FromArgb(0x00, 0x6A, 0x60);   // teal：已打补丁
        public static readonly Color Warning = Color.FromArgb(0x9A, 0x4B, 0x00);   // amber：未打补丁
        public static readonly Color DisabledBg = Color.FromArgb(0xE2, 0xE1, 0xE8);
        public static readonly Color DisabledFg = Color.FromArgb(0x9C, 0x9B, 0xA6);

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // ---------------- MD3 按钮（自绘，Filled / FilledTonal / Outlined / Text） ----------------
    sealed class MdButton : Control
    {
        public enum MdKind { Filled, FilledTonal, Outlined, Text }

        MdKind kind = MdKind.Filled;
        int radius = 22;
        bool hover, pressed;

        public MdButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Md.Surface;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            Size = new Size(160, 44);
            TabStop = false;
        }

        public MdKind Kind { get { return kind; } set { kind = value; Invalidate(); } }
        public int Radius { get { return radius; } set { radius = value; Invalidate(); } }

        // UIA 可访问性：让自绘按钮在辅助功能树中可见、可调用
        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new MdButtonAccessible(this);
        }

        sealed class MdButtonAccessible : Control.ControlAccessibleObject
        {
            MdButton owner;
            public MdButtonAccessible(MdButton o) : base(o) { owner = o; }
            public override string Name { get { return owner.Text; } }
            public override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
            public override void DoDefaultAction() { owner.OnClick(EventArgs.Empty); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (pressed) { pressed = false; Invalidate(); } base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Md.Rounded(rect, radius))
            {
                Color bg = Color.Transparent, fg = Md.Primary, border = Color.Transparent;
                if (!Enabled)
                {
                    bg = Md.DisabledBg; fg = Md.DisabledFg;
                }
                else
                {
                    switch (kind)
                    {
                        case MdKind.Filled:
                            bg = pressed ? Md.PrimaryPressed : (hover ? Md.PrimaryHover : Md.Primary);
                            fg = Md.OnPrimary;
                            break;
                        case MdKind.FilledTonal:
                            bg = pressed ? Md.SecondaryContainer : (hover ? Md.SecondaryContainerHover : Md.SecondaryContainer);
                            fg = Md.OnSecondaryContainer;
                            break;
                        case MdKind.Outlined:
                            bg = hover ? Md.SurfaceContainer : Md.Surface;
                            fg = Md.Primary;
                            border = Md.Outline;
                            break;
                        case MdKind.Text:
                            bg = hover ? Md.SurfaceContainer : Md.Surface;
                            fg = Md.Primary;
                            break;
                    }
                }
                if (bg != Color.Transparent) using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                if (border != Color.Transparent) using (var p = new Pen(border, 1.2F)) g.DrawPath(p, path);
                TextRenderer.DrawText(g, Text, Font, rect, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ---------------- MD3 卡片（自绘圆角 surface-container） ----------------
    sealed class MdCard : Panel
    {
        int radius = 16;
        Color fill = Md.SurfaceContainer;
        public MdCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = fill;
        }
        public int Radius { get { return radius; } set { radius = value; UpdateRegion(); Invalidate(); } }
        public Color FillColor { get { return fill; } set { fill = value; BackColor = value; Invalidate(); } }
        // 圆角外区域裁剪给父控件绘制，避免露出未初始化的黑色表面（圆角黑边）
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }
        void UpdateRegion()
        {
            if (Width < 2 || Height < 2) return;
            using (var path = Md.Rounded(new Rectangle(0, 0, Width, Height), radius))
                Region = new Region(path);
        }
        protected override void OnControlAdded(ControlEventArgs e)
        {
            var l = e.Control as Label;
            if (l != null && l.BackColor == Color.Transparent) l.BackColor = fill;
            base.OnControlAdded(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(fill))
            using (var path = Md.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), radius))
                g.FillPath(b, path);
        }
    }

    // ---------------- 主窗口 ----------------
    public sealed class MainForm : Form
    {
        TextBox pathBox;
        Label statusLabel;
        Label infoLabel;
        MdButton btnPatch, btnRestore, btnBrowse, btnRefresh, btnGithub;
        TextBox logBox;
        string currentPath;
        PclFixResult last;

        public MainForm(string initial)
        {
            Text = "PCL2 原版下载修复器";
            ClientSize = new Size(680, 544);
            MinimumSize = new Size(680, 544);
            BackColor = Md.Surface;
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
                SetState(PatchState.NotApplicable, "未找到 PCL 主程序", "");
            }
        }

        // ---------------- UI ----------------
        void BuildUi()
        {
            // 标题区
            var title = new Label
            {
                Text = "PCL2 原版下载修复器",
                Location = new Point(16, 12),
                AutoSize = true,
                ForeColor = Md.OnSurface,
                Font = new Font("Microsoft YaHei UI", 19F, FontStyle.Bold)
            };
            Controls.Add(title);
            var subtitle = new Label
            {
                Text = "恢复「下载 → 原版游戏」入口 ｜ 仅改 5 字节，可一键还原",
                Location = new Point(18, 50),
                AutoSize = true,
                ForeColor = Md.OnSurfaceVariant,
                Font = new Font("Microsoft YaHei UI", 9.5F)
            };
            Controls.Add(subtitle);

            // 卡片 A：文件选择
            var cardA = new MdCard
            {
                Location = new Point(16, 78),
                Size = new Size(648, 96),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var lblPath = new Label
            {
                Text = "PCL 主程序",
                Location = new Point(14, 10),
                AutoSize = true,
                ForeColor = Md.OnSurface,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold)
            };
            cardA.Controls.Add(lblPath);
            var inputCard = new MdCard
            {
                Location = new Point(14, 36),
                Size = new Size(438, 34),
                Radius = 17,
                FillColor = Md.SurfaceContainerHigh
            };
            pathBox = new TextBox
            {
                Location = new Point(12, 8),
                Width = 414,
                BorderStyle = BorderStyle.None,
                BackColor = Md.SurfaceContainerHigh,
                ForeColor = Md.OnSurface,
                Font = new Font("Microsoft YaHei UI", 9F)
            };
            inputCard.Controls.Add(pathBox);
            cardA.Controls.Add(inputCard);
            btnBrowse = new MdButton
            {
                Text = "浏览",
                Location = new Point(462, 36),
                Size = new Size(58, 34),
                Radius = 17,
                Kind = MdButton.MdKind.Text,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold)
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
            cardA.Controls.Add(btnBrowse);
            btnRefresh = new MdButton
            {
                Text = "重新检测",
                Location = new Point(528, 36),
                Size = new Size(106, 34),
                Radius = 17,
                Kind = MdButton.MdKind.FilledTonal,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold)
            };
            btnRefresh.Click += (s, e) => RefreshState();
            cardA.Controls.Add(btnRefresh);
            Controls.Add(cardA);

            // 卡片 B：状态
            var cardB = new MdCard
            {
                Location = new Point(16, 186),
                Size = new Size(648, 104),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            statusLabel = new Label
            {
                Location = new Point(16, 14),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 15.5F, FontStyle.Bold),
                ForeColor = Md.OnSurfaceVariant,
                Text = "请选择 PCL 主程序"
            };
            cardB.Controls.Add(statusLabel);
            infoLabel = new Label
            {
                Location = new Point(16, 56),
                AutoSize = true,
                MaximumSize = new Size(616, 0),
                ForeColor = Md.OnSurfaceVariant,
                Font = new Font("Microsoft YaHei UI", 8.5F),
                Text = "可拖入 exe、浏览选择，或点击「重新检测」自动查找"
            };
            cardB.Controls.Add(infoLabel);
            Controls.Add(cardB);

            // 按钮行
            btnPatch = new MdButton
            {
                Text = "打补丁",
                Location = new Point(16, 302),
                Size = new Size(168, 48),
                Kind = MdButton.MdKind.Filled,
                Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
                Enabled = false
            };
            btnPatch.Click += OnPatchClick;
            Controls.Add(btnPatch);

            btnRestore = new MdButton
            {
                Text = "还原备份",
                Location = new Point(196, 302),
                Size = new Size(132, 48),
                Kind = MdButton.MdKind.FilledTonal,
                Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold),
                Enabled = false
            };
            btnRestore.Click += OnRestoreClick;
            Controls.Add(btnRestore);

            btnGithub = new MdButton
            {
                Text = "GitHub 项目主页",
                Location = new Point(340, 302),
                Size = new Size(160, 48),
                Kind = MdButton.MdKind.Outlined,
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
            };
            btnGithub.Click += (s, e) =>
            {
                try { Process.Start("https://github.com/tbzuowen-max/PCL2-Download-Fix-2.99.2.0"); }
                catch (Exception ex) { Log("打开浏览器失败：" + ex.Message); }
            };
            Controls.Add(btnGithub);

            // 卡片 C：日志
            var cardC = new MdCard
            {
                Location = new Point(16, 362),
                Size = new Size(648, 166),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            logBox = new TextBox
            {
                Location = new Point(12, 10),
                Size = new Size(624, 146),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Md.SurfaceContainer,
                ForeColor = Md.OnSurface,
                Font = new Font("Consolas", 9F),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            cardC.Controls.Add(logBox);
            Controls.Add(cardC);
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
                case PatchState.Patched: c = Md.Success; break;
                case PatchState.NotPatched: c = Md.Warning; break;
                case PatchState.NotApplicable: c = Md.OnSurfaceVariant; break;
                default: c = Md.Error; break;
            }
            statusLabel.ForeColor = c;
            statusLabel.Text = message;
            btnPatch.Enabled = state == PatchState.NotPatched;
            btnRestore.Enabled = File.Exists(Path.GetFullPath(path) + ".bak");
            if (last != null && state != PatchState.Error)
            {
                string sha = last.Sha256.Length >= 12 ? last.Sha256.Substring(0, 12) : last.Sha256;
                infoLabel.Text = string.Format("版本 {0}　·　{1:N0} 字节　·　SHA-256 {2}…　·　{3}",
                    string.IsNullOrEmpty(last.AssemblyVersion) ? "?" : last.AssemblyVersion,
                    last.FileSize, sha, path);
            }
            else if (last != null && !string.IsNullOrEmpty(path))
            {
                infoLabel.Text = "无法读取程序集信息：" + path;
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
}
