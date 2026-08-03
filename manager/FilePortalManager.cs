using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("本地文件展示门户 管理器")]
[assembly: System.Reflection.AssemblyDescription("本地文件展示门户的只读桌面管理器")]
[assembly: System.Reflection.AssemblyCompany("本地文件展示门户")]
[assembly: System.Reflection.AssemblyProduct("本地文件展示门户")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace FilePortalManager
{
    internal static class Palette
    {
        public static readonly Color Navy = Color.FromArgb(252, 252, 253);
        public static readonly Color NavySoft = Color.FromArgb(241, 241, 243);
        public static readonly Color Page = Color.FromArgb(245, 245, 246);
        public static readonly Color White = Color.FromArgb(255, 255, 255);
        public static readonly Color Ink = Color.FromArgb(30, 30, 32);
        public static readonly Color Muted = Color.FromArgb(105, 105, 112);
        public static readonly Color Line = Color.FromArgb(224, 224, 227);
        public static readonly Color Blue = Color.FromArgb(42, 42, 45);
        public static readonly Color BlueHover = Color.FromArgb(64, 64, 68);
        public static readonly Color BluePale = Color.FromArgb(241, 241, 243);
        public static readonly Color Green = Color.FromArgb(35, 135, 95);
        public static readonly Color GreenPale = Color.FromArgb(237, 247, 242);
        public static readonly Color Lime = Color.FromArgb(35, 135, 95);
        public static readonly Color Amber = Color.FromArgb(174, 112, 22);
        public static readonly Color Red = Color.FromArgb(196, 55, 55);
        public static readonly Color Gray = Color.FromArgb(145, 145, 151);
        public static readonly Color Shadow = Color.FromArgb(34, 24, 24, 27);
    }

    internal static class DrawingTools
    {
        public static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            int diameter = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            Rectangle arc = new Rectangle(bounds.X, bounds.Y, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class CardPanel : Panel
    {
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public int Radius { get; set; }

        public CardPanel()
        {
            FillColor = Palette.White;
            BorderColor = Palette.Line;
            Radius = 14;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentColor = Parent == null ? Palette.Page : Parent.BackColor;
            if (parentColor == Color.Transparent) parentColor = Palette.Page;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = DrawingTools.RoundedRectangle(rect, Radius))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.FillPath(brush, path);
                if (BorderColor.A > 0) e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }
    }

    internal sealed class ModernButton : Button
    {
        private bool hovering;
        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color TextColor { get; set; }
        public Color BorderColor { get; set; }
        public int Radius { get; set; }
        public bool AlignLeft { get; set; }

        public ModernButton()
        {
            NormalColor = Palette.Blue;
            HoverColor = Palette.BlueHover;
            TextColor = Palette.White;
            BorderColor = Color.Transparent;
            Radius = 9;
            AlignLeft = false;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovering = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color fill = Enabled ? (hovering ? HoverColor : NormalColor) : Color.FromArgb(235, 238, 243);
            Color fore = Enabled ? TextColor : Color.FromArgb(155, 163, 176);
            using (GraphicsPath path = DrawingTools.RoundedRectangle(rect, Radius))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.FillPath(brush, path);
                if (BorderColor.A > 0) e.Graphics.DrawPath(pen, path);
            }
            Rectangle textRect = AlignLeft ? new Rectangle(18, 0, Math.Max(1, Width - 28), Height) : ClientRectangle;
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            flags |= AlignLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, fore, flags);
        }
    }

    internal sealed class StatusDot : Control
    {
        public Color DotColor { get; set; }

        public StatusDot()
        {
            DotColor = Palette.Gray;
            Size = new Size(12, 12);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(45, DotColor)))
            using (SolidBrush dot = new SolidBrush(DotColor))
            {
                e.Graphics.FillEllipse(halo, 0, 0, Width, Height);
                e.Graphics.FillEllipse(dot, 3, 3, Math.Max(1, Width - 6), Math.Max(1, Height - 6));
            }
        }
    }

    internal sealed class ToggleOption : CheckBox
    {
        public ToggleOption()
        {
            AutoSize = false;
            Height = 34;
            Cursor = Cursors.Hand;
            ForeColor = Palette.Ink;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Math.Max(1, Width - 58), Height), ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            Rectangle track = new Rectangle(Math.Max(0, Width - 48), 7, 44, 22);
            using (GraphicsPath path = DrawingTools.RoundedRectangle(track, 11))
            using (SolidBrush brush = new SolidBrush(Checked ? Palette.Blue : Color.FromArgb(205, 212, 222)))
            {
                e.Graphics.FillPath(brush, path);
            }
            int knobX = Checked ? track.Right - 19 : track.Left + 3;
            using (SolidBrush knob = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(knob, knobX, track.Top + 3, 16, 16);
            }
        }
    }

    internal enum PortalState
    {
        Stopped,
        Starting,
        Running,
        Stopping,
        External,
        Occupied,
        Error
    }

    internal sealed class IndexSummary
    {
        public long Files;
        public long Folders;
        public long Bytes;
        public long CoreFiles;
        public long Errors;
        public DateTime GeneratedAt;
    }

    internal sealed class ManagerForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll")]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct JobBasicLimitInformation
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobExtendedLimitInformation
        {
            public JobBasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        private const uint JobObjectLimitKillOnJobClose = 0x00002000;
        private const int JobObjectExtendedLimitInformation = 9;

        private readonly string projectRoot;
        private readonly string dataDirectory;
        private readonly string logPath;
        private readonly string settingsPath;
        private readonly object logLock = new object();
        private readonly object processLock = new object();

        private Panel contentArea;
        private Panel pageHost;
        private Panel dashboardPage;
        private Panel indexPage;
        private Panel logsPage;
        private Panel settingsPage;
        private Label pageTitle;
        private Label topSourceLabel;
        private Label topStateLabel;
        private StatusDot topStatusDot;
        private Dictionary<string, ModernButton> navButtons = new Dictionary<string, ModernButton>();

        private CardPanel heroCard;
        private StatusDot heroStatusDot;
        private Label heroStateLabel;
        private Label heroDescriptionLabel;
        private Label heroAddressLabel;
        private Label heroUptimeLabel;
        private ModernButton startButton;
        private ModernButton openButton;
        private ModernButton restartButton;
        private ModernButton stopButton;

        private Label statFilesValue;
        private Label statFoldersValue;
        private Label statSizeValue;
        private Label statIndexValue;
        private Label dashboardIndexStatus;
        private Label dashboardSourcePath;
        private TextBox dashboardLogBox;
        private ModernButton dashboardRefreshButton;

        private Label indexStateLabel;
        private Label indexSourceLabel;
        private Label indexFilesValue;
        private Label indexCoreValue;
        private Label indexFoldersValue;
        private Label indexTechnicalValue;
        private Label indexErrorsValue;
        private Label indexGeneratedValue;
        private ProgressBar indexProgress;
        private ModernButton indexRefreshButton;

        private TextBox fullLogBox;
        private ModernButton copyLogButton;
        private ModernButton clearLogButton;

        private TextBox sourceInput;
        private NumericUpDown portInput;
        private ToggleOption autoOpenToggle;
        private ToggleOption autoStartToggle;
        private Label settingsNodeLabel;

        private NotifyIcon trayIcon;
        private System.Windows.Forms.Timer statusTimer;
        private System.Windows.Forms.Timer logTimer;
        private Process portalProcess;
        private Process indexProcess;
        private IntPtr portalJob = IntPtr.Zero;
        private DateTime portalStartedAt;
        private DateTime startupDeadline;
        private string sourceRoot = @"E:\FILE";
        private int port = 3000;
        private string activeSourceRoot = @"E:\FILE";
        private int activePort = 3000;
        private bool autoOpen = true;
        private bool autoStart = false;
        private bool operationBusy;
        private bool indexBusy;
        private bool startupPending;
        private bool stopping;
        private bool restartAfterStop;
        private bool openAfterStart;
        private bool ownedPortal;
        private bool closing;
        private int healthCheckActive;
        private PortalState currentState = PortalState.Stopped;
        private IndexSummary currentSummary = new IndexSummary();

        public ManagerForm()
        {
            projectRoot = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            dataDirectory = Path.Combine(projectRoot, ".portal-manager");
            logPath = Path.Combine(dataDirectory, "portal-manager.log");
            settingsPath = Path.Combine(dataDirectory, "settings.ini");
            Directory.CreateDirectory(dataDirectory);
            LoadSettings();
            if (!IsSourcePathSafe(sourceRoot)) sourceRoot = @"E:\FILE";

            Text = "FILE 门户管理器";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(940, 620);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Palette.Page;
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;
            DoubleBuffered = true;
            try { this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildInterface();
            BuildTrayIcon();
            LoadIndexSummary();
            RefreshNodeLabel();
            ApplyPortalState(PortalState.Stopped, "门户服务已停止");
            ShowPage("dashboard");
            AppendLog("管理器已启动；源目录保持只读。", "信息");

            statusTimer = new System.Windows.Forms.Timer();
            statusTimer.Interval = 1000;
            statusTimer.Tick += delegate { UpdateUptime(); BeginHealthCheck(); };
            statusTimer.Start();

            logTimer = new System.Windows.Forms.Timer();
            logTimer.Interval = 1500;
            logTimer.Tick += delegate { RefreshLogViews(); };
            logTimer.Start();

            Shown += delegate
            {
                BeginHealthCheck();
                if (autoStart) BeginInvoke(new MethodInvoker(delegate { StartPortal(); }));
            };
            Resize += OnWindowResize;
            FormClosing += OnManagerClosing;
            KeyDown += OnManagerKeyDown;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ClassStyle |= 0x00020000;
                return parameters;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState != FormWindowState.Minimized && Width > 0 && Height > 0)
            {
                IntPtr region = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, 20, 20);
                if (region != IntPtr.Zero)
                {
                    System.Drawing.Region replacement = null;
                    try { replacement = System.Drawing.Region.FromHrgn(region); }
                    finally { DeleteObject(region); }
                    System.Drawing.Region previous = this.Region;
                    this.Region = replacement;
                    if (previous != null) previous.Dispose();
                }
            }
        }

        private Font UiFont(float size, FontStyle style)
        {
            return new Font("Microsoft YaHei UI", Math.Max(10f, size * 2f), style, GraphicsUnit.Pixel);
        }

        private Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Text = text;
            label.Font = UiFont(size, style);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            return label;
        }

        private ModernButton MakeButton(string text, Color fill, Color hover, Color textColor)
        {
            ModernButton button = new ModernButton();
            button.Text = text;
            button.Font = UiFont(9.2f, FontStyle.Bold);
            button.NormalColor = fill;
            button.HoverColor = hover;
            button.TextColor = textColor;
            button.Size = new Size(104, 42);
            return button;
        }

        private void BuildInterface()
        {
            Panel sidebar = BuildSidebar();
            Controls.Add(sidebar);

            contentArea = new Panel();
            contentArea.Dock = DockStyle.Fill;
            contentArea.BackColor = Palette.Page;
            Controls.Add(contentArea);
            contentArea.BringToFront();

            Panel topBar = BuildTopBar();
            contentArea.Controls.Add(topBar);

            pageHost = new Panel();
            pageHost.Dock = DockStyle.Fill;
            pageHost.BackColor = Palette.Page;
            pageHost.Padding = new Padding(26, 12, 26, 24);
            contentArea.Controls.Add(pageHost);
            pageHost.BringToFront();

            dashboardPage = BuildDashboardPage();
            indexPage = BuildIndexPage();
            logsPage = BuildLogsPage();
            settingsPage = BuildSettingsPage();
            pageHost.Controls.Add(dashboardPage);
            pageHost.Controls.Add(indexPage);
            pageHost.Controls.Add(logsPage);
            pageHost.Controls.Add(settingsPage);
        }

        private Panel BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = 216;
            sidebar.BackColor = Palette.Navy;

            CardPanel logo = new CardPanel();
            logo.Bounds = new Rectangle(24, 26, 42, 42);
            logo.FillColor = Palette.Blue;
            logo.BorderColor = Color.Transparent;
            logo.Radius = 12;
            Label logoText = MakeLabel("F", 17, FontStyle.Bold, Palette.White);
            logoText.AutoSize = false;
            logoText.Dock = DockStyle.Fill;
            logoText.TextAlign = ContentAlignment.MiddleCenter;
            logo.Controls.Add(logoText);
            sidebar.Controls.Add(logo);

            Label brand = MakeLabel("FILE", 13, FontStyle.Bold, Palette.White);
            brand.Location = new Point(78, 27);
            sidebar.Controls.Add(brand);
            Label brandSub = MakeLabel("门户管理器", 8.5f, FontStyle.Regular, Color.FromArgb(148, 163, 184));
            brandSub.Location = new Point(79, 50);
            sidebar.Controls.Add(brandSub);

            Label menuLabel = MakeLabel("管理", 8, FontStyle.Bold, Color.FromArgb(112, 128, 151));
            menuLabel.Location = new Point(25, 106);
            sidebar.Controls.Add(menuLabel);

            AddNavButton(sidebar, "dashboard", "●  控制台", 134);
            AddNavButton(sidebar, "index", "▦  文件索引", 184);
            AddNavButton(sidebar, "logs", "≡  运行日志", 234);
            AddNavButton(sidebar, "settings", "⚙  设置", 284);

            CardPanel safetyCard = new CardPanel();
            safetyCard.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            safetyCard.Bounds = new Rectangle(18, 608, 180, 86);
            safetyCard.FillColor = Palette.NavySoft;
            safetyCard.BorderColor = Color.FromArgb(45, 57, 78);
            safetyCard.Radius = 12;
            Label safetyTitle = MakeLabel("●  只读保护已启用", 8.5f, FontStyle.Bold, Palette.Lime);
            safetyTitle.Location = new Point(15, 15);
            safetyCard.Controls.Add(safetyTitle);
            Label safetyText = MakeLabel("源目录不会被写入、移动\n重命名或删除。", 7.5f, FontStyle.Regular, Color.FromArgb(156, 168, 186));
            safetyText.Location = new Point(15, 40);
            safetyCard.Controls.Add(safetyText);
            sidebar.Controls.Add(safetyCard);

            return sidebar;
        }

        private void AddNavButton(Panel sidebar, string key, string text, int top)
        {
            ModernButton button = MakeButton(text, Palette.Navy, Palette.NavySoft, Color.FromArgb(190, 201, 217));
            button.AlignLeft = true;
            button.Bounds = new Rectangle(14, top, 188, 42);
            button.Radius = 9;
            button.Click += delegate { ShowPage(key); };
            navButtons[key] = button;
            sidebar.Controls.Add(button);
        }

        private Panel BuildTopBar()
        {
            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 72;
            topBar.BackColor = Palette.Page;
            topBar.MouseDown += DragWindow;

            pageTitle = MakeLabel("控制台", 16, FontStyle.Bold, Palette.Ink);
            pageTitle.Location = new Point(28, 23);
            pageTitle.MouseDown += DragWindow;
            topBar.Controls.Add(pageTitle);

            topSourceLabel = MakeLabel(ShortenPath(sourceRoot, 26), 8.5f, FontStyle.Regular, Palette.Muted);
            topSourceLabel.AutoSize = false;
            topSourceLabel.TextAlign = ContentAlignment.MiddleRight;
            topSourceLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            topSourceLabel.Bounds = new Rectangle(530, 21, 230, 30);
            topSourceLabel.MouseDown += DragWindow;
            topBar.Controls.Add(topSourceLabel);

            topStatusDot = new StatusDot();
            topStatusDot.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            topStatusDot.Location = new Point(776, 30);
            topBar.Controls.Add(topStatusDot);

            topStateLabel = MakeLabel("已停止", 8.5f, FontStyle.Bold, Palette.Muted);
            topStateLabel.AutoSize = false;
            topStateLabel.TextAlign = ContentAlignment.MiddleLeft;
            topStateLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            topStateLabel.Bounds = new Rectangle(792, 21, 85, 30);
            topBar.Controls.Add(topStateLabel);

            ModernButton minimize = MakeButton("—", Color.Transparent, Color.FromArgb(232, 236, 242), Palette.Muted);
            minimize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            minimize.Bounds = new Rectangle(881, 18, 38, 34);
            minimize.Radius = 8;
            minimize.Font = UiFont(11, FontStyle.Regular);
            minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            topBar.Controls.Add(minimize);

            ModernButton close = MakeButton("×", Color.Transparent, Color.FromArgb(254, 226, 226), Palette.Muted);
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Bounds = new Rectangle(924, 18, 38, 34);
            close.Radius = 8;
            close.Font = UiFont(14, FontStyle.Regular);
            close.Click += delegate { Close(); };
            topBar.Controls.Add(close);

            topBar.Resize += delegate
            {
                int right = Math.Max(400, topBar.ClientSize.Width - 22);
                close.Location = new Point(right - 38, 18);
                minimize.Location = new Point(right - 81, 18);
                topStateLabel.Location = new Point(right - 170, 21);
                topStatusDot.Location = new Point(right - 186, 30);
                topSourceLabel.Bounds = new Rectangle(Math.Max(230, right - 432), 21, 230, 30);
            };

            return topBar;
        }

        private Panel BuildDashboardPage()
        {
            Panel page = NewPagePanel();
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(0, 630);

            heroCard = new CardPanel();
            heroCard.FillColor = Palette.Navy;
            heroCard.BorderColor = Palette.Navy;
            heroCard.Radius = 16;
            page.Controls.Add(heroCard);

            heroStatusDot = new StatusDot();
            heroStatusDot.Size = new Size(18, 18);
            heroStatusDot.Location = new Point(28, 31);
            heroCard.Controls.Add(heroStatusDot);

            Label statusKicker = MakeLabel("SERVICE STATUS", 7.5f, FontStyle.Bold, Color.FromArgb(133, 151, 177));
            statusKicker.Location = new Point(58, 28);
            heroCard.Controls.Add(statusKicker);

            heroStateLabel = MakeLabel("门户服务已停止", 18, FontStyle.Bold, Palette.White);
            heroStateLabel.Location = new Point(28, 57);
            heroCard.Controls.Add(heroStateLabel);

            heroDescriptionLabel = MakeLabel("启动服务后即可在浏览器中查看文件门户", 9, FontStyle.Regular, Color.FromArgb(177, 191, 211));
            heroDescriptionLabel.Location = new Point(30, 101);
            heroCard.Controls.Add(heroDescriptionLabel);

            heroAddressLabel = MakeLabel(GetPortalUrl(), 8.5f, FontStyle.Regular, Color.FromArgb(137, 154, 179));
            heroAddressLabel.Location = new Point(30, 130);
            heroCard.Controls.Add(heroAddressLabel);

            heroUptimeLabel = MakeLabel("未运行", 8.5f, FontStyle.Bold, Palette.Lime);
            heroUptimeLabel.Location = new Point(260, 130);
            heroCard.Controls.Add(heroUptimeLabel);

            startButton = MakeButton("启动", Palette.Blue, Palette.BlueHover, Palette.White);
            startButton.Click += delegate { StartPortal(); };
            heroCard.Controls.Add(startButton);

            openButton = MakeButton("打开", Palette.Lime, Color.FromArgb(229, 255, 155), Palette.Navy);
            openButton.Click += delegate { OpenPortal(); };
            heroCard.Controls.Add(openButton);

            restartButton = MakeButton("重启", Palette.NavySoft, Color.FromArgb(45, 58, 82), Palette.White);
            restartButton.BorderColor = Color.FromArgb(58, 72, 98);
            restartButton.Click += delegate { RestartPortal(); };
            heroCard.Controls.Add(restartButton);

            stopButton = MakeButton("停止", Palette.Navy, Color.FromArgb(62, 31, 43), Color.FromArgb(255, 151, 160));
            stopButton.BorderColor = Color.FromArgb(116, 53, 64);
            stopButton.Click += delegate { StopPortal(false); };
            heroCard.Controls.Add(stopButton);

            Panel statsContainer = new Panel();
            statsContainer.BackColor = Palette.Page;
            page.Controls.Add(statsContainer);
            statFilesValue = AddStatCard(statsContainer, "已索引文件", "—", "完整可搜索", 0);
            statFoldersValue = AddStatCard(statsContainer, "文件夹", "—", "目录结构", 1);
            statSizeValue = AddStatCard(statsContainer, "文件总大小", "—", "仅统计元数据", 2);
            statIndexValue = AddStatCard(statsContainer, "上次索引", "—", "自动刷新", 3);
            statIndexValue.Font = UiFont(12.5f, FontStyle.Bold);

            CardPanel indexCard = new CardPanel();
            indexCard.FillColor = Palette.White;
            indexCard.BorderColor = Palette.Line;
            indexCard.Radius = 14;
            page.Controls.Add(indexCard);
            Label indexTitle = MakeLabel("文件索引", 11, FontStyle.Bold, Palette.Ink);
            indexTitle.Location = new Point(22, 20);
            indexCard.Controls.Add(indexTitle);
            Label readOnlyTag = MakeLabel("只读", 7.5f, FontStyle.Bold, Palette.Green);
            readOnlyTag.Location = new Point(92, 23);
            indexCard.Controls.Add(readOnlyTag);
            dashboardSourcePath = MakeLabel(sourceRoot, 9, FontStyle.Regular, Palette.Ink);
            dashboardSourcePath.AutoSize = false;
            dashboardSourcePath.Bounds = new Rectangle(22, 61, 360, 24);
            dashboardSourcePath.AutoEllipsis = true;
            indexCard.Controls.Add(dashboardSourcePath);
            dashboardIndexStatus = MakeLabel("等待读取索引信息", 8.3f, FontStyle.Regular, Palette.Muted);
            dashboardIndexStatus.AutoSize = false;
            dashboardIndexStatus.Bounds = new Rectangle(22, 94, 340, 44);
            indexCard.Controls.Add(dashboardIndexStatus);
            dashboardRefreshButton = MakeButton("刷新索引", Palette.BluePale, Color.FromArgb(220, 230, 255), Palette.Blue);
            dashboardRefreshButton.Bounds = new Rectangle(22, 154, 105, 38);
            dashboardRefreshButton.Click += delegate { RefreshIndex(false); };
            indexCard.Controls.Add(dashboardRefreshButton);
            ModernButton sourceFolderButton = MakeButton("查看源目录", Palette.White, Color.FromArgb(245, 247, 250), Palette.Ink);
            sourceFolderButton.BorderColor = Palette.Line;
            sourceFolderButton.Bounds = new Rectangle(137, 154, 112, 38);
            sourceFolderButton.Click += delegate { OpenFolder(sourceRoot); };
            indexCard.Controls.Add(sourceFolderButton);

            CardPanel logCard = new CardPanel();
            logCard.FillColor = Palette.White;
            logCard.BorderColor = Palette.Line;
            logCard.Radius = 14;
            page.Controls.Add(logCard);
            Label logTitle = MakeLabel("近期活动", 11, FontStyle.Bold, Palette.Ink);
            logTitle.Location = new Point(22, 20);
            logCard.Controls.Add(logTitle);
            ModernButton allLogs = MakeButton("查看全部", Palette.White, Color.FromArgb(245, 247, 250), Palette.Blue);
            allLogs.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            allLogs.Bounds = new Rectangle(320, 14, 86, 34);
            allLogs.BorderColor = Palette.Line;
            allLogs.Click += delegate { ShowPage("logs"); };
            logCard.Controls.Add(allLogs);
            dashboardLogBox = MakeLogBox();
            dashboardLogBox.Bounds = new Rectangle(22, 58, 384, 142);
            dashboardLogBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            logCard.Controls.Add(dashboardLogBox);

            page.Resize += delegate { LayoutDashboard(page, statsContainer, indexCard, logCard); };
            return page;
        }

        private Label AddStatCard(Panel parent, string title, string value, string note, int index)
        {
            CardPanel card = new CardPanel();
            card.Name = "stat" + index.ToString();
            card.FillColor = Palette.White;
            card.BorderColor = Palette.Line;
            card.Radius = 13;
            parent.Controls.Add(card);
            Label titleLabel = MakeLabel(title, 8, FontStyle.Regular, Palette.Muted);
            titleLabel.Location = new Point(16, 13);
            card.Controls.Add(titleLabel);
            Label valueLabel = MakeLabel(value, 17, FontStyle.Bold, Palette.Ink);
            valueLabel.Location = new Point(15, 36);
            card.Controls.Add(valueLabel);
            Label noteLabel = MakeLabel(note, 7.2f, FontStyle.Regular, Palette.Gray);
            noteLabel.Location = new Point(16, 71);
            card.Controls.Add(noteLabel);
            return valueLabel;
        }

        private void LayoutDashboard(Panel page, Panel stats, CardPanel indexCard, CardPanel logCard)
        {
            int width = Math.Max(650, page.ClientSize.Width - 14);
            heroCard.Bounds = new Rectangle(0, 4, width, 174);
            int buttonWidth = 88;
            int buttonGap = 8;
            int buttonsTotal = buttonWidth * 4 + buttonGap * 3;
            int buttonX = heroCard.Width - buttonsTotal - 24;
            startButton.Bounds = new Rectangle(buttonX, 112, buttonWidth, 40);
            openButton.Bounds = new Rectangle(buttonX + (buttonWidth + buttonGap), 112, buttonWidth, 40);
            restartButton.Bounds = new Rectangle(buttonX + (buttonWidth + buttonGap) * 2, 112, buttonWidth, 40);
            stopButton.Bounds = new Rectangle(buttonX + (buttonWidth + buttonGap) * 3, 112, buttonWidth, 40);

            stats.Bounds = new Rectangle(0, 192, width, 102);
            int gap = 12;
            int cardWidth = (stats.Width - gap * 3) / 4;
            for (int i = 0; i < 4; i++)
            {
                Control[] found = stats.Controls.Find("stat" + i.ToString(), false);
                if (found.Length > 0) found[0].Bounds = new Rectangle(i * (cardWidth + gap), 0, cardWidth, 102);
            }

            int bottomY = 310;
            int bottomHeight = 222;
            int leftWidth = (int)(width * 0.46);
            indexCard.Bounds = new Rectangle(0, bottomY, leftWidth, bottomHeight);
            logCard.Bounds = new Rectangle(leftWidth + 14, bottomY, width - leftWidth - 14, bottomHeight);
        }

        private Panel BuildIndexPage()
        {
            Panel page = NewPagePanel();
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(0, 610);

            CardPanel summaryCard = new CardPanel();
            summaryCard.FillColor = Palette.White;
            summaryCard.BorderColor = Palette.Line;
            summaryCard.Radius = 16;
            page.Controls.Add(summaryCard);
            Label title = MakeLabel("文件索引", 18, FontStyle.Bold, Palette.Ink);
            title.Location = new Point(26, 25);
            summaryCard.Controls.Add(title);
            Label subtitle = MakeLabel("管理门户展示数据，不会修改源文件", 8.5f, FontStyle.Regular, Palette.Muted);
            subtitle.Location = new Point(28, 61);
            summaryCard.Controls.Add(subtitle);
            indexSourceLabel = MakeLabel(sourceRoot, 10, FontStyle.Regular, Palette.Ink);
            indexSourceLabel.AutoSize = false;
            indexSourceLabel.AutoEllipsis = true;
            indexSourceLabel.Bounds = new Rectangle(28, 102, 590, 24);
            summaryCard.Controls.Add(indexSourceLabel);
            indexStateLabel = MakeLabel("索引已就绪", 8.5f, FontStyle.Bold, Palette.Green);
            indexStateLabel.Location = new Point(28, 139);
            summaryCard.Controls.Add(indexStateLabel);
            indexProgress = new ProgressBar();
            indexProgress.Style = ProgressBarStyle.Marquee;
            indexProgress.MarqueeAnimationSpeed = 28;
            indexProgress.Visible = false;
            indexProgress.Bounds = new Rectangle(28, 169, 390, 7);
            summaryCard.Controls.Add(indexProgress);
            indexRefreshButton = MakeButton("刷新索引", Palette.Blue, Palette.BlueHover, Palette.White);
            indexRefreshButton.Size = new Size(118, 42);
            indexRefreshButton.Click += delegate { RefreshIndex(false); };
            summaryCard.Controls.Add(indexRefreshButton);
            ModernButton openSource = MakeButton("查看源目录", Palette.White, Color.FromArgb(245, 247, 250), Palette.Ink);
            openSource.BorderColor = Palette.Line;
            openSource.Size = new Size(118, 42);
            openSource.Click += delegate { OpenFolder(sourceRoot); };
            summaryCard.Controls.Add(openSource);

            Panel metricPanel = new Panel();
            metricPanel.BackColor = Palette.Page;
            page.Controls.Add(metricPanel);
            indexFilesValue = AddStatCard(metricPanel, "全部文件", "—", "完整索引", 10);
            indexCoreValue = AddStatCard(metricPanel, "作品内容", "—", "默认展示", 11);
            indexFoldersValue = AddStatCard(metricPanel, "文件夹", "—", "目录结构", 12);
            indexTechnicalValue = AddStatCard(metricPanel, "技术文件", "—", "默认折叠", 13);

            CardPanel detailCard = new CardPanel();
            detailCard.FillColor = Palette.White;
            detailCard.BorderColor = Palette.Line;
            detailCard.Radius = 14;
            page.Controls.Add(detailCard);
            Label detailTitle = MakeLabel("最近一次索引结果", 11, FontStyle.Bold, Palette.Ink);
            detailTitle.Location = new Point(22, 20);
            detailCard.Controls.Add(detailTitle);
            AddDetailRow(detailCard, "生成时间", out indexGeneratedValue, 62);
            AddDetailRow(detailCard, "扫描错误", out indexErrorsValue, 104);
            Label safety = MakeLabel("只读扫描 · 原子替换索引 · 不在源目录生成缓存", 8.5f, FontStyle.Bold, Palette.Green);
            safety.Location = new Point(22, 154);
            detailCard.Controls.Add(safety);

            page.Resize += delegate
            {
                int width = Math.Max(650, page.ClientSize.Width - 14);
                summaryCard.Bounds = new Rectangle(0, 4, width, 204);
                indexRefreshButton.Location = new Point(width - 278, 92);
                openSource.Location = new Point(width - 146, 92);
                metricPanel.Bounds = new Rectangle(0, 224, width, 102);
                int gap = 12;
                int cardWidth = (width - gap * 3) / 4;
                for (int i = 0; i < 4; i++)
                {
                    Control[] found = metricPanel.Controls.Find("stat" + (10 + i).ToString(), false);
                    if (found.Length > 0) found[0].Bounds = new Rectangle(i * (cardWidth + gap), 0, cardWidth, 102);
                }
                detailCard.Bounds = new Rectangle(0, 342, width, 196);
            };
            return page;
        }

        private void AddDetailRow(Control parent, string title, out Label value, int top)
        {
            Label titleLabel = MakeLabel(title, 8.5f, FontStyle.Regular, Palette.Muted);
            titleLabel.Location = new Point(22, top);
            parent.Controls.Add(titleLabel);
            value = MakeLabel("—", 8.5f, FontStyle.Bold, Palette.Ink);
            value.AutoSize = false;
            value.TextAlign = ContentAlignment.MiddleRight;
            value.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            value.Bounds = new Rectangle(500, top - 4, 300, 28);
            parent.Controls.Add(value);
            Panel line = new Panel();
            line.BackColor = Palette.Line;
            line.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            line.Bounds = new Rectangle(22, top + 30, 780, 1);
            parent.Controls.Add(line);
        }

        private Panel BuildLogsPage()
        {
            Panel page = NewPagePanel();
            CardPanel toolbar = new CardPanel();
            toolbar.FillColor = Palette.White;
            toolbar.BorderColor = Palette.Line;
            toolbar.Radius = 14;
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 72;
            page.Controls.Add(toolbar);
            Label title = MakeLabel("运行日志", 13, FontStyle.Bold, Palette.Ink);
            title.Location = new Point(20, 24);
            toolbar.Controls.Add(title);

            copyLogButton = MakeButton("复制日志", Palette.BluePale, Color.FromArgb(220, 230, 255), Palette.Blue);
            copyLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            copyLogButton.Bounds = new Rectangle(610, 16, 96, 40);
            copyLogButton.Click += delegate { CopyLog(); };
            toolbar.Controls.Add(copyLogButton);
            ModernButton openLog = MakeButton("打开文件", Palette.White, Color.FromArgb(245, 247, 250), Palette.Ink);
            openLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openLog.BorderColor = Palette.Line;
            openLog.Bounds = new Rectangle(716, 16, 96, 40);
            openLog.Click += delegate { OpenLogFile(); };
            toolbar.Controls.Add(openLog);
            clearLogButton = MakeButton("清空日志", Palette.White, Color.FromArgb(254, 242, 242), Palette.Red);
            clearLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clearLogButton.BorderColor = Color.FromArgb(250, 205, 205);
            clearLogButton.Bounds = new Rectangle(822, 16, 96, 40);
            clearLogButton.Click += delegate { ClearLog(); };
            toolbar.Controls.Add(clearLogButton);

            CardPanel logFrame = new CardPanel();
            logFrame.Dock = DockStyle.Fill;
            logFrame.Padding = new Padding(18);
            logFrame.FillColor = Palette.White;
            logFrame.BorderColor = Palette.Line;
            logFrame.Radius = 14;
            logFrame.Margin = new Padding(0, 14, 0, 0);
            page.Controls.Add(logFrame);
            toolbar.BringToFront();
            fullLogBox = MakeLogBox();
            fullLogBox.Dock = DockStyle.Fill;
            fullLogBox.Font = new Font("Consolas", 18f, FontStyle.Regular, GraphicsUnit.Pixel);
            logFrame.Controls.Add(fullLogBox);
            return page;
        }

        private Panel BuildSettingsPage()
        {
            Panel page = NewPagePanel();
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(0, 650);

            CardPanel settingsCard = new CardPanel();
            settingsCard.FillColor = Palette.White;
            settingsCard.BorderColor = Palette.Line;
            settingsCard.Radius = 16;
            page.Controls.Add(settingsCard);

            Label serviceTitle = MakeLabel("服务设置", 13, FontStyle.Bold, Palette.Ink);
            serviceTitle.Location = new Point(26, 24);
            settingsCard.Controls.Add(serviceTitle);
            Label serviceHelp = MakeLabel("端口或目录请在服务停止时修改；其余设置保存后立即生效。", 8, FontStyle.Regular, Palette.Muted);
            serviceHelp.Location = new Point(27, 54);
            settingsCard.Controls.Add(serviceHelp);

            Label portLabel = MakeLabel("服务端口", 8.5f, FontStyle.Bold, Palette.Ink);
            portLabel.Location = new Point(28, 98);
            settingsCard.Controls.Add(portLabel);
            portInput = new NumericUpDown();
            portInput.Minimum = 1024;
            portInput.Maximum = 65535;
            portInput.Value = port;
            portInput.Font = UiFont(9, FontStyle.Regular);
            portInput.BorderStyle = BorderStyle.FixedSingle;
            portInput.Bounds = new Rectangle(28, 123, 180, 34);
            settingsCard.Controls.Add(portInput);
            Label portHelp = MakeLabel("仅绑定 127.0.0.1，不对局域网开放", 7.5f, FontStyle.Regular, Palette.Muted);
            portHelp.Location = new Point(225, 131);
            settingsCard.Controls.Add(portHelp);

            Label sourceLabel = MakeLabel("只读源目录", 8.5f, FontStyle.Bold, Palette.Ink);
            sourceLabel.Location = new Point(28, 186);
            settingsCard.Controls.Add(sourceLabel);
            sourceInput = new TextBox();
            sourceInput.Text = sourceRoot;
            sourceInput.Font = UiFont(9, FontStyle.Regular);
            sourceInput.BorderStyle = BorderStyle.FixedSingle;
            sourceInput.Bounds = new Rectangle(28, 212, 620, 33);
            settingsCard.Controls.Add(sourceInput);
            ModernButton browse = MakeButton("选择目录", Palette.White, Color.FromArgb(245, 247, 250), Palette.Ink);
            browse.BorderColor = Palette.Line;
            browse.Bounds = new Rectangle(660, 207, 104, 40);
            browse.Click += delegate { BrowseSource(); };
            settingsCard.Controls.Add(browse);
            Label sourceHelp = MakeLabel("无论选择哪个目录，管理器只会读取文件信息和预览内容。", 7.5f, FontStyle.Regular, Palette.Green);
            sourceHelp.Location = new Point(28, 254);
            settingsCard.Controls.Add(sourceHelp);

            autoOpenToggle = new ToggleOption();
            autoOpenToggle.Text = "服务就绪后自动打开门户";
            autoOpenToggle.Checked = autoOpen;
            autoOpenToggle.Font = UiFont(8.5f, FontStyle.Regular);
            autoOpenToggle.Bounds = new Rectangle(28, 296, 360, 34);
            settingsCard.Controls.Add(autoOpenToggle);

            autoStartToggle = new ToggleOption();
            autoStartToggle.Text = "打开管理器时自动启动门户";
            autoStartToggle.Checked = autoStart;
            autoStartToggle.Font = UiFont(8.5f, FontStyle.Regular);
            autoStartToggle.Bounds = new Rectangle(28, 338, 360, 34);
            settingsCard.Controls.Add(autoStartToggle);

            ToggleOption closeStops = new ToggleOption();
            closeStops.Text = "关闭管理器时停止门户（安全策略）";
            closeStops.Checked = true;
            closeStops.Enabled = false;
            closeStops.Font = UiFont(8.5f, FontStyle.Regular);
            closeStops.Bounds = new Rectangle(28, 380, 360, 34);
            settingsCard.Controls.Add(closeStops);

            ModernButton save = MakeButton("保存并应用", Palette.Blue, Palette.BlueHover, Palette.White);
            save.Bounds = new Rectangle(28, 435, 126, 43);
            save.Click += delegate { SaveSettingsFromUi(); };
            settingsCard.Controls.Add(save);

            CardPanel projectCard = new CardPanel();
            projectCard.FillColor = Palette.White;
            projectCard.BorderColor = Palette.Line;
            projectCard.Radius = 14;
            page.Controls.Add(projectCard);
            Label projectTitle = MakeLabel("项目信息", 11, FontStyle.Bold, Palette.Ink);
            projectTitle.Location = new Point(22, 19);
            projectCard.Controls.Add(projectTitle);
            Label rootTitle = MakeLabel("门户项目目录", 8, FontStyle.Regular, Palette.Muted);
            rootTitle.Location = new Point(22, 59);
            projectCard.Controls.Add(rootTitle);
            Label rootValue = MakeLabel(projectRoot, 8.5f, FontStyle.Bold, Palette.Ink);
            rootValue.AutoSize = false;
            rootValue.AutoEllipsis = true;
            rootValue.Bounds = new Rectangle(22, 82, 620, 24);
            projectCard.Controls.Add(rootValue);
            settingsNodeLabel = MakeLabel("Node.js：检测中…", 8, FontStyle.Regular, Palette.Muted);
            settingsNodeLabel.Location = new Point(22, 122);
            projectCard.Controls.Add(settingsNodeLabel);
            ModernButton openProject = MakeButton("打开项目目录", Palette.White, Color.FromArgb(245, 247, 250), Palette.Ink);
            openProject.BorderColor = Palette.Line;
            openProject.Bounds = new Rectangle(660, 72, 128, 40);
            openProject.Click += delegate { OpenFolder(projectRoot); };
            projectCard.Controls.Add(openProject);

            page.Resize += delegate
            {
                int width = Math.Max(650, page.ClientSize.Width - 14);
                settingsCard.Bounds = new Rectangle(0, 4, width, 505);
                sourceInput.Width = Math.Max(310, width - 198);
                browse.Left = width - 130;
                projectCard.Bounds = new Rectangle(0, 525, width, 166);
                rootValue.Width = Math.Max(300, width - 250);
                openProject.Left = width - 154;
            };
            return page;
        }

        private Panel NewPagePanel()
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Palette.Page;
            page.Visible = false;
            return page;
        }

        private TextBox MakeLogBox()
        {
            TextBox box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Color.White;
            box.ForeColor = Color.FromArgb(70, 82, 103);
            box.Font = new Font("Consolas", 17f, FontStyle.Regular, GraphicsUnit.Pixel);
            box.WordWrap = false;
            box.TabStop = false;
            return box;
        }

        private void BuildTrayIcon()
        {
            trayIcon = new NotifyIcon();
            trayIcon.Text = "FILE 门户管理器";
            trayIcon.Visible = true;
            trayIcon.Icon = Icon;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = UiFont(8.5f, FontStyle.Regular);
            menu.Items.Add("显示管理器", null, delegate { RestoreFromTray(); });
            menu.Items.Add("打开门户", null, delegate { OpenPortal(); });
            menu.Items.Add("启动服务", null, delegate { StartPortal(); });
            menu.Items.Add("停止服务", null, delegate { StopPortal(false); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { closing = true; Close(); });
            trayIcon.ContextMenuStrip = menu;
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void OnWindowResize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                trayIcon.ShowBalloonTip(1200, "FILE 门户管理器", "管理器已最小化到系统托盘。", ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1, 0x2, 0);
            }
        }

        private void ShowPage(string key)
        {
            dashboardPage.Visible = key == "dashboard";
            indexPage.Visible = key == "index";
            logsPage.Visible = key == "logs";
            settingsPage.Visible = key == "settings";
            if (dashboardPage.Visible) dashboardPage.BringToFront();
            if (indexPage.Visible) indexPage.BringToFront();
            if (logsPage.Visible) logsPage.BringToFront();
            if (settingsPage.Visible) settingsPage.BringToFront();

            string title = "控制台";
            if (key == "index") title = "文件索引";
            if (key == "logs") title = "运行日志";
            if (key == "settings") title = "设置";
            pageTitle.Text = title;

            foreach (KeyValuePair<string, ModernButton> pair in navButtons)
            {
                bool active = pair.Key == key;
                pair.Value.NormalColor = active ? Color.FromArgb(37, 51, 78) : Palette.Navy;
                pair.Value.HoverColor = active ? Color.FromArgb(37, 51, 78) : Palette.NavySoft;
                pair.Value.TextColor = active ? Palette.White : Color.FromArgb(190, 201, 217);
                pair.Value.Invalidate();
            }
            if (key == "logs") RefreshLogViews();
        }

        private void OnManagerKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.O)
            {
                e.SuppressKeyPress = true;
                OpenPortal();
            }
            else if (e.Control && e.KeyCode == Keys.R)
            {
                e.SuppressKeyPress = true;
                RefreshIndex(false);
            }
            else if (e.Control && e.KeyCode == Keys.Oemcomma)
            {
                e.SuppressKeyPress = true;
                ShowPage("settings");
            }
        }

        private string GetPortalUrl()
        {
            int displayPort = (ownedPortal || startupPending || stopping) ? activePort : port;
            return "http://127.0.0.1:" + displayPort.ToString();
        }

        private int GetHealthPort()
        {
            return (ownedPortal || startupPending || stopping) ? activePort : port;
        }

        private void StartPortal()
        {
            if (operationBusy || indexBusy) return;
            if (currentState == PortalState.Running || currentState == PortalState.External)
            {
                OpenPortal();
                return;
            }
            string validationError = ValidateProject();
            if (validationError.Length > 0)
            {
                ApplyPortalState(PortalState.Error, validationError);
                AppendLog(validationError, "错误");
                MessageBox.Show(this, validationError, "无法启动门户", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            operationBusy = true;
            openAfterStart = autoOpen;
            ApplyPortalState(PortalState.Starting, "正在刷新只读索引…");
            RefreshIndex(true);
        }

        private void StartServerAfterIndex()
        {
            string node = ResolveNodeExecutable();
            if (node.Length == 0)
            {
                operationBusy = false;
                ApplyPortalState(PortalState.Error, "未找到兼容的 Node.js 22.13 或更高版本");
                AppendLog("未找到兼容的 Node.js。", "错误");
                return;
            }
            if (IsPortalHealthy(port))
            {
                operationBusy = false;
                startupPending = false;
                ownedPortal = false;
                ApplyPortalState(PortalState.External, "检测到管理器之外已运行的 FILE 门户");
                AppendLog("当前端口已有 FILE 门户运行，未重复启动。", "警告");
                return;
            }
            if (IsPortOpen(port))
            {
                operationBusy = false;
                startupPending = false;
                ownedPortal = false;
                ApplyPortalState(PortalState.Occupied, "端口 " + port.ToString() + " 被其他程序占用，请在设置中更换端口");
                AppendLog("端口 " + port.ToString() + " 被其他程序占用，已取消启动。", "错误");
                return;
            }
            try
            {
                activePort = port;
                activeSourceRoot = sourceRoot;
                CreatePortalJob();
                if (portalJob == IntPtr.Zero) throw new InvalidOperationException("无法创建安全的门户进程容器，已取消启动。");
                string nextCli = Path.Combine(projectRoot, "node_modules", "next", "dist", "bin", "next");
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = node;
                info.Arguments = Quote(nextCli) + " dev -H 127.0.0.1 -p " + activePort.ToString();
                info.WorkingDirectory = projectRoot;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.EnvironmentVariables["FILE_PORTAL_ROOT"] = activeSourceRoot;
                info.EnvironmentVariables["NEXT_TELEMETRY_DISABLED"] = "1";

                portalProcess = new Process();
                portalProcess.StartInfo = info;
                portalProcess.EnableRaisingEvents = true;
                portalProcess.OutputDataReceived += OnPortalOutput;
                portalProcess.ErrorDataReceived += OnPortalOutput;
                portalProcess.Exited += OnPortalExited;
                if (!portalProcess.Start()) throw new InvalidOperationException("门户进程未能启动。");
                ownedPortal = true;
                portalStartedAt = DateTime.Now;
                startupDeadline = DateTime.Now.AddSeconds(90);
                startupPending = true;
                stopping = false;
                if (!AssignProcessToJobObject(portalJob, portalProcess.Handle))
                {
                    throw new InvalidOperationException("无法启用门户进程树保护，已取消启动。");
                }
                portalProcess.BeginOutputReadLine();
                portalProcess.BeginErrorReadLine();
                AppendLog("门户服务进程已启动，等待健康检查：" + GetPortalUrl(), "信息");
                ApplyPortalState(PortalState.Starting, "正在启动门户服务…");
                BeginHealthCheck();
            }
            catch (Exception ex)
            {
                Process started;
                lock (processLock) started = portalProcess;
                if (started != null && !HasProcessExited(started))
                {
                    try
                    {
                        if (portalJob != IntPtr.Zero) TerminateJobObject(portalJob, 1);
                        if (!WaitForProcessExit(started, 3000))
                        {
                            SafeTaskKill(started.Id);
                            if (!WaitForProcessExit(started, 2500)) started.Kill();
                        }
                    }
                    catch { }
                }
                operationBusy = false;
                startupPending = false;
                ownedPortal = false;
                CleanupPortalJob();
                lock (processLock) portalProcess = null;
                if (started != null) try { started.Dispose(); } catch { }
                ApplyPortalState(PortalState.Error, "启动失败：" + ex.Message);
                AppendLog("启动失败：" + ex.Message, "错误");
            }
        }

        private void OnPortalOutput(object sender, DataReceivedEventArgs e)
        {
            if (String.IsNullOrWhiteSpace(e.Data)) return;
            string clean = Regex.Replace(e.Data, "\\x1B\\[[0-?]*[ -/]*[@-~]", "");
            AppendLog(clean, "服务");
        }

        private void OnPortalExited(object sender, EventArgs e)
        {
            if (closing) return;
            Process exitedProcess = sender as Process;
            if (exitedProcess == null) return;
            try
            {
                SafeBeginInvoke(delegate
                {
                    lock (processLock)
                    {
                        if (!Object.ReferenceEquals(portalProcess, exitedProcess)) return;
                    }
                    if (!stopping)
                    {
                        int code = 0;
                        try { code = exitedProcess.ExitCode; } catch { }
                        AppendLog("门户服务进程已退出，代码 " + code.ToString(), code == 0 ? "信息" : "错误");
                        operationBusy = false;
                        startupPending = false;
                        ownedPortal = false;
                        CleanupPortalJob();
                        lock (processLock) portalProcess = null;
                        try { exitedProcess.Dispose(); } catch { }
                        ApplyPortalState(code == 0 ? PortalState.Stopped : PortalState.Error, code == 0 ? "门户服务已停止" : "门户进程意外退出");
                    }
                });
            }
            catch { }
        }

        private void StopPortal(bool forRestart)
        {
            if (operationBusy && !startupPending) return;
            if (!ownedPortal)
            {
                if (currentState == PortalState.External || currentState == PortalState.Occupied)
                {
                    MessageBox.Show(this, "当前端口由管理器之外的进程占用。为避免误杀其他程序，管理器不会停止它。", "外部进程", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }
            restartAfterStop = forRestart;
            operationBusy = true;
            stopping = true;
            startupPending = false;
            ApplyPortalState(PortalState.Stopping, forRestart ? "正在重新启动…" : "正在停止门户服务…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                Process tracked;
                lock (processLock) tracked = portalProcess;
                int stoppingPort = activePort;
                bool exited = tracked == null || HasProcessExited(tracked);
                try
                {
                    if (!exited && portalJob != IntPtr.Zero)
                    {
                        TerminateJobObject(portalJob, 0);
                        exited = WaitForProcessExit(tracked, 8000);
                    }
                    if (!exited && tracked != null)
                    {
                        int pid = tracked.Id;
                        SafeTaskKill(pid);
                        exited = WaitForProcessExit(tracked, 6000);
                    }
                    if (!exited && tracked != null)
                    {
                        try { tracked.Kill(); } catch { }
                        exited = WaitForProcessExit(tracked, 3000);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("停止服务时发生错误：" + ex.Message, "警告");
                }
                bool portReleased = WaitForPortClosed(stoppingPort, 5000);
                SafeBeginInvoke(delegate
                {
                    ownedPortal = !exited;
                    operationBusy = false;
                    stopping = false;
                    if (exited)
                    {
                        lock (processLock) portalProcess = null;
                        if (tracked != null) try { tracked.Dispose(); } catch { }
                    }
                    CleanupPortalJob();
                    if (!exited || !portReleased)
                    {
                        restartAfterStop = false;
                        AppendLog("门户进程或端口未能完全释放；已取消后续启动。", "错误");
                        ApplyPortalState(PortalState.Error, "服务未能完全停止，请查看运行日志");
                        return;
                    }
                    AppendLog(forRestart ? "门户服务已停止，准备重新启动。" : "门户服务已停止。", "信息");
                    ApplyPortalState(PortalState.Stopped, "门户服务已停止");
                    if (restartAfterStop)
                    {
                        restartAfterStop = false;
                        StartPortal();
                    }
                });
            });
        }

        private bool SafeBeginInvoke(MethodInvoker action)
        {
            if (closing || IsDisposed || !IsHandleCreated) return false;
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (!closing && !IsDisposed) action();
                }));
                return true;
            }
            catch (ObjectDisposedException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private bool HasProcessExited(Process process)
        {
            if (process == null) return true;
            try { return process.HasExited; }
            catch { return true; }
        }

        private bool WaitForProcessExit(Process process, int timeoutMilliseconds)
        {
            if (process == null) return true;
            try { return process.HasExited || process.WaitForExit(timeoutMilliseconds); }
            catch { return true; }
        }

        private bool WaitForPortClosed(int checkPort, int timeoutMilliseconds)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsPortOpen(checkPort)) return true;
                Thread.Sleep(120);
            }
            return !IsPortOpen(checkPort);
        }

        private void RestartPortal()
        {
            if (!ownedPortal || operationBusy) return;
            StopPortal(true);
        }

        private void OpenPortal()
        {
            if (currentState != PortalState.Running && currentState != PortalState.External) return;
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(GetPortalUrl());
                info.UseShellExecute = true;
                Process.Start(info);
                AppendLog("已在默认浏览器中打开门户。", "信息");
            }
            catch (Exception ex)
            {
                AppendLog("无法打开浏览器：" + ex.Message, "错误");
            }
        }

        private void RefreshIndex(bool startAfter)
        {
            if (indexBusy) return;
            string node = ResolveNodeExecutable();
            if (node.Length == 0)
            {
                indexStateLabel.Text = "未找到兼容的 Node.js";
                indexStateLabel.ForeColor = Palette.Red;
                if (startAfter) operationBusy = false;
                return;
            }
            if (!Directory.Exists(sourceRoot))
            {
                if (startAfter) operationBusy = false;
                MessageBox.Show(this, "找不到只读源目录：" + sourceRoot, "目录不可用", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            indexBusy = true;
            SetIndexBusy(true, "正在扫描（只读）…");
            AppendLog("开始只读刷新文件索引：" + sourceRoot, "信息");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string output;
                int exitCode = RunIndexProcess(node, out output);
                SafeBeginInvoke(delegate
                {
                    indexBusy = false;
                    SetIndexBusy(false, exitCode == 0 ? "索引刷新完成" : "索引刷新失败");
                    if (exitCode == 0)
                    {
                        AppendLog("文件索引刷新完成。", "信息");
                        LoadIndexSummary();
                        if (startAfter) StartServerAfterIndex();
                    }
                    else
                    {
                        AppendLog("索引刷新失败：" + output, "错误");
                        if (startAfter)
                        {
                            operationBusy = false;
                            ApplyPortalState(PortalState.Error, "索引刷新失败，请查看日志");
                        }
                    }
                });
            });
        }

        private int RunIndexProcess(string node, out string output)
        {
            StringBuilder builder = new StringBuilder();
            Process process = new Process();
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = node;
            info.Arguments = Quote(Path.Combine(projectRoot, "scripts", "generate-file-index.mjs"));
            info.WorkingDirectory = projectRoot;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.EnvironmentVariables["FILE_PORTAL_ROOT"] = sourceRoot;
            process.StartInfo = info;
            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) lock (builder) builder.AppendLine(e.Data); };
            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) lock (builder) builder.AppendLine(e.Data); };
            try
            {
                process.Start();
                lock (processLock)
                {
                    if (closing)
                    {
                        try { process.Kill(); } catch { }
                        output = "管理器正在关闭，索引操作已取消。";
                        return -1;
                    }
                    indexProcess = process;
                }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(600000))
                {
                    try { process.Kill(); } catch { }
                    output = "索引操作超时。";
                    return -1;
                }
                process.WaitForExit();
                output = builder.ToString().Trim();
                return process.ExitCode;
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return -1;
            }
            finally
            {
                lock (processLock)
                {
                    if (Object.ReferenceEquals(indexProcess, process)) indexProcess = null;
                }
                process.Dispose();
            }
        }

        private void SetIndexBusy(bool busy, string message)
        {
            indexProgress.Visible = busy;
            indexStateLabel.Text = message;
            indexStateLabel.ForeColor = busy ? Palette.Blue : (message.IndexOf("失败", StringComparison.Ordinal) >= 0 ? Palette.Red : Palette.Green);
            indexRefreshButton.Enabled = !busy;
            dashboardRefreshButton.Enabled = !busy;
            dashboardIndexStatus.Text = message;
        }

        private void BeginHealthCheck()
        {
            if (Interlocked.Exchange(ref healthCheckActive, 1) != 0) return;
            int checkPort = GetHealthPort();
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool portalHealthy = IsPortalHealthy(checkPort);
                bool portOpen = portalHealthy || IsPortOpen(checkPort);
                bool scheduled = SafeBeginInvoke(delegate
                {
                    Interlocked.Exchange(ref healthCheckActive, 0);
                    if (checkPort != GetHealthPort()) return;
                    ApplyHealthResult(portalHealthy, portOpen);
                });
                if (!scheduled)
                {
                    Interlocked.Exchange(ref healthCheckActive, 0);
                }
            });
        }

        private bool IsPortalHealthy(int checkPort)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + checkPort.ToString() + "/api/health");
                request.Method = "GET";
                request.Timeout = 850;
                request.ReadWriteTimeout = 850;
                request.Proxy = null;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    return (int)response.StatusCode >= 200 && (int)response.StatusCode < 400 && body.IndexOf("file-portal", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        private bool IsPortOpen(int checkPort)
        {
            TcpClient client = new TcpClient();
            try
            {
                IAsyncResult result = client.BeginConnect(IPAddress.Loopback, checkPort, null, null);
                using (WaitHandle waitHandle = result.AsyncWaitHandle)
                {
                    bool success = waitHandle.WaitOne(300);
                    if (!success) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch { return false; }
            finally { client.Close(); }
        }

        private void ApplyHealthResult(bool portalHealthy, bool portOpen)
        {
            if (operationBusy && indexBusy) return;
            if (portalHealthy)
            {
                if (startupPending)
                {
                    startupPending = false;
                    operationBusy = false;
                    AppendLog("门户服务已就绪：" + GetPortalUrl(), "信息");
                    ApplyPortalState(PortalState.Running, "门户服务运行中");
                    if (openAfterStart)
                    {
                        openAfterStart = false;
                        OpenPortal();
                    }
                }
                else
                {
                    ApplyPortalState(ownedPortal ? PortalState.Running : PortalState.External, ownedPortal ? "门户服务运行中" : "检测到外部运行的门户");
                }
                return;
            }

            if (startupPending)
            {
                if (DateTime.Now > startupDeadline)
                {
                    startupPending = false;
                    operationBusy = false;
                    ApplyPortalState(PortalState.Error, "启动超时，请查看运行日志");
                    AppendLog("门户健康检查超时。", "错误");
                }
                else
                {
                    ApplyPortalState(PortalState.Starting, "正在启动门户服务…");
                }
                return;
            }
            if (stopping) return;
            if (portOpen && !ownedPortal)
            {
                ApplyPortalState(PortalState.Occupied, "端口 " + port.ToString() + " 被其他程序占用，请在设置中更换端口");
                return;
            }
            if (!ownedPortal)
            {
                ApplyPortalState(PortalState.Stopped, "门户服务已停止");
            }
        }

        private void ApplyPortalState(PortalState state, string description)
        {
            currentState = state;
            Color color = Palette.Gray;
            string shortText = "已停止";
            string title = "门户服务已停止";
            string detail = "启动服务后即可在浏览器中查看文件门户";

            if (state == PortalState.Starting)
            {
                color = Palette.Blue;
                shortText = "启动中";
                title = "门户服务正在启动";
                detail = description;
            }
            else if (state == PortalState.Running)
            {
                color = Palette.Green;
                shortText = "运行中";
                title = "门户服务运行中";
                detail = "本地只读门户已就绪，可安全打开浏览";
            }
            else if (state == PortalState.Stopping)
            {
                color = Palette.Amber;
                shortText = "停止中";
                title = "门户服务正在停止";
                detail = description;
            }
            else if (state == PortalState.External)
            {
                color = Palette.Amber;
                shortText = "外部门户";
                title = "检测到已运行的门户";
                detail = description;
            }
            else if (state == PortalState.Occupied)
            {
                color = Palette.Red;
                shortText = "端口占用";
                title = "启动端口不可用";
                detail = description;
            }
            else if (state == PortalState.Error)
            {
                color = Palette.Red;
                shortText = "发生错误";
                title = "门户服务需要处理";
                detail = description;
            }

            topStatusDot.DotColor = color;
            topStatusDot.Invalidate();
            topStateLabel.Text = shortText;
            topStateLabel.ForeColor = color;
            heroStatusDot.DotColor = color;
            heroStatusDot.Invalidate();
            heroStateLabel.Text = title;
            heroDescriptionLabel.Text = detail;
            heroAddressLabel.Text = GetPortalUrl();

            bool idle = !operationBusy && !indexBusy;
            startButton.Enabled = state == PortalState.Stopped && idle;
            openButton.Enabled = (state == PortalState.Running || state == PortalState.External) && idle;
            restartButton.Enabled = state == PortalState.Running && ownedPortal && idle;
            stopButton.Enabled = ownedPortal && state != PortalState.Stopping && !stopping;
            startButton.Text = state == PortalState.Starting ? "启动中" : "启动";
            trayIcon.Text = "FILE 门户管理器 · " + shortText;
        }

        private void UpdateUptime()
        {
            if (ownedPortal && (currentState == PortalState.Running || currentState == PortalState.Starting))
            {
                TimeSpan elapsed = DateTime.Now - portalStartedAt;
                heroUptimeLabel.Text = "已运行 " + String.Format("{0:00}:{1:00}:{2:00}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
            }
            else
            {
                heroUptimeLabel.Text = currentState == PortalState.External ? "外部运行" : "未运行";
            }
        }

        private void LoadIndexSummary()
        {
            string indexPath = Path.Combine(projectRoot, "public", "file-index.json");
            IndexSummary summary = new IndexSummary();
            try
            {
                using (FileStream stream = new FileStream(indexPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int length = (int)Math.Min(131072, stream.Length);
                    byte[] buffer = new byte[length];
                    int read = stream.Read(buffer, 0, length);
                    string text = Encoding.UTF8.GetString(buffer, 0, read);
                    summary.Files = MatchLong(text, "\\\"files\\\":(\\d+)");
                    summary.Folders = MatchLong(text, "\\\"folders\\\":(\\d+)");
                    summary.Bytes = MatchLong(text, "\\\"bytes\\\":([0-9.]+)");
                    summary.CoreFiles = MatchLong(text, "\\\"coreFiles\\\":(\\d+)");
                    summary.Errors = MatchLong(text, "\\\"errors\\\":(\\d+)");
                    Match dateMatch = Regex.Match(text, "\\\"generatedAt\\\":\\\"([^\\\"]+)\\\"");
                    DateTime generated;
                    if (dateMatch.Success && DateTime.TryParse(dateMatch.Groups[1].Value, out generated)) summary.GeneratedAt = generated.ToLocalTime();
                }
                currentSummary = summary;
                statFilesValue.Text = FormatNumber(summary.Files);
                statFoldersValue.Text = FormatNumber(summary.Folders);
                statSizeValue.Text = FormatBytes(summary.Bytes);
                statIndexValue.Text = summary.GeneratedAt == DateTime.MinValue ? "—" : summary.GeneratedAt.ToString("MM-dd HH:mm");
                dashboardIndexStatus.Text = "索引已就绪：" + FormatNumber(summary.CoreFiles) + " 项作品内容，技术文件默认折叠。";
                dashboardSourcePath.Text = sourceRoot;
                indexSourceLabel.Text = sourceRoot;
                indexFilesValue.Text = FormatNumber(summary.Files);
                indexCoreValue.Text = FormatNumber(summary.CoreFiles);
                indexFoldersValue.Text = FormatNumber(summary.Folders);
                indexTechnicalValue.Text = FormatNumber(Math.Max(0, summary.Files - summary.CoreFiles));
                indexErrorsValue.Text = FormatNumber(summary.Errors);
                indexErrorsValue.ForeColor = summary.Errors == 0 ? Palette.Green : Palette.Red;
                indexGeneratedValue.Text = summary.GeneratedAt == DateTime.MinValue ? "—" : summary.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss");
                indexStateLabel.Text = "索引已就绪";
                indexStateLabel.ForeColor = Palette.Green;
            }
            catch (Exception ex)
            {
                dashboardIndexStatus.Text = "索引暂不可用，可点击“刷新索引”。";
                indexStateLabel.Text = "索引暂不可用";
                indexStateLabel.ForeColor = Palette.Amber;
                AppendLog("读取索引摘要失败：" + ex.Message, "警告");
            }
        }

        private long MatchLong(string text, string pattern)
        {
            Match match = Regex.Match(text, pattern);
            double value;
            if (match.Success && Double.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out value)) return (long)value;
            return 0;
        }

        private string ResolveNodeExecutable()
        {
            List<string> candidates = new List<string>();
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(profile, ".cache", "codex-runtimes", "codex-primary-runtime", "dependencies", "node", "bin", "node.exe"));
            candidates.Add(Path.Combine(projectRoot, "runtime", "node.exe"));
            candidates.Add(@"E:\PATH\nodejs\node.exe");
            string pathValue = Environment.GetEnvironmentVariable("PATH") ?? "";
            string[] paths = pathValue.Split(Path.PathSeparator);
            foreach (string folder in paths)
            {
                if (!String.IsNullOrWhiteSpace(folder)) candidates.Add(Path.Combine(folder.Trim(), "node.exe"));
            }
            foreach (string candidate in candidates)
            {
                try
                {
                    if (File.Exists(candidate) && IsNodeVersionCompatible(candidate)) return Path.GetFullPath(candidate);
                }
                catch { }
            }
            return "";
        }

        private bool IsNodeVersionCompatible(string node)
        {
            try
            {
                string version = ReadNodeVersion(node).Trim().TrimStart('v');
                if (version.Length == 0) return false;
                string[] parts = version.Split('.');
                int major = 0;
                int minor = 0;
                if (parts.Length == 0 || !Int32.TryParse(parts[0], out major)) return false;
                if (parts.Length > 1) Int32.TryParse(parts[1], out minor);
                return major > 22 || (major == 22 && minor >= 13);
            }
            catch { return false; }
        }

        private string GetNodeVersion(string node)
        {
            if (node.Length == 0) return "未找到兼容版本";
            try
            {
                string version = ReadNodeVersion(node);
                if (version.Length == 0) return "版本读取超时";
                return version + " · " + ShortenPath(node, 46);
            }
            catch { return "版本读取失败"; }
        }

        private string ReadNodeVersion(string node)
        {
            ProcessStartInfo info = new ProcessStartInfo(node, "--version");
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            using (Process process = new Process())
            {
                process.StartInfo = info;
                if (!process.Start()) return "";
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    process.WaitForExit(1000);
                    return "";
                }
                return process.StandardOutput.ReadToEnd().Trim();
            }
        }

        private void RefreshNodeLabel()
        {
            string node = ResolveNodeExecutable();
            settingsNodeLabel.Text = "Node.js：" + GetNodeVersion(node);
            settingsNodeLabel.ForeColor = node.Length > 0 ? Palette.Green : Palette.Red;
        }

        private string ValidateProject()
        {
            if (!Directory.Exists(sourceRoot)) return "找不到只读源目录：" + sourceRoot;
            if (!IsSourcePathSafe(sourceRoot)) return "只读源目录不能与门户项目目录重叠。";
            if (!File.Exists(Path.Combine(projectRoot, "package.json"))) return "管理器必须与门户项目放在同一目录。";
            if (!File.Exists(Path.Combine(projectRoot, "scripts", "generate-file-index.mjs"))) return "缺少索引生成脚本。";
            if (!File.Exists(Path.Combine(projectRoot, "node_modules", "next", "dist", "bin", "next"))) return "缺少门户依赖，请先安装项目依赖。";
            if (ResolveNodeExecutable().Length == 0) return "未找到兼容的 Node.js 22.13 或更高版本。";
            return "";
        }

        private void CreatePortalJob()
        {
            CleanupPortalJob();
            portalJob = CreateJobObject(IntPtr.Zero, null);
            if (portalJob == IntPtr.Zero) return;
            JobExtendedLimitInformation info = new JobExtendedLimitInformation();
            info.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
            int length = Marshal.SizeOf(typeof(JobExtendedLimitInformation));
            IntPtr pointer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, pointer, false);
                if (!SetInformationJobObject(portalJob, JobObjectExtendedLimitInformation, pointer, (uint)length))
                {
                    CloseHandle(portalJob);
                    portalJob = IntPtr.Zero;
                }
            }
            finally { Marshal.FreeHGlobal(pointer); }
        }

        private void CleanupPortalJob()
        {
            if (portalJob != IntPtr.Zero)
            {
                CloseHandle(portalJob);
                portalJob = IntPtr.Zero;
            }
        }

        private bool SafeTaskKill(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("taskkill.exe", "/PID " + pid.ToString() + " /T /F");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                using (Process process = Process.Start(info))
                {
                    if (process == null) return false;
                    if (!process.WaitForExit(6000))
                    {
                        try { process.Kill(); } catch { }
                        return false;
                    }
                    return process.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        private void AppendLog(string message, string level)
        {
            if (String.IsNullOrWhiteSpace(message)) return;
            string clean = message.Replace("\r", " ").Trim();
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + level.PadRight(4) + "  " + clean;
            lock (logLock)
            {
                try
                {
                    Directory.CreateDirectory(dataDirectory);
                    RotateLogIfNeeded();
                    File.AppendAllText(logPath, line + Environment.NewLine, new UTF8Encoding(true));
                }
                catch { }
            }
        }

        private void RotateLogIfNeeded()
        {
            if (!File.Exists(logPath)) return;
            FileInfo info = new FileInfo(logPath);
            if (info.Length < 3 * 1024 * 1024) return;
            string backup = logPath + ".1";
            try
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(logPath, backup);
            }
            catch { }
        }

        private string ReadLogTail(int maxBytes)
        {
            lock (logLock)
            {
                try
                {
                    if (!File.Exists(logPath)) return "暂无日志。";
                    using (FileStream stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        long start = Math.Max(0, stream.Length - maxBytes);
                        stream.Seek(start, SeekOrigin.Begin);
                        int length = (int)Math.Min(maxBytes, stream.Length - start);
                        byte[] buffer = new byte[length];
                        int read = stream.Read(buffer, 0, buffer.Length);
                        string text = Encoding.UTF8.GetString(buffer, 0, read);
                        int firstNewLine = start > 0 ? text.IndexOf('\n') : -1;
                        return firstNewLine >= 0 ? text.Substring(firstNewLine + 1) : text;
                    }
                }
                catch { return "日志暂不可读。"; }
            }
        }

        private void RefreshLogViews()
        {
            string tail = ReadLogTail(96000);
            if (dashboardLogBox != null)
            {
                string[] lines = tail.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                int start = Math.Max(0, lines.Length - 7);
                dashboardLogBox.Text = String.Join(Environment.NewLine, lines, start, lines.Length - start);
                dashboardLogBox.SelectionStart = dashboardLogBox.TextLength;
                dashboardLogBox.ScrollToCaret();
            }
            if (fullLogBox != null && logsPage.Visible)
            {
                fullLogBox.Text = tail;
                fullLogBox.SelectionStart = fullLogBox.TextLength;
                fullLogBox.ScrollToCaret();
            }
        }

        private void CopyLog()
        {
            try
            {
                Clipboard.SetText(fullLogBox.Text.Length > 0 ? fullLogBox.Text : "暂无日志。");
                AppendLog("日志内容已复制到剪贴板。", "信息");
            }
            catch { }
        }

        private void OpenLogFile()
        {
            try
            {
                if (!File.Exists(logPath)) File.WriteAllText(logPath, "", new UTF8Encoding(true));
                Process.Start("notepad.exe", Quote(logPath));
            }
            catch { }
        }

        private void ClearLog()
        {
            DialogResult result = MessageBox.Show(this, "仅清空管理器日志文件，不会影响门户或源目录。是否继续？", "清空日志", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes) return;
            lock (logLock)
            {
                try { File.WriteAllText(logPath, "", new UTF8Encoding(true)); } catch { }
            }
            RefreshLogViews();
            AppendLog("管理器日志已清空。", "信息");
        }

        private void BrowseSource()
        {
            FolderBrowserDialog dialog = new FolderBrowserDialog();
            dialog.Description = "选择要以只读方式展示的文件夹";
            dialog.SelectedPath = Directory.Exists(sourceInput.Text) ? sourceInput.Text : sourceRoot;
            dialog.ShowNewFolderButton = false;
            if (dialog.ShowDialog(this) == DialogResult.OK) sourceInput.Text = dialog.SelectedPath;
            dialog.Dispose();
        }

        private void SaveSettingsFromUi()
        {
            string proposedSource = sourceInput.Text.Trim();
            int proposedPort = (int)portInput.Value;
            if (!Directory.Exists(proposedSource))
            {
                MessageBox.Show(this, "所选源目录不存在或当前不可访问。", "设置未保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try { proposedSource = Path.GetFullPath(proposedSource); }
            catch
            {
                MessageBox.Show(this, "源目录路径无效。", "设置未保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!IsSourcePathSafe(proposedSource))
            {
                MessageBox.Show(this, "源目录不能与门户项目目录重叠，否则项目生成的索引、日志或缓存可能落入只读源范围。", "设置未保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool requiresRestart = proposedPort != port || !String.Equals(proposedSource, sourceRoot, StringComparison.OrdinalIgnoreCase);
            if (requiresRestart && (ownedPortal || startupPending || operationBusy || indexBusy))
            {
                MessageBox.Show(this, "为避免运行中的索引、预览与新设置错位，请先停止门户并等待索引完成，再修改端口或源目录。", "请先停止服务", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            sourceRoot = proposedSource;
            port = proposedPort;
            autoOpen = autoOpenToggle.Checked;
            autoStart = autoStartToggle.Checked;
            SaveSettings();
            topSourceLabel.Text = ShortenPath(sourceRoot, 26);
            dashboardSourcePath.Text = sourceRoot;
            indexSourceLabel.Text = sourceRoot;
            heroAddressLabel.Text = GetPortalUrl();
            AppendLog("设置已保存。只读源目录：" + sourceRoot + "；端口：" + port.ToString(), "信息");
            MessageBox.Show(this, "设置已保存。", "FILE 门户管理器", MessageBoxButtons.OK, MessageBoxIcon.Information);
            BeginHealthCheck();
        }

        private bool IsPathInsideOrSame(string candidate, string container)
        {
            string candidateFull = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string containerFull = Path.GetFullPath(container).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (String.Equals(candidateFull, containerFull, StringComparison.OrdinalIgnoreCase)) return true;
            return candidateFull.StartsWith(containerFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsSourcePathSafe(string path)
        {
            try
            {
                if (!Directory.Exists(path)) return false;
                string fullPath = Path.GetFullPath(path);
                return !IsPathInsideOrSame(projectRoot, fullPath) && !IsPathInsideOrSame(fullPath, projectRoot);
            }
            catch { return false; }
        }

        private void LoadSettings()
        {
            if (!File.Exists(settingsPath)) return;
            try
            {
                string[] lines = File.ReadAllLines(settingsPath, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    int separator = raw.IndexOf('=');
                    if (separator <= 0) continue;
                    string key = raw.Substring(0, separator).Trim();
                    string value = raw.Substring(separator + 1).Trim();
                    if (key == "Source" && value.Length > 0) sourceRoot = value;
                    if (key == "Port")
                    {
                        int parsed;
                        if (Int32.TryParse(value, out parsed) && parsed >= 1024 && parsed <= 65535) port = parsed;
                    }
                    if (key == "AutoOpen") autoOpen = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (key == "AutoStart") autoStart = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            Directory.CreateDirectory(dataDirectory);
            string content = "Source=" + sourceRoot + Environment.NewLine +
                             "Port=" + port.ToString() + Environment.NewLine +
                             "AutoOpen=" + autoOpen.ToString().ToLowerInvariant() + Environment.NewLine +
                             "AutoStart=" + autoStart.ToString().ToLowerInvariant() + Environment.NewLine;
            File.WriteAllText(settingsPath, content, new UTF8Encoding(true));
        }

        private void OpenFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path)) return;
                ProcessStartInfo info = new ProcessStartInfo("explorer.exe", Quote(path));
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch { }
        }

        private string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private string ShortenPath(string path, int max)
        {
            if (String.IsNullOrEmpty(path) || path.Length <= max) return path;
            int left = Math.Max(4, (max - 3) / 2);
            int right = Math.Max(4, max - 3 - left);
            return path.Substring(0, left) + "…" + path.Substring(path.Length - right);
        }

        private string FormatNumber(long value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
        }

        private string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int index = 0;
            while (size >= 1024 && index < units.Length - 1)
            {
                size /= 1024;
                index++;
            }
            return size.ToString(index >= 2 ? "0.0" : "0") + " " + units[index];
        }

        private void OnManagerClosing(object sender, FormClosingEventArgs e)
        {
            closing = true;
            statusTimer.Stop();
            logTimer.Stop();
            Process trackedPortal;
            Process trackedIndex;
            lock (processLock)
            {
                trackedPortal = portalProcess;
                trackedIndex = indexProcess;
            }
            if (trackedIndex != null && !HasProcessExited(trackedIndex))
            {
                AppendLog("管理器正在关闭，停止未完成的索引进程。", "信息");
                try
                {
                    SafeTaskKill(trackedIndex.Id);
                    if (!WaitForProcessExit(trackedIndex, 2000))
                    {
                        trackedIndex.Kill();
                        WaitForProcessExit(trackedIndex, 1500);
                    }
                }
                catch { }
            }
            if (trackedPortal != null && !HasProcessExited(trackedPortal))
            {
                AppendLog("管理器正在关闭，停止门户进程树。", "信息");
                try
                {
                    if (portalJob != IntPtr.Zero) TerminateJobObject(portalJob, 0);
                    if (trackedPortal != null && !WaitForProcessExit(trackedPortal, 3000))
                    {
                        SafeTaskKill(trackedPortal.Id);
                        if (!WaitForProcessExit(trackedPortal, 2500))
                        {
                            try { trackedPortal.Kill(); } catch { }
                        }
                    }
                }
                catch { }
            }
            CleanupPortalJob();
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "Local_File_Portal_Manager_019f798a", out created))
            {
                if (!created)
                {
                    MessageBox.Show("FILE 门户管理器已经在运行。", "FILE 门户管理器", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { ManagerForm.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new ManagerForm());
            }
        }
    }
}
