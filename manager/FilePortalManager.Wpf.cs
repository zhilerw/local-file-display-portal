using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

[assembly: AssemblyTitle("本地文件展示门户 管理器")]
[assembly: AssemblyDescription("本地文件展示门户的只读桌面管理器")]
[assembly: AssemblyCompany("本地文件展示门户")]
[assembly: AssemblyProduct("本地文件展示门户")]
[assembly: AssemblyCopyright("Copyright © 2026")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace FilePortalManager
{
    internal static class WpfPalette
    {
        public static readonly Color PageTop = Color.FromRgb(248, 250, 252);
        public static readonly Color PageBottom = Color.FromRgb(242, 244, 247);
        public static readonly Color Card = Color.FromArgb(244, 255, 255, 255);
        public static readonly Color CardSolid = Color.FromRgb(252, 253, 254);
        public static readonly Color Ink = Color.FromRgb(31, 41, 55);
        public static readonly Color Muted = Color.FromRgb(102, 112, 133);
        public static readonly Color Weak = Color.FromRgb(152, 162, 179);
        public static readonly Color Line = Color.FromRgb(228, 231, 236);
        public static readonly Color Blue = Color.FromRgb(37, 99, 235);
        public static readonly Color BlueHover = Color.FromRgb(29, 78, 216);
        public static readonly Color BluePressed = Color.FromRgb(30, 64, 175);
        public static readonly Color BluePale = Color.FromRgb(237, 243, 255);
        public static readonly Color Green = Color.FromRgb(22, 128, 58);
        public static readonly Color GreenPale = Color.FromRgb(236, 253, 243);
        public static readonly Color GreenLine = Color.FromRgb(199, 234, 212);
        public static readonly Color Amber = Color.FromRgb(181, 71, 8);
        public static readonly Color AmberPale = Color.FromRgb(255, 250, 235);
        public static readonly Color Red = Color.FromRgb(180, 35, 24);
        public static readonly Color RedPale = Color.FromRgb(254, 243, 242);
        public static readonly Color RedLine = Color.FromRgb(254, 205, 202);

        public static SolidColorBrush Brush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    internal enum WpfButtonTone
    {
        Primary,
        Secondary,
        Ghost,
        Danger,
        Navigation,
        Window
    }

    internal sealed class WpfSwitchToggle : ToggleButton
    {
        public WpfSwitchToggle()
        {
            Width = 44;
            Height = 24;
            MinWidth = 44;
            MinHeight = 24;
            Focusable = true;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;
            BorderThickness = new Thickness(0);

            FrameworkElementFactory empty = new FrameworkElementFactory(typeof(Grid));
            Template = new ControlTemplate(typeof(ToggleButton)) { VisualTree = empty };

            Checked += delegate { InvalidateVisual(); };
            Unchecked += delegate { InvalidateVisual(); };
            IsEnabledChanged += delegate { InvalidateVisual(); };
            MouseEnter += delegate { InvalidateVisual(); };
            MouseLeave += delegate { InvalidateVisual(); };
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            bool enabled = IsEnabled;
            bool selected = IsChecked == true;
            Color trackColor = selected ? WpfPalette.Blue : Color.FromRgb(203, 210, 220);
            if (IsMouseOver && enabled)
                trackColor = selected ? WpfPalette.BlueHover : Color.FromRgb(180, 188, 201);
            if (!enabled)
                trackColor = Color.FromRgb(226, 229, 234);

            Rect track = new Rect(0.5, 0.5, 43, 23);
            drawingContext.DrawRoundedRectangle(WpfPalette.Brush(trackColor), null, track, 12, 12);
            double centerX = selected ? 32 : 12;
            Color knobColor = enabled ? Colors.White : Color.FromRgb(246, 247, 249);
            drawingContext.DrawEllipse(WpfPalette.Brush(knobColor), null, new Point(centerX, 12), 9, 9);

            if (IsKeyboardFocused)
            {
                Pen focusPen = new Pen(WpfPalette.Brush(Color.FromRgb(147, 197, 253)), 2);
                drawingContext.DrawRoundedRectangle(null, focusPen, new Rect(-2, -2, 48, 28), 14, 14);
            }
        }
    }

    internal static class WpfProgram
    {
        [STAThread]
        public static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "Local_FILE_Portal_Manager_WPF_019f798a", out created))
            {
                if (!created)
                {
                    MessageBox.Show("FILE 门户管理器已经在运行。", "FILE 门户管理器", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                PortalController controller = null;
                try
                {
                    controller = new PortalController();
                    System.Windows.Application application = new System.Windows.Application();
                    application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    WpfManagerWindow window = new WpfManagerWindow(controller, application);
                    application.MainWindow = window;
                    application.Run(window);
                }
                catch (Exception exception)
                {
                    MessageBox.Show("管理器无法启动：\n" + exception.Message, "FILE 门户管理器", MessageBoxButton.OK, MessageBoxImage.Error);
                    if (controller != null)
                    {
                        try { controller.Shutdown(); } catch { }
                        try { controller.Dispose(); } catch { }
                    }
                }
            }
        }
    }

    internal sealed class WpfManagerWindow : Window
    {
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaSystemBackdropType = 38;
        private const int DwmWindowCornerRound = 2;
        private const int DwmBackdropMica = 2;
        private const uint MonitorDefaultToNearest = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo information);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        private readonly PortalController controller;
        private readonly System.Windows.Application application;
        private readonly Dictionary<string, Button> navigation = new Dictionary<string, Button>();
        private readonly Dictionary<string, UIElement> pages = new Dictionary<string, UIElement>();
        private readonly DispatcherTimer uiTimer;
        private readonly DispatcherTimer toastTimer;

        private Grid rootGrid;
        private Grid contentGrid;
        private Grid pageHost;
        private Border toastBorder;
        private TextBlock toastText;
        private TextBlock pageTitle;
        private TextBlock topSource;
        private TextBlock topState;
        private Ellipse topStateDot;
        private System.Windows.Forms.NotifyIcon trayIcon;
        private System.Windows.Forms.ToolStripMenuItem trayStartItem;
        private System.Windows.Forms.ToolStripMenuItem trayStopItem;

        private Grid dashboardHeroLayout;
        private UniformGrid dashboardMetrics;
        private Grid dashboardLowerGrid;
        private Border dashboardIndexCard;
        private Border dashboardLogCard;
        private Border heroAccent;
        private Ellipse heroStateDot;
        private TextBlock heroState;
        private TextBlock heroDescription;
        private TextBlock heroAddress;
        private TextBlock heroUptime;
        private Button startButton;
        private Button openButton;
        private Button restartButton;
        private Button stopButton;
        private TextBlock statFiles;
        private TextBlock statFolders;
        private TextBlock statBytes;
        private TextBlock statIndexed;
        private TextBlock dashboardSource;
        private TextBlock dashboardIndexStatus;
        private Button dashboardRefreshIndexButton;
        private Button dashboardOpenSourceButton;
        private TextBox dashboardLogBox;

        private TextBlock indexState;
        private TextBlock indexSource;
        private ProgressBar indexProgress;
        private Button indexSelectButton;
        private Button indexRefreshButton;
        private Button indexOpenSourceButton;
        private Button indexResetButton;
        private TextBlock indexFiles;
        private TextBlock indexCore;
        private TextBlock indexFolders;
        private TextBlock indexTechnical;
        private TextBlock indexGenerated;
        private TextBlock indexErrors;

        private TextBox fullLogBox;

        private Grid settingsColumns;
        private Border settingsMainCard;
        private StackPanel settingsSideStack;
        private TextBox sourceInput;
        private Button settingsBrowseButton;
        private TextBox portInput;
        private WpfSwitchToggle autoOpenToggle;
        private WpfSwitchToggle autoStartToggle;
        private TextBlock settingsMessage;
        private TextBlock settingsNode;
        private TextBlock settingsProjectPath;
        private Button saveSettingsButton;

        private bool healthCheckRunning;
        private bool closing;
        private bool settingsDirty;
        private int healthTick;
        private string currentPage = "dashboard";

        public WpfManagerWindow(PortalController portalController, System.Windows.Application ownerApplication)
        {
            controller = portalController;
            application = ownerApplication;

            Title = "FILE 门户管理器";
            Width = 1180;
            Height = 760;
            MinWidth = 960;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            AllowsTransparency = false;
            Background = Brushes.Transparent;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 13;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 56;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.CornerRadius = new CornerRadius(14);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            BuildShell();
            BuildTrayIcon();

            controller.Changed += OnControllerChanged;
            controller.LogChanged += OnLogChanged;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            LocationChanged += delegate { UpdateWorkspaceBounds(); };
            SizeChanged += OnWindowSizeChanged;
            StateChanged += OnWindowStateChanged;
            Closing += OnWindowClosing;
            Closed += OnWindowClosed;
            PreviewKeyDown += OnPreviewKeyDown;

            uiTimer = new DispatcherTimer(DispatcherPriority.Background);
            uiTimer.Interval = TimeSpan.FromSeconds(1);
            uiTimer.Tick += OnUiTimerTick;
            uiTimer.Start();

            toastTimer = new DispatcherTimer(DispatcherPriority.Background);
            toastTimer.Interval = TimeSpan.FromSeconds(2.8);
            toastTimer.Tick += delegate
            {
                toastTimer.Stop();
                toastBorder.Visibility = Visibility.Collapsed;
            };

            ShowPage("dashboard");
            RefreshAllUi();
        }

        private void BuildShell()
        {
            rootGrid = new Grid();
            rootGrid.Background = CreatePageBackground(false);
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(208) });
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Content = rootGrid;

            Border sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            rootGrid.Children.Add(sidebar);

            contentGrid = new Grid();
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(contentGrid, 1);
            rootGrid.Children.Add(contentGrid);

            UIElement titleBar = BuildTitleBar();
            Grid.SetRow(titleBar, 0);
            contentGrid.Children.Add(titleBar);

            pageHost = new Grid();
            pageHost.Margin = new Thickness(24, 12, 24, 24);
            Grid.SetRow(pageHost, 1);
            contentGrid.Children.Add(pageHost);

            AddPage("dashboard", BuildDashboardPage());
            AddPage("index", BuildIndexPage());
            AddPage("logs", BuildLogsPage());
            AddPage("settings", BuildSettingsPage());

            toastText = MakeText("", 13, FontWeights.SemiBold, WpfPalette.Brush(Colors.White));
            toastBorder = new Border();
            toastBorder.Background = WpfPalette.Brush(Color.FromArgb(238, 31, 41, 55));
            toastBorder.CornerRadius = new CornerRadius(10);
            toastBorder.Padding = new Thickness(16, 11, 16, 11);
            toastBorder.Margin = new Thickness(24);
            toastBorder.HorizontalAlignment = HorizontalAlignment.Right;
            toastBorder.VerticalAlignment = VerticalAlignment.Bottom;
            toastBorder.Child = toastText;
            toastBorder.Visibility = Visibility.Collapsed;
            toastBorder.Effect = MakeShadow(18, 0.18, 4);
            Grid.SetColumnSpan(toastBorder, 2);
            Panel.SetZIndex(toastBorder, 100);
            rootGrid.Children.Add(toastBorder);
        }

        private Border BuildSidebar()
        {
            Border sidebar = new Border();
            sidebar.Background = WpfPalette.Brush(Color.FromArgb(238, 249, 250, 252));
            sidebar.BorderBrush = WpfPalette.Brush(WpfPalette.Line);
            sidebar.BorderThickness = new Thickness(0, 0, 1, 0);

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(80) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.Child = layout;

            Grid brandGrid = new Grid { Margin = new Thickness(20, 16, 14, 12) };
            brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Border mark = new Border();
            mark.Width = 36;
            mark.Height = 36;
            mark.CornerRadius = new CornerRadius(11);
            mark.Background = new LinearGradientBrush(WpfPalette.Blue, Color.FromRgb(72, 117, 236), 45);
            mark.Child = MakeText("F", 17, FontWeights.Bold, WpfPalette.Brush(Colors.White), TextAlignment.Center);
            brandGrid.Children.Add(mark);

            StackPanel brandText = new StackPanel { Margin = new Thickness(10, -1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(MakeText("FILE", 14, FontWeights.Bold, WpfPalette.Brush(WpfPalette.Ink)));
            brandText.Children.Add(MakeText("门户管理器", 11, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted)));
            Grid.SetColumn(brandText, 1);
            brandGrid.Children.Add(brandText);
            layout.Children.Add(brandGrid);

            StackPanel navPanel = new StackPanel { Margin = new Thickness(12, 18, 12, 0) };
            TextBlock navTitle = MakeText("管理", 11, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Weak));
            navTitle.Margin = new Thickness(12, 0, 0, 10);
            navPanel.Children.Add(navTitle);
            navPanel.Children.Add(MakeNavButton("dashboard", "控制台"));
            navPanel.Children.Add(MakeNavButton("index", "文件索引"));
            navPanel.Children.Add(MakeNavButton("logs", "运行日志"));
            navPanel.Children.Add(MakeNavButton("settings", "设置"));
            Grid.SetRow(navPanel, 1);
            layout.Children.Add(navPanel);

            Border safety = new Border();
            safety.Margin = new Thickness(14, 12, 14, 18);
            safety.Padding = new Thickness(14, 12, 14, 12);
            safety.CornerRadius = new CornerRadius(12);
            safety.Background = WpfPalette.Brush(WpfPalette.GreenPale);
            safety.BorderBrush = WpfPalette.Brush(WpfPalette.GreenLine);
            safety.BorderThickness = new Thickness(1);
            StackPanel safetyText = new StackPanel();
            safetyText.Children.Add(MakeText("只读保护已启用", 12, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Green)));
            TextBlock safetyDescription = MakeText("不会写入、移动或删除源文件", 10.5, FontWeights.Normal, WpfPalette.Brush(Color.FromRgb(56, 118, 79)));
            safetyDescription.Margin = new Thickness(0, 4, 0, 0);
            safetyDescription.TextWrapping = TextWrapping.Wrap;
            safetyText.Children.Add(safetyDescription);
            safety.Child = safetyText;
            Grid.SetRow(safety, 2);
            layout.Children.Add(safety);
            return sidebar;
        }

        private UIElement BuildTitleBar()
        {
            Grid bar = new Grid { Background = Brushes.Transparent };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.MouseLeftButtonDown += OnTitleBarMouseDown;

            pageTitle = MakeText("控制台", 19, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            pageTitle.Margin = new Thickness(28, 0, 12, 0);
            pageTitle.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(pageTitle);

            StackPanel statusArea = new StackPanel();
            statusArea.Orientation = Orientation.Horizontal;
            statusArea.VerticalAlignment = VerticalAlignment.Center;
            statusArea.Margin = new Thickness(12, 0, 14, 0);
            topSource = MakeText("", 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            topSource.MaxWidth = 245;
            topSource.TextTrimming = TextTrimming.CharacterEllipsis;
            topSource.VerticalAlignment = VerticalAlignment.Center;
            statusArea.Children.Add(topSource);
            Border divider = new Border();
            divider.Width = 1;
            divider.Height = 18;
            divider.Background = WpfPalette.Brush(WpfPalette.Line);
            divider.Margin = new Thickness(14, 0, 14, 0);
            statusArea.Children.Add(divider);
            topStateDot = new Ellipse { Width = 8, Height = 8, Fill = WpfPalette.Brush(WpfPalette.Weak), VerticalAlignment = VerticalAlignment.Center };
            statusArea.Children.Add(topStateDot);
            topState = MakeText("已停止", 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Muted));
            topState.Margin = new Thickness(7, 0, 0, 0);
            topState.VerticalAlignment = VerticalAlignment.Center;
            statusArea.Children.Add(topState);
            Grid.SetColumn(statusArea, 1);
            bar.Children.Add(statusArea);

            StackPanel windowButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 12, 8) };
            Button minimize = MakeWindowButton(CreateMinimizePath(), "最小化");
            minimize.Click += delegate { WindowState = WindowState.Minimized; };
            windowButtons.Children.Add(minimize);
            Button close = MakeWindowButton(CreateClosePath(), "关闭");
            close.Margin = new Thickness(4, 0, 0, 0);
            close.Click += delegate { Close(); };
            windowButtons.Children.Add(close);
            Grid.SetColumn(windowButtons, 2);
            bar.Children.Add(windowButtons);
            return bar;
        }

        private Button MakeNavButton(string key, string label)
        {
            Button button = MakeButton(label, WpfButtonTone.Navigation, null);
            button.Height = 44;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = new Thickness(16, 0, 12, 0);
            button.Margin = new Thickness(0, 2, 0, 2);
            button.Tag = key;
            button.Click += delegate { ShowPage(key); };
            navigation[key] = button;
            return button;
        }

        private Button MakeWindowButton(System.Windows.Shapes.Path icon, string toolTip)
        {
            Button button = MakeButton("", WpfButtonTone.Window, null);
            button.Width = 40;
            button.Height = 36;
            button.Padding = new Thickness(0);
            button.Content = icon;
            button.ToolTip = toolTip;
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        private System.Windows.Shapes.Path CreateMinimizePath()
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3,8 L 13,8"),
                Stroke = WpfPalette.Brush(WpfPalette.Muted),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 16,
                Height = 16,
                Stretch = Stretch.None
            };
        }

        private System.Windows.Shapes.Path CreateClosePath()
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 4,4 L 12,12 M 12,4 L 4,12"),
                Stroke = WpfPalette.Brush(WpfPalette.Muted),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 16,
                Height = 16,
                Stretch = Stretch.None
            };
        }

        private void AddPage(string key, UIElement page)
        {
            page.Visibility = Visibility.Collapsed;
            pages[key] = page;
            pageHost.Children.Add(page);
        }

        private UIElement BuildDashboardPage()
        {
            ScrollViewer scroller = MakePageScroller();
            StackPanel stack = new StackPanel();
            scroller.Content = stack;

            Border heroCard = MakeCard(true);
            heroCard.Padding = new Thickness(0);
            heroCard.MinHeight = 164;
            Grid heroFrame = new Grid();
            heroFrame.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            heroFrame.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroAccent = new Border();
            heroAccent.Background = WpfPalette.Brush(WpfPalette.Weak);
            heroAccent.CornerRadius = new CornerRadius(14, 0, 0, 14);
            heroFrame.Children.Add(heroAccent);

            dashboardHeroLayout = new Grid { Margin = new Thickness(24, 20, 24, 20) };
            dashboardHeroLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dashboardHeroLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dashboardHeroLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(dashboardHeroLayout, 1);
            heroFrame.Children.Add(dashboardHeroLayout);

            StackPanel statusStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel statusLine = new StackPanel { Orientation = Orientation.Horizontal };
            heroStateDot = new Ellipse { Width = 9, Height = 9, Fill = WpfPalette.Brush(WpfPalette.Weak), VerticalAlignment = VerticalAlignment.Center };
            statusLine.Children.Add(heroStateDot);
            TextBlock statusCaption = MakeText("服务状态", 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Muted));
            statusCaption.Margin = new Thickness(8, 0, 0, 0);
            statusLine.Children.Add(statusCaption);
            statusStack.Children.Add(statusLine);
            heroState = MakeText("门户服务已停止", 24, FontWeights.Bold, WpfPalette.Brush(WpfPalette.Ink));
            heroState.Margin = new Thickness(0, 8, 0, 0);
            statusStack.Children.Add(heroState);
            heroDescription = MakeText("启动服务后即可在浏览器中查看文件门户", 12, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            heroDescription.Margin = new Thickness(0, 4, 0, 0);
            heroDescription.TextWrapping = TextWrapping.Wrap;
            statusStack.Children.Add(heroDescription);
            StackPanel metadata = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            heroAddress = MakeText("", 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            metadata.Children.Add(heroAddress);
            heroUptime = MakeText("未运行", 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Green));
            heroUptime.Margin = new Thickness(18, 0, 0, 0);
            metadata.Children.Add(heroUptime);
            statusStack.Children.Add(metadata);
            dashboardHeroLayout.Children.Add(statusStack);

            WrapPanel actionPanel = new WrapPanel();
            actionPanel.HorizontalAlignment = HorizontalAlignment.Right;
            actionPanel.VerticalAlignment = VerticalAlignment.Bottom;
            actionPanel.Margin = new Thickness(24, 0, 0, 0);
            startButton = MakeButton("启动服务", WpfButtonTone.Primary, OnStartClick);
            startButton.Width = 108;
            actionPanel.Children.Add(startButton);
            openButton = MakeButton("打开门户", WpfButtonTone.Primary, OnOpenClick);
            openButton.Width = 108;
            openButton.Margin = new Thickness(8, 0, 0, 0);
            actionPanel.Children.Add(openButton);
            restartButton = MakeButton("重新启动", WpfButtonTone.Secondary, OnRestartClick);
            restartButton.Width = 104;
            restartButton.Margin = new Thickness(8, 0, 0, 0);
            actionPanel.Children.Add(restartButton);
            stopButton = MakeButton("停止服务", WpfButtonTone.Danger, OnStopClick);
            stopButton.Width = 104;
            stopButton.Margin = new Thickness(8, 0, 0, 0);
            actionPanel.Children.Add(stopButton);
            Grid.SetColumn(actionPanel, 1);
            dashboardHeroLayout.Children.Add(actionPanel);
            heroCard.Child = heroFrame;
            stack.Children.Add(heroCard);

            dashboardMetrics = new UniformGrid { Columns = 4, Margin = new Thickness(0, 16, 0, 0) };
            dashboardMetrics.Children.Add(MakeMetricCard("已索引文件", "—", "完整可搜索", out statFiles));
            dashboardMetrics.Children.Add(MakeMetricCard("文件夹", "—", "目录结构", out statFolders));
            dashboardMetrics.Children.Add(MakeMetricCard("文件总大小", "—", "仅统计元数据", out statBytes));
            dashboardMetrics.Children.Add(MakeMetricCard("上次索引", "—", "索引更新时间", out statIndexed));
            stack.Children.Add(dashboardMetrics);

            dashboardLowerGrid = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44, GridUnitType.Star) });
            dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56, GridUnitType.Star) });
            dashboardLowerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            dashboardIndexCard = MakeCard(false);
            dashboardIndexCard.MinHeight = 224;
            StackPanel indexContent = new StackPanel();
            DockPanel indexTitleRow = new DockPanel();
            Border readOnly = MakePill("只读", WpfPalette.GreenPale, WpfPalette.Green);
            readOnly.Margin = new Thickness(10, 0, 0, 0);
            TextBlock indexCardTitle = MakeText("文件索引", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            indexTitleRow.Children.Add(indexCardTitle);
            indexTitleRow.Children.Add(readOnly);
            indexContent.Children.Add(indexTitleRow);
            dashboardSource = MakeText("", 12, FontWeights.Medium, WpfPalette.Brush(WpfPalette.Ink));
            dashboardSource.Margin = new Thickness(0, 19, 0, 0);
            dashboardSource.TextTrimming = TextTrimming.CharacterEllipsis;
            dashboardSource.ToolTip = controller.SourceRoot;
            indexContent.Children.Add(dashboardSource);
            dashboardIndexStatus = MakeText("等待读取索引信息", 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            dashboardIndexStatus.Margin = new Thickness(0, 9, 0, 0);
            dashboardIndexStatus.TextWrapping = TextWrapping.Wrap;
            indexContent.Children.Add(dashboardIndexStatus);
            WrapPanel indexActions = new WrapPanel { Margin = new Thickness(0, 22, 0, 0) };
            dashboardRefreshIndexButton = MakeButton("刷新索引", WpfButtonTone.Primary, OnRefreshIndexClick);
            dashboardRefreshIndexButton.Width = 104;
            indexActions.Children.Add(dashboardRefreshIndexButton);
            dashboardOpenSourceButton = MakeButton("查看源目录", WpfButtonTone.Secondary, OnOpenSourceClick);
            dashboardOpenSourceButton.Width = 112;
            dashboardOpenSourceButton.Margin = new Thickness(8, 0, 0, 0);
            indexActions.Children.Add(dashboardOpenSourceButton);
            indexContent.Children.Add(indexActions);
            dashboardIndexCard.Child = indexContent;
            dashboardLowerGrid.Children.Add(dashboardIndexCard);

            dashboardLogCard = MakeCard(false);
            dashboardLogCard.MinHeight = 224;
            Grid logContent = new Grid();
            logContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            DockPanel logHeader = new DockPanel();
            Button allLogs = MakeButton("查看全部", WpfButtonTone.Ghost, delegate { ShowPage("logs"); });
            allLogs.Width = 88;
            allLogs.Height = 34;
            DockPanel.SetDock(allLogs, Dock.Right);
            logHeader.Children.Add(allLogs);
            logHeader.Children.Add(MakeText("近期活动", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            logContent.Children.Add(logHeader);
            dashboardLogBox = MakeLogBox();
            dashboardLogBox.Margin = new Thickness(0, 14, 0, 0);
            dashboardLogBox.MinHeight = 138;
            Grid.SetRow(dashboardLogBox, 1);
            logContent.Children.Add(dashboardLogBox);
            dashboardLogCard.Child = logContent;
            Grid.SetColumn(dashboardLogCard, 2);
            dashboardLowerGrid.Children.Add(dashboardLogCard);
            stack.Children.Add(dashboardLowerGrid);
            return scroller;
        }

        private UIElement BuildIndexPage()
        {
            ScrollViewer scroller = MakePageScroller();
            StackPanel stack = new StackPanel();
            scroller.Content = stack;

            Border summary = MakeCard(true);
            Grid summaryLayout = new Grid();
            summaryLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            summaryLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel summaryText = new StackPanel();
            summaryText.Children.Add(MakeText("索引概览", 19, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            TextBlock summaryHelp = MakeText("管理门户展示数据，不会修改源文件", 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            summaryHelp.Margin = new Thickness(0, 4, 0, 0);
            summaryText.Children.Add(summaryHelp);
            indexSource = MakeText("", 12.5, FontWeights.Medium, WpfPalette.Brush(WpfPalette.Ink));
            indexSource.Margin = new Thickness(0, 19, 0, 0);
            indexSource.TextTrimming = TextTrimming.CharacterEllipsis;
            summaryText.Children.Add(indexSource);
            indexState = MakeText("索引已就绪", 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Green));
            indexState.Margin = new Thickness(0, 9, 0, 0);
            summaryText.Children.Add(indexState);
            summaryLayout.Children.Add(summaryText);

            WrapPanel summaryActions = new WrapPanel { Margin = new Thickness(24, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            indexSelectButton = MakeButton("选择目录", WpfButtonTone.Primary, OnSelectIndexSourceClick);
            indexSelectButton.Width = 108;
            summaryActions.Children.Add(indexSelectButton);
            indexRefreshButton = MakeButton("刷新索引", WpfButtonTone.Secondary, OnRefreshIndexClick);
            indexRefreshButton.Width = 108;
            indexRefreshButton.Margin = new Thickness(8, 0, 0, 0);
            summaryActions.Children.Add(indexRefreshButton);
            indexOpenSourceButton = MakeButton("查看目录", WpfButtonTone.Secondary, OnOpenSourceClick);
            indexOpenSourceButton.Width = 108;
            indexOpenSourceButton.Margin = new Thickness(8, 0, 0, 0);
            summaryActions.Children.Add(indexOpenSourceButton);
            indexResetButton = MakeButton("重置索引", WpfButtonTone.Danger, OnResetIndexClick);
            indexResetButton.Width = 108;
            indexResetButton.Margin = new Thickness(8, 0, 0, 0);
            summaryActions.Children.Add(indexResetButton);
            Grid.SetColumn(summaryActions, 1);
            summaryLayout.Children.Add(summaryActions);

            Grid summaryFrame = new Grid();
            summaryFrame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            summaryFrame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            summaryFrame.Children.Add(summaryLayout);
            indexProgress = new ProgressBar();
            indexProgress.Height = 5;
            indexProgress.Margin = new Thickness(0, 21, 0, 0);
            indexProgress.IsIndeterminate = true;
            indexProgress.Foreground = WpfPalette.Brush(WpfPalette.Blue);
            indexProgress.Background = WpfPalette.Brush(WpfPalette.Line);
            indexProgress.Visibility = Visibility.Collapsed;
            Grid.SetRow(indexProgress, 1);
            summaryFrame.Children.Add(indexProgress);
            summary.Child = summaryFrame;
            stack.Children.Add(summary);

            UniformGrid metrics = new UniformGrid { Columns = 4, Margin = new Thickness(0, 16, 0, 0) };
            metrics.SizeChanged += delegate { metrics.Columns = metrics.ActualWidth < 720 ? 2 : 4; };
            metrics.Children.Add(MakeMetricCard("全部文件", "—", "完整索引", out indexFiles));
            metrics.Children.Add(MakeMetricCard("作品内容", "—", "默认展示", out indexCore));
            metrics.Children.Add(MakeMetricCard("文件夹", "—", "目录结构", out indexFolders));
            metrics.Children.Add(MakeMetricCard("技术文件", "—", "默认折叠", out indexTechnical));
            stack.Children.Add(metrics);

            Border detail = MakeCard(false);
            detail.Margin = new Thickness(0, 16, 0, 0);
            StackPanel detailStack = new StackPanel();
            detailStack.Children.Add(MakeText("最近一次索引结果", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            detailStack.Children.Add(MakeDetailRow("生成时间", out indexGenerated));
            detailStack.Children.Add(MakeDetailRow("扫描错误", out indexErrors));
            Border safety = new Border();
            safety.Margin = new Thickness(0, 18, 0, 0);
            safety.Padding = new Thickness(12, 9, 12, 9);
            safety.CornerRadius = new CornerRadius(8);
            safety.Background = WpfPalette.Brush(WpfPalette.GreenPale);
            safety.Child = MakeText("只读扫描 · 原子替换索引 · 不在源目录生成缓存", 11, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Green));
            detailStack.Children.Add(safety);
            detail.Child = detailStack;
            stack.Children.Add(detail);
            return scroller;
        }

        private UIElement BuildLogsPage()
        {
            Grid page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border toolbar = MakeCard(false);
            toolbar.Padding = new Thickness(18, 12, 14, 12);
            Grid toolbarGrid = new Grid();
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock logsTitle = MakeText("管理器运行日志", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            logsTitle.VerticalAlignment = VerticalAlignment.Center;
            toolbarGrid.Children.Add(logsTitle);
            WrapPanel logActions = new WrapPanel();
            Button copy = MakeButton("复制日志", WpfButtonTone.Secondary, OnCopyLogClick);
            copy.Width = 96;
            logActions.Children.Add(copy);
            Button openFile = MakeButton("打开日志文件", WpfButtonTone.Secondary, OnOpenLogClick);
            openFile.Width = 120;
            openFile.Margin = new Thickness(8, 0, 0, 0);
            logActions.Children.Add(openFile);
            Button clear = MakeButton("清空日志", WpfButtonTone.Danger, OnClearLogClick);
            clear.Width = 104;
            clear.Margin = new Thickness(8, 0, 0, 0);
            logActions.Children.Add(clear);
            Grid.SetColumn(logActions, 1);
            toolbarGrid.Children.Add(logActions);
            toolbar.Child = toolbarGrid;
            page.Children.Add(toolbar);

            Border logCard = MakeCard(true);
            logCard.Margin = new Thickness(0, 16, 0, 0);
            logCard.Padding = new Thickness(16);
            fullLogBox = MakeLogBox();
            fullLogBox.FontFamily = new FontFamily("Consolas");
            fullLogBox.FontSize = 13;
            fullLogBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            fullLogBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            fullLogBox.TextWrapping = TextWrapping.NoWrap;
            logCard.Child = fullLogBox;
            Grid.SetRow(logCard, 1);
            page.Children.Add(logCard);
            return page;
        }

        private UIElement BuildSettingsPage()
        {
            ScrollViewer scroller = MakePageScroller();
            settingsColumns = new Grid();
            settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64, GridUnitType.Star), MinWidth = 520 });
            settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36, GridUnitType.Star), MinWidth = 286 });
            settingsColumns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            scroller.Content = settingsColumns;

            settingsMainCard = MakeCard(true);
            StackPanel mainStack = new StackPanel();
            mainStack.Children.Add(MakeText("服务与文件源", 17, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            TextBlock mainHelp = MakeText("端口和源目录仅可在服务停止时修改。", 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            mainHelp.Margin = new Thickness(0, 4, 0, 0);
            mainStack.Children.Add(mainHelp);

            TextBlock portLabel = MakeText("服务端口", 12, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            portLabel.Margin = new Thickness(0, 24, 0, 8);
            mainStack.Children.Add(portLabel);
            Grid portRow = new Grid();
            portRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
            portRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            portRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            portInput = MakeInputBox(controller.Port.ToString(CultureInfo.InvariantCulture));
            portInput.MaxLength = 5;
            portInput.PreviewTextInput += OnPortPreviewTextInput;
            DataObject.AddPastingHandler(portInput, OnPortPaste);
            portRow.Children.Add(portInput);
            Border localPill = MakePill("仅本机 · 127.0.0.1", WpfPalette.BluePale, WpfPalette.Blue);
            localPill.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(localPill, 2);
            portRow.Children.Add(localPill);
            mainStack.Children.Add(portRow);
            TextBlock portHelp = MakeText("可用范围 1024–65535", 10.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            portHelp.Margin = new Thickness(0, 6, 0, 0);
            mainStack.Children.Add(portHelp);

            DockPanel sourceLabelRow = new DockPanel { Margin = new Thickness(0, 22, 0, 8) };
            sourceLabelRow.Children.Add(MakeText("只读源目录", 12, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            Border sourcePill = MakePill("只读", WpfPalette.GreenPale, WpfPalette.Green);
            sourcePill.Margin = new Thickness(9, 0, 0, 0);
            sourceLabelRow.Children.Add(sourcePill);
            mainStack.Children.Add(sourceLabelRow);

            Grid sourceRow = new Grid();
            sourceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 260 });
            sourceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            sourceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            sourceInput = MakeInputBox(controller.SourceRoot);
            sourceInput.ToolTip = controller.SourceRoot;
            sourceInput.IsReadOnly = true;
            sourceRow.Children.Add(sourceInput);
            settingsBrowseButton = MakeButton("选择目录", WpfButtonTone.Secondary, OnBrowseSourceClick);
            settingsBrowseButton.Width = 104;
            Grid.SetColumn(settingsBrowseButton, 2);
            sourceRow.Children.Add(settingsBrowseButton);
            mainStack.Children.Add(sourceRow);

            Border sourceSafety = new Border();
            sourceSafety.Margin = new Thickness(0, 12, 0, 0);
            sourceSafety.Padding = new Thickness(13, 11, 13, 11);
            sourceSafety.CornerRadius = new CornerRadius(9);
            sourceSafety.Background = WpfPalette.Brush(WpfPalette.GreenPale);
            sourceSafety.BorderBrush = WpfPalette.Brush(WpfPalette.GreenLine);
            sourceSafety.BorderThickness = new Thickness(1);
            TextBlock sourceSafetyText = MakeText("管理器只读取文件信息和预览内容，不会在源目录生成索引、缓存或日志。", 10.8, FontWeights.Normal, WpfPalette.Brush(Color.FromRgb(56, 118, 79)));
            sourceSafetyText.TextWrapping = TextWrapping.Wrap;
            sourceSafety.Child = sourceSafetyText;
            mainStack.Children.Add(sourceSafety);

            settingsMessage = MakeText("", 10.8, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Muted));
            settingsMessage.Margin = new Thickness(0, 12, 0, 0);
            settingsMessage.TextWrapping = TextWrapping.Wrap;
            mainStack.Children.Add(settingsMessage);

            DockPanel saveRow = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
            saveSettingsButton = MakeButton("保存并应用", WpfButtonTone.Primary, OnSaveSettingsClick);
            saveSettingsButton.Width = 120;
            saveSettingsButton.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(saveSettingsButton, Dock.Right);
            saveRow.Children.Add(saveSettingsButton);
            mainStack.Children.Add(saveRow);
            settingsMainCard.Child = mainStack;
            settingsColumns.Children.Add(settingsMainCard);

            settingsSideStack = new StackPanel();
            Grid.SetColumn(settingsSideStack, 2);
            settingsColumns.Children.Add(settingsSideStack);

            Border behaviorCard = MakeCard(false);
            StackPanel behaviorStack = new StackPanel();
            behaviorStack.Children.Add(MakeText("启动行为", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            behaviorStack.Children.Add(MakeToggleRow("服务就绪后自动打开门户", "启动成功后使用默认浏览器打开", out autoOpenToggle));
            behaviorStack.Children.Add(MakeDivider());
            behaviorStack.Children.Add(MakeToggleRow("打开管理器时自动启动门户", "无需再次点击启动服务", out autoStartToggle));
            behaviorCard.Child = behaviorStack;
            settingsSideStack.Children.Add(behaviorCard);

            Border policyCard = MakeCard(false);
            policyCard.Margin = new Thickness(0, 16, 0, 0);
            StackPanel policyStack = new StackPanel();
            DockPanel policyHeader = new DockPanel();
            Border forced = MakePill("强制启用", WpfPalette.GreenPale, WpfPalette.Green);
            DockPanel.SetDock(forced, Dock.Right);
            policyHeader.Children.Add(forced);
            policyHeader.Children.Add(MakeText("安全策略", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            policyStack.Children.Add(policyHeader);
            TextBlock policyTitle = MakeText("关闭管理器时停止门户", 12, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            policyTitle.Margin = new Thickness(0, 16, 0, 0);
            policyStack.Children.Add(policyTitle);
            TextBlock policyHelp = MakeText("避免后台服务在管理器退出后继续运行。", 10.8, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            policyHelp.Margin = new Thickness(0, 5, 0, 0);
            policyHelp.TextWrapping = TextWrapping.Wrap;
            policyStack.Children.Add(policyHelp);
            policyCard.Child = policyStack;
            settingsSideStack.Children.Add(policyCard);

            Border projectCard = MakeCard(false);
            projectCard.Margin = new Thickness(0, 16, 0, 0);
            StackPanel projectStack = new StackPanel();
            projectStack.Children.Add(MakeText("项目信息", 15, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink)));
            TextBlock projectLabel = MakeText("门户项目目录", 10.8, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            projectLabel.Margin = new Thickness(0, 15, 0, 0);
            projectStack.Children.Add(projectLabel);
            settingsProjectPath = MakeText(controller.ProjectRoot, 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            settingsProjectPath.Margin = new Thickness(0, 4, 0, 0);
            settingsProjectPath.TextTrimming = TextTrimming.CharacterEllipsis;
            settingsProjectPath.ToolTip = controller.ProjectRoot;
            projectStack.Children.Add(settingsProjectPath);
            settingsNode = MakeText("Node.js：检测中…", 10.8, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            settingsNode.Margin = new Thickness(0, 13, 0, 0);
            settingsNode.TextWrapping = TextWrapping.Wrap;
            projectStack.Children.Add(settingsNode);
            Button openProject = MakeButton("打开项目目录", WpfButtonTone.Secondary, OnOpenProjectClick);
            openProject.Margin = new Thickness(0, 16, 0, 0);
            openProject.HorizontalAlignment = HorizontalAlignment.Stretch;
            projectStack.Children.Add(openProject);
            projectCard.Child = projectStack;
            settingsSideStack.Children.Add(projectCard);

            portInput.TextChanged += OnSettingEdited;
            autoOpenToggle.Checked += OnSettingEdited;
            autoOpenToggle.Unchecked += OnSettingEdited;
            autoStartToggle.Checked += OnSettingEdited;
            autoStartToggle.Unchecked += OnSettingEdited;
            return scroller;
        }

        private ScrollViewer MakePageScroller()
        {
            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = true,
                PanningMode = PanningMode.VerticalOnly
            };
        }

        private Border MakeCard(bool shadow)
        {
            LinearGradientBrush glass = new LinearGradientBrush();
            glass.StartPoint = new Point(0, 0);
            glass.EndPoint = new Point(0, 1);
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(248, 255, 255, 255), 0));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(239, 250, 251, 253), 1));
            Border card = new Border();
            card.Background = glass;
            card.BorderBrush = WpfPalette.Brush(WpfPalette.Line);
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(14);
            card.Padding = new Thickness(24);
            if (shadow) card.Effect = MakeShadow(18, 0.10, 3);
            return card;
        }

        private DropShadowEffect MakeShadow(double blurRadius, double opacity, double depth)
        {
            return new DropShadowEffect
            {
                BlurRadius = blurRadius,
                Opacity = opacity,
                ShadowDepth = depth,
                Direction = 270,
                Color = Color.FromRgb(31, 41, 55),
                RenderingBias = RenderingBias.Performance
            };
        }

        private Border MakeMetricCard(string title, string initialValue, string note, out TextBlock value)
        {
            Border card = MakeCard(false);
            card.Margin = new Thickness(0, 0, 12, 0);
            card.MinHeight = 108;
            card.Padding = new Thickness(18, 15, 18, 14);
            StackPanel content = new StackPanel();
            content.Children.Add(MakeText(title, 11, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted)));
            value = MakeText(initialValue, 21, FontWeights.Bold, WpfPalette.Brush(WpfPalette.Ink));
            value.Margin = new Thickness(0, 5, 0, 0);
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(value);
            TextBlock noteText = MakeText(note, 10, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Weak));
            noteText.Margin = new Thickness(0, 3, 0, 0);
            content.Children.Add(noteText);
            card.Child = content;
            return card;
        }

        private Grid MakeDetailRow(string title, out TextBlock value)
        {
            Grid row = new Grid { MinHeight = 46, Margin = new Thickness(0, 10, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.RowDefinitions.Add(new RowDefinition { Height = new GridLength(45) });
            row.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) });
            TextBlock titleText = MakeText(title, 11.5, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            titleText.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(titleText);
            value = MakeText("—", 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.VerticalAlignment = VerticalAlignment.Center;
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            Border divider = new Border { Height = 1, Background = WpfPalette.Brush(Color.FromRgb(234, 236, 240)) };
            Grid.SetRow(divider, 1);
            Grid.SetColumnSpan(divider, 2);
            row.Children.Add(divider);
            return row;
        }

        private Grid MakeToggleRow(string title, string description, out WpfSwitchToggle toggle)
        {
            Grid row = new Grid { Margin = new Thickness(0, 16, 0, 14), MinHeight = 46 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            StackPanel text = new StackPanel();
            TextBlock titleText = MakeText(title, 11.5, FontWeights.SemiBold, WpfPalette.Brush(WpfPalette.Ink));
            titleText.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(titleText);
            TextBlock descriptionText = MakeText(description, 10.3, FontWeights.Normal, WpfPalette.Brush(WpfPalette.Muted));
            descriptionText.Margin = new Thickness(0, 3, 0, 0);
            descriptionText.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(descriptionText);
            row.Children.Add(text);
            toggle = new WpfSwitchToggle { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);
            return row;
        }

        private Border MakeDivider()
        {
            return new Border { Height = 1, Background = WpfPalette.Brush(Color.FromRgb(234, 236, 240)) };
        }

        private Border MakePill(string text, Color background, Color foreground)
        {
            Border pill = new Border();
            pill.Background = WpfPalette.Brush(background);
            pill.CornerRadius = new CornerRadius(9);
            pill.Padding = new Thickness(8, 3, 8, 3);
            pill.HorizontalAlignment = HorizontalAlignment.Left;
            pill.VerticalAlignment = VerticalAlignment.Center;
            pill.Child = MakeText(text, 10, FontWeights.SemiBold, WpfPalette.Brush(foreground));
            return pill;
        }

        private TextBox MakeInputBox(string value)
        {
            TextBox input = new TextBox();
            input.Text = value ?? "";
            input.Height = 40;
            input.Padding = new Thickness(11, 8, 11, 7);
            input.FontSize = 13;
            input.Foreground = WpfPalette.Brush(WpfPalette.Ink);
            input.Background = WpfPalette.Brush(Color.FromRgb(255, 255, 255));
            input.BorderBrush = WpfPalette.Brush(Color.FromRgb(208, 213, 221));
            input.BorderThickness = new Thickness(1);
            input.VerticalContentAlignment = VerticalAlignment.Center;
            return input;
        }

        private TextBox MakeLogBox()
        {
            TextBox box = new TextBox();
            box.IsReadOnly = true;
            box.AcceptsReturn = true;
            box.AcceptsTab = true;
            box.BorderThickness = new Thickness(0);
            box.Background = WpfPalette.Brush(Color.FromRgb(250, 251, 252));
            box.Foreground = WpfPalette.Brush(Color.FromRgb(70, 82, 103));
            box.FontFamily = new FontFamily("Consolas");
            box.FontSize = 12.5;
            box.Padding = new Thickness(12);
            box.TextWrapping = TextWrapping.NoWrap;
            box.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.IsTabStop = false;
            return box;
        }

        private TextBlock MakeText(string text, double size, FontWeight weight, Brush foreground)
        {
            return MakeText(text, size, weight, foreground, TextAlignment.Left);
        }

        private TextBlock MakeText(string text, double size, FontWeight weight, Brush foreground, TextAlignment alignment)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                Foreground = foreground,
                TextAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private Button MakeButton(string text, WpfButtonTone tone, RoutedEventHandler clickHandler)
        {
            Button button = new Button();
            button.Content = text;
            button.Height = 40;
            button.MinWidth = 40;
            button.Padding = new Thickness(16, 0, 16, 0);
            button.FontSize = 13;
            button.FontWeight = FontWeights.SemiBold;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.Cursor = Cursors.Hand;
            button.Style = CreateButtonStyle(tone);
            if (clickHandler != null) button.Click += clickHandler;
            return button;
        }

        private Style CreateButtonStyle(WpfButtonTone tone)
        {
            Color normalBackground = Colors.Transparent;
            Color hoverBackground = Color.FromRgb(241, 244, 248);
            Color pressedBackground = Color.FromRgb(231, 235, 241);
            Color foreground = WpfPalette.Ink;
            Color border = Colors.Transparent;

            if (tone == WpfButtonTone.Primary)
            {
                normalBackground = WpfPalette.Blue;
                hoverBackground = WpfPalette.BlueHover;
                pressedBackground = WpfPalette.BluePressed;
                foreground = Colors.White;
            }
            else if (tone == WpfButtonTone.Secondary)
            {
                normalBackground = Colors.White;
                hoverBackground = Color.FromRgb(243, 244, 246);
                pressedBackground = Color.FromRgb(234, 236, 240);
                foreground = WpfPalette.Ink;
                border = Color.FromRgb(215, 220, 227);
            }
            else if (tone == WpfButtonTone.Ghost)
            {
                normalBackground = Colors.Transparent;
                hoverBackground = WpfPalette.BluePale;
                pressedBackground = Color.FromRgb(221, 231, 252);
                foreground = WpfPalette.Blue;
            }
            else if (tone == WpfButtonTone.Danger)
            {
                normalBackground = Colors.White;
                hoverBackground = WpfPalette.RedPale;
                pressedBackground = Color.FromRgb(254, 228, 226);
                foreground = WpfPalette.Red;
                border = WpfPalette.RedLine;
            }
            else if (tone == WpfButtonTone.Navigation)
            {
                normalBackground = Colors.Transparent;
                hoverBackground = Color.FromRgb(241, 244, 248);
                pressedBackground = Color.FromRgb(232, 237, 244);
                foreground = WpfPalette.Muted;
            }
            else if (tone == WpfButtonTone.Window)
            {
                normalBackground = Colors.Transparent;
                hoverBackground = Color.FromRgb(235, 238, 243);
                pressedBackground = Color.FromRgb(224, 228, 235);
                foreground = WpfPalette.Muted;
            }

            Style style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.BackgroundProperty, WpfPalette.Brush(normalBackground)));
            style.Setters.Add(new Setter(Control.ForegroundProperty, WpfPalette.Brush(foreground)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, WpfPalette.Brush(border)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, border.A == 0 ? new Thickness(0) : new Thickness(1)));
            style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));

            FrameworkElementFactory chrome = new FrameworkElementFactory(typeof(Border), "buttonChrome");
            chrome.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
            chrome.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
            chrome.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
            chrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(tone == WpfButtonTone.Navigation ? 9 : 9));
            chrome.SetValue(Border.SnapsToDevicePixelsProperty, true);

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.MarginProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty, new Binding("HorizontalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.VerticalAlignmentProperty, new Binding("VerticalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
            chrome.AppendChild(presenter);

            ControlTemplate template = new ControlTemplate(typeof(Button));
            template.VisualTree = chrome;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, WpfPalette.Brush(hoverBackground), "buttonChrome"));
            template.Triggers.Add(hover);
            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, WpfPalette.Brush(pressedBackground), "buttonChrome"));
            template.Triggers.Add(pressed);
            Trigger focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focused.Setters.Add(new Setter(Border.BorderBrushProperty, WpfPalette.Brush(Color.FromRgb(147, 197, 253)), "buttonChrome"));
            focused.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "buttonChrome"));
            template.Triggers.Add(focused);
            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.48));
            template.Triggers.Add(disabled);
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private Brush CreatePageBackground(bool micaEnabled)
        {
            byte alpha = micaEnabled ? (byte)222 : (byte)255;
            LinearGradientBrush background = new LinearGradientBrush();
            background.StartPoint = new Point(0, 0);
            background.EndPoint = new Point(0, 1);
            background.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, WpfPalette.PageTop.R, WpfPalette.PageTop.G, WpfPalette.PageTop.B), 0));
            background.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, WpfPalette.PageBottom.R, WpfPalette.PageBottom.G, WpfPalette.PageBottom.B), 1));
            return background;
        }

        private void ShowPage(string key)
        {
            if (!pages.ContainsKey(key)) return;
            currentPage = key;
            foreach (KeyValuePair<string, UIElement> pair in pages)
                pair.Value.Visibility = pair.Key == key ? Visibility.Visible : Visibility.Collapsed;

            foreach (KeyValuePair<string, Button> pair in navigation)
            {
                bool selected = pair.Key == key;
                pair.Value.Background = WpfPalette.Brush(selected ? WpfPalette.BluePale : Colors.Transparent);
                pair.Value.Foreground = WpfPalette.Brush(selected ? WpfPalette.Blue : WpfPalette.Muted);
                pair.Value.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Medium;
            }

            if (key == "dashboard") pageTitle.Text = "控制台";
            else if (key == "index") pageTitle.Text = "文件索引";
            else if (key == "logs") pageTitle.Text = "运行日志";
            else pageTitle.Text = "设置";

            if (key == "logs") RefreshLogViews(true);
            if (key == "settings" && !settingsDirty) LoadSettingsIntoUi();
        }

        private async void OnStartClick(object sender, RoutedEventArgs e)
        {
            await ExecuteControllerTask(delegate { return controller.StartAsync(); }, "门户服务已启动", "启动门户失败");
        }

        private async void OnStopClick(object sender, RoutedEventArgs e)
        {
            await ExecuteControllerTask(delegate { return controller.StopAsync(false); }, "门户服务已停止", "停止门户失败");
        }

        private async void OnRestartClick(object sender, RoutedEventArgs e)
        {
            await ExecuteControllerTask(delegate { return controller.StopAsync(true); }, "门户服务已重新启动", "重新启动失败");
        }

        private void OnOpenClick(object sender, RoutedEventArgs e)
        {
            OpenPortal();
        }

        private async void OnRefreshIndexClick(object sender, RoutedEventArgs e)
        {
            await ExecuteControllerTask(delegate { return controller.RefreshIndexAsync(); }, "索引刷新完成", "刷新索引失败");
        }

        private async void OnSelectIndexSourceClick(object sender, RoutedEventArgs e)
        {
            await ChooseAndApplySourceAsync();
        }

        private async void OnResetIndexClick(object sender, RoutedEventArgs e)
        {
            MessageBoxResult answer = MessageBox.Show(this,
                "重置只会解除门户中的索引关联，不会删除或修改源目录中的任何文件。是否继续？",
                "重置文件索引", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                await controller.ResetIndexAsync();
                LoadSettingsIntoUi();
                RefreshAllUi();
                ShowToast("索引已重置");
            }
            catch (Exception exception)
            {
                RefreshAllUi();
                MessageBox.Show(this, exception.Message, "重置索引失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task ExecuteControllerTask(Func<Task> action, string successMessage, string errorTitle)
        {
            try
            {
                await action();
                RefreshAllUi();
                if (!String.IsNullOrWhiteSpace(successMessage)) ShowToast(successMessage);
            }
            catch (Exception exception)
            {
                RefreshAllUi();
                MessageBox.Show(this, exception.Message, errorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnOpenSourceClick(object sender, RoutedEventArgs e)
        {
            OpenFolder(controller.SourceRoot);
        }

        private void OnOpenProjectClick(object sender, RoutedEventArgs e)
        {
            OpenFolder(controller.ProjectRoot);
        }

        private void OnOpenLogClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!File.Exists(controller.LogPath)) File.WriteAllText(controller.LogPath, "");
                Process.Start(new ProcessStartInfo("notepad.exe", Quote(controller.LogPath)) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, "无法打开日志", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnCopyLogClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(String.IsNullOrEmpty(fullLogBox.Text) ? "暂无日志。" : fullLogBox.Text);
                ShowToast("日志已复制到剪贴板");
            }
            catch { }
        }

        private void OnClearLogClick(object sender, RoutedEventArgs e)
        {
            MessageBoxResult answer = MessageBox.Show(this, "仅清空管理器日志，不会影响门户或只读源目录。是否继续？", "清空日志", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            try
            {
                controller.ClearLog();
                RefreshLogViews(false);
                ShowToast("管理器日志已清空");
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, "无法清空日志", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void OnBrowseSourceClick(object sender, RoutedEventArgs e)
        {
            await ChooseAndApplySourceAsync();
        }

        private async Task ChooseAndApplySourceAsync()
        {
            using (System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "选择要以只读方式展示的文件夹";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(controller.SourceRoot)) dialog.SelectedPath = controller.SourceRoot;
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    try
                    {
                        await controller.SelectSourceAsync(dialog.SelectedPath);
                        LoadSettingsIntoUi();
                        RefreshAllUi();
                        ShowToast("目录已选择，前端索引已同步");
                    }
                    catch (Exception exception)
                    {
                        RefreshAllUi();
                        MessageBox.Show(this, exception.Message, "选择目录失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void OnSaveSettingsClick(object sender, RoutedEventArgs e)
        {
            int proposedPort;
            if (!Int32.TryParse(portInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out proposedPort) || proposedPort < 1024 || proposedPort > 65535)
            {
                ShowSettingsMessage("端口必须是 1024–65535 之间的整数。", true);
                portInput.Focus();
                return;
            }

            string error;
            bool saved = controller.TrySaveSettings(controller.SourceRoot, proposedPort, autoOpenToggle.IsChecked == true, autoStartToggle.IsChecked == true, out error);
            if (!saved)
            {
                ShowSettingsMessage(String.IsNullOrWhiteSpace(error) ? "设置未保存。" : error, true);
                return;
            }

            settingsDirty = false;
            saveSettingsButton.IsEnabled = false;
            ShowSettingsMessage("设置已保存。源目录继续保持只读。", false);
            ShowToast("设置已保存");
            RefreshAllUi();
        }

        private void OnSettingEdited(object sender, RoutedEventArgs e)
        {
            settingsDirty = true;
            if (saveSettingsButton != null) saveSettingsButton.IsEnabled = true;
            if (settingsMessage != null) ShowSettingsMessage("有未保存的更改", false);
        }

        private void ShowSettingsMessage(string message, bool error)
        {
            if (settingsMessage == null) return;
            settingsMessage.Text = message;
            settingsMessage.Foreground = WpfPalette.Brush(error ? WpfPalette.Red : WpfPalette.Muted);
        }

        private void LoadSettingsIntoUi()
        {
            if (sourceInput == null) return;
            sourceInput.Text = controller.HasSource ? controller.SourceRoot : "未选择目录";
            sourceInput.ToolTip = controller.HasSource ? controller.SourceRoot : null;
            portInput.Text = controller.Port.ToString(CultureInfo.InvariantCulture);
            autoOpenToggle.IsChecked = controller.AutoOpen;
            autoStartToggle.IsChecked = controller.AutoStart;
            settingsDirty = false;
            saveSettingsButton.IsEnabled = false;
            settingsMessage.Text = "";
        }

        private void OnPortPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            int ignored;
            e.Handled = !Int32.TryParse(e.Text, out ignored);
        }

        private void OnPortPaste(object sender, DataObjectPastingEventArgs e)
        {
            if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true))
            {
                e.CancelCommand();
                return;
            }
            string value = e.SourceDataObject.GetData(DataFormats.UnicodeText) as string;
            int ignored;
            if (!Int32.TryParse(value, out ignored)) e.CancelCommand();
        }

        private void OnControllerChanged(object sender, EventArgs e)
        {
            if (closing) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RefreshAllUi));
        }

        private void OnLogChanged(object sender, EventArgs e)
        {
            if (closing) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { RefreshLogViews(currentPage == "logs"); }));
        }

        private void RefreshAllUi()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RefreshAllUi));
                return;
            }

            string stateName = controller.State.ToString();
            Color stateColor = GetStateColor(stateName);
            string shortState = GetShortState(stateName);
            string heroTitle = GetHeroTitle(stateName);
            string description = String.IsNullOrWhiteSpace(controller.StateDescription) ? GetDefaultStateDescription(stateName) : controller.StateDescription;
            bool hasSource = controller.HasSource;
            string displaySource = hasSource ? controller.SourceRoot : "未选择目录";

            topSource.Text = displaySource;
            topSource.ToolTip = hasSource ? controller.SourceRoot : null;
            topState.Text = shortState;
            topState.Foreground = WpfPalette.Brush(stateColor);
            topStateDot.Fill = WpfPalette.Brush(stateColor);
            heroAccent.Background = WpfPalette.Brush(stateColor);
            heroStateDot.Fill = WpfPalette.Brush(stateColor);
            heroState.Text = heroTitle;
            heroDescription.Text = description;
            heroAddress.Text = controller.PortalUrl;
            heroAddress.ToolTip = controller.PortalUrl;

            bool running = stateName == "Running" || stateName == "External";
            bool stopped = stateName == "Stopped" || stateName == "Error";
            bool ownedRunning = controller.OwnedPortal && (running || stateName == "Starting" || stateName == "Stopping");
            startButton.IsEnabled = stopped && !controller.IsBusy;
            openButton.IsEnabled = running && !controller.IsBusy;
            restartButton.IsEnabled = controller.OwnedPortal && stateName == "Running" && !controller.IsBusy;
            stopButton.IsEnabled = ownedRunning && !controller.IsBusy;
            indexSelectButton.IsEnabled = !controller.IsIndexBusy && !controller.IsBusy;
            indexRefreshButton.IsEnabled = hasSource && !controller.IsIndexBusy && !controller.IsBusy;
            indexOpenSourceButton.IsEnabled = hasSource && !controller.IsBusy;
            indexResetButton.IsEnabled = hasSource && !controller.IsIndexBusy && !controller.IsBusy;
            dashboardRefreshIndexButton.IsEnabled = hasSource && !controller.IsIndexBusy && !controller.IsBusy;
            dashboardOpenSourceButton.IsEnabled = hasSource && !controller.IsBusy;
            indexProgress.Visibility = controller.IsIndexBusy ? Visibility.Visible : Visibility.Collapsed;

            if (controller.Summary != null)
            {
                long technical = Math.Max(0, controller.Summary.Files - controller.Summary.CoreFiles);
                statFiles.Text = hasSource ? FormatNumber(controller.Summary.Files) : "—";
                statFolders.Text = hasSource ? FormatNumber(controller.Summary.Folders) : "—";
                statBytes.Text = hasSource ? FormatBytes(controller.Summary.Bytes) : "—";
                statIndexed.Text = hasSource ? FormatShortTime(controller.Summary.GeneratedAt) : "—";
                indexFiles.Text = hasSource ? FormatNumber(controller.Summary.Files) : "—";
                indexCore.Text = hasSource ? FormatNumber(controller.Summary.CoreFiles) : "—";
                indexFolders.Text = hasSource ? FormatNumber(controller.Summary.Folders) : "—";
                indexTechnical.Text = hasSource ? FormatNumber(technical) : "—";
                indexGenerated.Text = hasSource && controller.Summary.GeneratedAt != DateTime.MinValue ? controller.Summary.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss") : "—";
                indexErrors.Text = hasSource ? FormatNumber(controller.Summary.Errors) : "—";
            }

            dashboardSource.Text = displaySource;
            dashboardSource.ToolTip = hasSource ? controller.SourceRoot : null;
            indexSource.Text = displaySource;
            indexSource.ToolTip = hasSource ? controller.SourceRoot : null;
            if (controller.IsIndexBusy)
            {
                dashboardIndexStatus.Text = "正在以只读方式扫描并生成展示索引…";
                indexState.Text = "正在刷新索引…";
                indexState.Foreground = WpfPalette.Brush(WpfPalette.Blue);
            }
            else if (!hasSource)
            {
                dashboardIndexStatus.Text = "尚未选择目录。请在“文件索引”页面选择一个只读源目录。";
                indexState.Text = "未选择索引目录";
                indexState.Foreground = WpfPalette.Brush(WpfPalette.Weak);
            }
            else
            {
                long errorCount = controller.Summary == null ? 0 : controller.Summary.Errors;
                dashboardIndexStatus.Text = errorCount > 0 ? "索引完成，但有 " + FormatNumber(errorCount) + " 个项目暂时无法读取。" : "索引已就绪，源目录保持只读。";
                indexState.Text = errorCount > 0 ? "索引完成，存在读取警告" : "索引已就绪";
                indexState.Foreground = WpfPalette.Brush(errorCount > 0 ? WpfPalette.Amber : WpfPalette.Green);
            }

            if (settingsNode != null)
            {
                settingsNode.Text = "Node.js：" + controller.NodeDisplay;
                settingsProjectPath.Text = controller.ProjectRoot;
                settingsProjectPath.ToolTip = controller.ProjectRoot;
                bool lockRuntimeSettings = running || stateName == "Starting" || stateName == "Stopping" || controller.IsBusy || controller.IsIndexBusy;
                sourceInput.IsEnabled = true;
                settingsBrowseButton.IsEnabled = !controller.IsBusy && !controller.IsIndexBusy;
                portInput.IsEnabled = !lockRuntimeSettings;
                if (!settingsDirty && lockRuntimeSettings)
                    ShowSettingsMessage("目录可随时同步；修改端口前请先停止门户服务。", false);
            }

            UpdateUptime();
            UpdateTrayState(stateName);
        }

        private void RefreshLogViews(bool scrollToEnd)
        {
            string text;
            try { text = controller.ReadLogTail(96000); }
            catch { text = "日志暂不可读。"; }
            if (String.IsNullOrWhiteSpace(text)) text = "暂无日志。";

            if (fullLogBox != null && fullLogBox.Text != text)
            {
                fullLogBox.Text = text;
                if (scrollToEnd) fullLogBox.ScrollToEnd();
            }

            if (dashboardLogBox != null)
            {
                string[] lines = text.Replace("\r\n", "\n").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int first = Math.Max(0, lines.Length - 7);
                string recent = first < lines.Length ? String.Join(Environment.NewLine, lines, first, lines.Length - first) : "暂无日志。";
                if (dashboardLogBox.Text != recent)
                {
                    dashboardLogBox.Text = recent;
                    dashboardLogBox.ScrollToEnd();
                }
            }
        }

        private Color GetStateColor(string state)
        {
            if (state == "Running") return WpfPalette.Green;
            if (state == "Starting") return WpfPalette.Blue;
            if (state == "Stopping") return WpfPalette.Amber;
            if (state == "External") return WpfPalette.Blue;
            if (state == "Occupied" || state == "Error") return WpfPalette.Red;
            return WpfPalette.Weak;
        }

        private string GetShortState(string state)
        {
            if (state == "Running") return "运行中";
            if (state == "Starting") return "正在启动";
            if (state == "Stopping") return "正在停止";
            if (state == "External") return "外部服务";
            if (state == "Occupied") return "端口被占用";
            if (state == "Error") return "发生错误";
            return "已停止";
        }

        private string GetHeroTitle(string state)
        {
            if (state == "Running") return "门户已准备就绪";
            if (state == "Starting") return "正在启动门户";
            if (state == "Stopping") return "正在停止门户";
            if (state == "External") return "检测到已运行的门户";
            if (state == "Occupied") return "服务端口被占用";
            if (state == "Error") return "门户服务发生错误";
            return "门户服务已停止";
        }

        private string GetDefaultStateDescription(string state)
        {
            if (state == "Running") return "可以在浏览器中查看只读文件门户";
            if (state == "Starting") return "正在检查运行环境并启动本地服务";
            if (state == "Stopping") return "正在安全关闭本地门户进程";
            if (state == "External") return "当前端口已有可访问的门户服务";
            if (state == "Occupied") return "请停止占用端口的程序，或在设置中更换端口";
            if (state == "Error") return "请查看运行日志了解详细原因";
            return "启动服务后即可在浏览器中查看文件门户";
        }

        private void UpdateUptime()
        {
            string stateName = controller.State.ToString();
            if ((stateName == "Running" || stateName == "External") && controller.PortalStartedAt != DateTime.MinValue)
            {
                TimeSpan elapsed = DateTime.Now - controller.PortalStartedAt;
                if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
                heroUptime.Text = "已运行 " + ((int)elapsed.TotalHours).ToString("00") + ":" + elapsed.Minutes.ToString("00") + ":" + elapsed.Seconds.ToString("00");
            }
            else
            {
                heroUptime.Text = "未运行";
            }
        }

        private string FormatNumber(long value)
        {
            return value.ToString("N0", CultureInfo.GetCultureInfo("zh-CN"));
        }

        private string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }
            return size.ToString(unit >= 2 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + units[unit];
        }

        private string FormatShortTime(DateTime value)
        {
            if (value == DateTime.MinValue) return "—";
            if (value.Date == DateTime.Today) return "今天 " + value.ToString("HH:mm");
            return value.ToString("MM-dd HH:mm");
        }

        private void ShowToast(string message)
        {
            if (closing) return;
            toastText.Text = message;
            toastBorder.Visibility = Visibility.Visible;
            toastTimer.Stop();
            toastTimer.Start();
        }

        private void OpenPortal()
        {
            try
            {
                Process.Start(new ProcessStartInfo(controller.PortalUrl) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, "无法打开门户", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OpenFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
                Process.Start(new ProcessStartInfo("explorer.exe", Quote(path)) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, "无法打开目录", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }

        private void BuildTrayIcon()
        {
            trayIcon = new System.Windows.Forms.NotifyIcon();
            trayIcon.Text = "FILE 门户管理器";
            trayIcon.Visible = true;
            try
            {
                string executable = Assembly.GetEntryAssembly().Location;
                trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(executable);
            }
            catch
            {
                trayIcon.Icon = System.Drawing.SystemIcons.Application;
            }

            System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular);
            System.Windows.Forms.ToolStripMenuItem showItem = new System.Windows.Forms.ToolStripMenuItem("显示管理器");
            showItem.Click += delegate { Dispatcher.BeginInvoke(new Action(RestoreWindow)); };
            menu.Items.Add(showItem);
            System.Windows.Forms.ToolStripMenuItem openItem = new System.Windows.Forms.ToolStripMenuItem("打开门户");
            openItem.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenPortal)); };
            menu.Items.Add(openItem);
            trayStartItem = new System.Windows.Forms.ToolStripMenuItem("启动服务");
            trayStartItem.Click += delegate { Dispatcher.BeginInvoke(new Action(StartFromTray)); };
            menu.Items.Add(trayStartItem);
            trayStopItem = new System.Windows.Forms.ToolStripMenuItem("停止服务");
            trayStopItem.Click += delegate { Dispatcher.BeginInvoke(new Action(StopFromTray)); };
            menu.Items.Add(trayStopItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            System.Windows.Forms.ToolStripMenuItem exitItem = new System.Windows.Forms.ToolStripMenuItem("退出");
            exitItem.Click += delegate { Dispatcher.BeginInvoke(new Action(delegate { Close(); })); };
            menu.Items.Add(exitItem);
            trayIcon.ContextMenuStrip = menu;
            trayIcon.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(RestoreWindow)); };
        }

        private async void StartFromTray()
        {
            await ExecuteControllerTask(delegate { return controller.StartAsync(); }, "门户服务已启动", "启动门户失败");
        }

        private async void StopFromTray()
        {
            await ExecuteControllerTask(delegate { return controller.StopAsync(false); }, "门户服务已停止", "停止门户失败");
        }

        private void UpdateTrayState(string stateName)
        {
            if (trayStartItem == null || trayStopItem == null) return;
            bool running = stateName == "Running" || stateName == "External";
            trayStartItem.Enabled = !running && !controller.IsBusy;
            trayStopItem.Enabled = controller.OwnedPortal && running && !controller.IsBusy;
            trayIcon.Text = running ? "FILE 门户管理器 - 服务运行中" : "FILE 门户管理器 - 服务已停止";
        }

        private void RestoreWindow()
        {
            if (closing) return;
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateWorkspaceBounds();
            ApplyAdaptiveLayout();
            RefreshLogViews(false);
            CheckHealthSafely();
            if (controller.AutoStart && controller.State.ToString() == "Stopped") StartFromTray();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            bool mica = TryEnableMica();
            rootGrid.Background = CreatePageBackground(mica);
            UpdateWorkspaceBounds();
        }

        private bool TryEnableMica()
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return false;
                int dark = 0;
                DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
                int corner = DwmWindowCornerRound;
                DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corner, sizeof(int));
                int backdrop = DwmBackdropMica;
                return DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int)) == 0;
            }
            catch
            {
                return false;
            }
        }

        private void UpdateWorkspaceBounds()
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return;
                IntPtr monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
                MonitorInfo info = new MonitorInfo();
                info.Size = Marshal.SizeOf(typeof(MonitorInfo));
                if (!GetMonitorInfo(monitor, ref info)) return;
                HwndSource source = HwndSource.FromHwnd(handle);
                if (source == null || source.CompositionTarget == null) return;

                Matrix transform = source.CompositionTarget.TransformFromDevice;
                Point topLeft = transform.Transform(new Point(info.Work.Left, info.Work.Top));
                Point bottomRight = transform.Transform(new Point(info.Work.Right, info.Work.Bottom));
                double workWidth = Math.Max(480, bottomRight.X - topLeft.X);
                double workHeight = Math.Max(360, bottomRight.Y - topLeft.Y);

                MaxWidth = workWidth;
                MaxHeight = workHeight;
                MinWidth = Math.Min(960, workWidth);
                MinHeight = Math.Min(640, workHeight);
                if (WindowState == WindowState.Normal)
                {
                    if (ActualWidth > workWidth) Width = workWidth;
                    if (ActualHeight > workHeight) Height = workHeight;
                }
            }
            catch { }
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyAdaptiveLayout();
            if (e.HeightChanged || e.WidthChanged) UpdateWorkspaceBounds();
        }

        private void ApplyAdaptiveLayout()
        {
            if (pageHost == null) return;
            double available = pageHost.ActualWidth;
            if (available <= 0) return;
            bool narrow = available < 780;

            dashboardMetrics.Columns = narrow ? 2 : 4;
            UIElement heroStatusPanel = dashboardHeroLayout.Children.Count > 0 ? dashboardHeroLayout.Children[0] : null;
            UIElement heroActionPanel = dashboardHeroLayout.Children.Count > 1 ? dashboardHeroLayout.Children[1] : null;
            if (heroStatusPanel != null && heroActionPanel != null)
            {
                dashboardHeroLayout.ColumnDefinitions.Clear();
                dashboardHeroLayout.RowDefinitions.Clear();
                if (narrow)
                {
                    dashboardHeroLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    dashboardHeroLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    dashboardHeroLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Grid.SetColumn(heroStatusPanel, 0);
                    Grid.SetRow(heroStatusPanel, 0);
                    Grid.SetColumn(heroActionPanel, 0);
                    Grid.SetRow(heroActionPanel, 1);
                    FrameworkElement actionElement = heroActionPanel as FrameworkElement;
                    if (actionElement != null)
                    {
                        actionElement.Margin = new Thickness(0, 18, 0, 0);
                        actionElement.HorizontalAlignment = HorizontalAlignment.Left;
                    }
                }
                else
                {
                    dashboardHeroLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    dashboardHeroLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    dashboardHeroLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Grid.SetColumn(heroStatusPanel, 0);
                    Grid.SetRow(heroStatusPanel, 0);
                    Grid.SetColumn(heroActionPanel, 1);
                    Grid.SetRow(heroActionPanel, 0);
                    FrameworkElement actionElement = heroActionPanel as FrameworkElement;
                    if (actionElement != null)
                    {
                        actionElement.Margin = new Thickness(24, 0, 0, 0);
                        actionElement.HorizontalAlignment = HorizontalAlignment.Right;
                    }
                }
            }

            dashboardLowerGrid.ColumnDefinitions.Clear();
            dashboardLowerGrid.RowDefinitions.Clear();
            if (narrow)
            {
                dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                dashboardLowerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                dashboardLowerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(dashboardIndexCard, 0);
                Grid.SetRow(dashboardIndexCard, 0);
                Grid.SetColumn(dashboardLogCard, 0);
                Grid.SetRow(dashboardLogCard, 1);
                dashboardLogCard.Margin = new Thickness(0, 16, 0, 0);
            }
            else
            {
                dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44, GridUnitType.Star) });
                dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                dashboardLowerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56, GridUnitType.Star) });
                dashboardLowerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(dashboardIndexCard, 0);
                Grid.SetRow(dashboardIndexCard, 0);
                Grid.SetColumn(dashboardLogCard, 2);
                Grid.SetRow(dashboardLogCard, 0);
                dashboardLogCard.Margin = new Thickness(0);
            }

            bool stackSettings = available < 850;
            settingsColumns.ColumnDefinitions.Clear();
            settingsColumns.RowDefinitions.Clear();
            if (stackSettings)
            {
                settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
                settingsColumns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                settingsColumns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(settingsMainCard, 0);
                Grid.SetRow(settingsMainCard, 0);
                Grid.SetColumn(settingsSideStack, 0);
                Grid.SetRow(settingsSideStack, 1);
                settingsSideStack.Margin = new Thickness(0, 16, 0, 0);
            }
            else
            {
                settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64, GridUnitType.Star), MinWidth = 520 });
                settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                settingsColumns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36, GridUnitType.Star), MinWidth = 286 });
                settingsColumns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetColumn(settingsMainCard, 0);
                Grid.SetRow(settingsMainCard, 0);
                Grid.SetColumn(settingsSideStack, 2);
                Grid.SetRow(settingsSideStack, 0);
                settingsSideStack.Margin = new Thickness(0);
            }

            topSource.Visibility = ActualWidth < 1040 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                return;
            }
            try { DragMove(); } catch { }
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (WindowState != WindowState.Minimized) return;
            Hide();
            try
            {
                trayIcon.ShowBalloonTip(1200, "FILE 门户管理器", "管理器已最小化到系统托盘。", System.Windows.Forms.ToolTipIcon.Info);
            }
            catch { }
        }

        private async void OnUiTimerTick(object sender, EventArgs e)
        {
            if (closing) return;
            UpdateUptime();
            healthTick++;
            if (healthTick < 3 || healthCheckRunning) return;
            healthTick = 0;
            healthCheckRunning = true;
            try { await controller.CheckHealthAsync(); }
            catch { }
            finally { healthCheckRunning = false; }
        }

        private async void CheckHealthSafely()
        {
            if (healthCheckRunning || closing) return;
            healthCheckRunning = true;
            try { await controller.CheckHealthAsync(); }
            catch { }
            finally { healthCheckRunning = false; }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            if (e.Key == Key.O)
            {
                OpenPortal();
                e.Handled = true;
            }
            else if (e.Key == Key.R)
            {
                OnRefreshIndexClick(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.OemComma)
            {
                ShowPage("settings");
                e.Handled = true;
            }
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            if (closing) return;
            closing = true;
            uiTimer.Stop();
            toastTimer.Stop();
            controller.Changed -= OnControllerChanged;
            controller.LogChanged -= OnLogChanged;

            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }

            try { controller.Shutdown(); } catch { }
            try { controller.Dispose(); } catch { }
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            try { application.Shutdown(); } catch { }
        }
    }
}
