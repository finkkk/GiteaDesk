using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace GiteaDesk
{
    public class MainWindow : Window
    {
        private readonly string _appDir;
        private readonly string _selfExePath;
        private readonly bool _isAutoStart;
        private readonly AppSettings _settings;
        private readonly GiteaManager _manager;
        private readonly GiteaInstaller _installer;
        private GiteaConfigInfo _config;

        private readonly DispatcherTimer _timer;
        private readonly List<double> _cpuHistory = new List<double>();
        private readonly List<double> _memHistory = new List<double>();
        private const int MaxHistoryPoints = 48;

        private bool _isBusy = false;
        private bool _isInstalling = false;
        private bool _isExiting = false;
        private bool _balloonShownOnce = false;
        private bool _suppressSettingEvents = false;
        private bool _lastRunningState = false;
        private bool _forceTrayVisibleOnError = false;
        private bool? _uiShowingInstalled = null;
        private int _configReloadTick = 0;
        private GiteaStatusSnapshot _lastSnapshot = new GiteaStatusSnapshot();

        // Tray resources
        private WinForms.NotifyIcon _notifyIcon;
        private WinForms.ToolStripMenuItem _menuOpenConsole;
        private WinForms.ToolStripMenuItem _menuOpenWeb;
        private WinForms.ToolStripMenuItem _menuSwitchMode;
        private WinForms.ToolStripMenuItem _menuStopService;
        private WinForms.ToolStripMenuItem _menuExitAndStop;
        private Drawing.Icon _icoRunning;
        private Drawing.Icon _icoStarting;
        private Drawing.Icon _icoStopped;
        private TrayIconState _currentTrayState = TrayIconState.Stopped;

        // Header controls
        private Border _versionChip;
        private TextBlock _versionChipText;
        private TextBlock _subtitleText;
        private Border _statusPill;
        private Ellipse _statusDot;
        private TextBlock _statusPillText;

        // Install view (shown ONLY when Gitea is NOT installed)
        private Border _installCard;
        private TextBlock _installTitle;
        private TextBlock _installDesc;
        private Button _btnInstallGitea;
        private StackPanel _installProgressPanel;
        private TextBlock _installStageText;
        private TextBlock _installPercentText;
        private Border _installBarTrack;
        private Border _installBarFill;
        private TranslateTransform _installBarSlide;
        private bool _installBarIndeterminateActive = false;
        private TextBlock _installStatsText;
        private Button _btnCancelInstall;
        private Border _installErrorBanner;
        private TextBlock _installErrorText;
        private Button _btnRefreshDetect;

        // Installed Gitea cards (ALL collapsed when NOT installed)
        private Border _statusCard;
        private Border _perfCard;
        private Border _ctrlCard;
        private Border _settingsCard;

        // Status card controls
        private TextBlock _valUrl;
        private TextBlock _valPid;
        private TextBlock _valUptime;
        private TextBlock _valMode;
        private Border _uninitBanner;
        private TextBlock _uninitBannerText;
        private Border _warningBanner;
        private TextBlock _warningText;

        // Performance card controls
        private TextBlock _cpuValueText;
        private Border _cpuBarTrack;
        private Border _cpuBarFill;
        private Canvas _cpuChartCanvas;
        private TextBlock _memValueText;
        private Border _memBarTrack;
        private Border _memBarFill;
        private Canvas _memChartCanvas;
        private TextBlock _chipPrivateMem;
        private TextBlock _chipThreads;
        private TextBlock _chipHandles;

        // Control card controls
        private Button _btnBackground;
        private Button _btnForeground;
        private Button _btnStop;
        private Button _btnOpenWeb;
        private Button _btnRestart;
        private Button _btnOpenDir;

        // Settings card controls
        private CheckBox _chkBootAutoStart;
        private CheckBox _chkAppAutoStart;
        private TextBlock _footerNotice;

        // Palette (WinUI 3 + Gitea Leaf Green)
        private static readonly Color ColBg = Color.FromRgb(242, 244, 248);
        private static readonly Color ColCard = Color.FromRgb(255, 255, 255);
        private static readonly Color ColTile = Color.FromRgb(247, 249, 252);
        private static readonly Color ColTileBorder = Color.FromRgb(233, 238, 244);
        private static readonly Color ColBorder = Color.FromRgb(220, 226, 234);

        private static readonly Color ColTextPrimary = Color.FromRgb(15, 23, 42);
        private static readonly Color ColTextSecondary = Color.FromRgb(71, 85, 105);
        private static readonly Color ColTextMuted = Color.FromRgb(100, 116, 139);

        private static readonly Color ColGreen = Color.FromRgb(94, 154, 38);
        private static readonly Color ColGreenHover = Color.FromRgb(77, 128, 30);
        private static readonly Color ColGreenSoft = Color.FromRgb(238, 247, 229);
        private static readonly Color ColGreenSoftHover = Color.FromRgb(224, 240, 209);
        private static readonly Color ColGreenBorder = Color.FromRgb(193, 224, 165);

        private static readonly Color ColBlue = Color.FromRgb(2, 132, 199);
        private static readonly Color ColAmber = Color.FromRgb(217, 119, 6);
        private static readonly Color ColAmberText = Color.FromRgb(146, 64, 14);
        private static readonly Color ColAmberSoft = Color.FromRgb(254, 249, 231);
        private static readonly Color ColAmberBorder = Color.FromRgb(250, 224, 138);

        private static readonly Color ColRed = Color.FromRgb(220, 38, 38);
        private static readonly Color ColRedSoft = Color.FromRgb(254, 242, 242);
        private static readonly Color ColRedHover = Color.FromRgb(254, 226, 226);
        private static readonly Color ColRedBorder = Color.FromRgb(254, 202, 202);

        private static readonly Color ColSegmentBg = Color.FromRgb(241, 245, 249);
        private static readonly Color ColGraySoft = Color.FromRgb(241, 245, 249);
        private static readonly Color ColGrayDot = Color.FromRgb(148, 163, 184);

        // Minimalist crisp vector icon paths (16x16 coordinate space)
        private const string IconPulse = "M1,8 L4.5,8 L6.5,2.5 L9.5,13.5 L11.5,8 L15,8";
        private const string IconChart = "M2,13 L14,13 M4,13 L4,9 M8,13 L8,5 M12,13 L12,3";
        private const string IconSliders = "M2,5 L14,5 M2,11 L14,11 M6,3 L6,7 M10,9 L10,13";
        private const string IconGear = "M8,5.5 A2.5,2.5 0 1 1 7.99,5.5 M8,1.5 L8,3.2 M8,12.8 L8,14.5 M1.5,8 L3.2,8 M12.8,8 L14.5,8 M3.4,3.4 L4.6,4.6 M11.4,11.4 L12.6,12.6 M12.6,3.4 L11.4,4.6 M4.6,11.4 L3.4,12.6";
        private const string IconExternal = "M7,3 L3,3 L3,13 L13,13 L13,9 M9,3 L13,3 L13,7 M7,9 L13,3";
        private const string IconFolder = "M2,4 L6,4 L7.5,5.5 L14,5.5 L14,12.5 L2,12.5 Z";
        private const string IconRefresh = "M13,8 A5,5 0 1 1 11.4,4.3 M13,2 L13,5.2 L9.8,5.2";
        private const string IconDownload = "M8,2 L8,10.5 M4.5,7 L8,10.5 L11.5,7 M2.5,13 L13.5,13";
        private const string IconStop = "M4.5,4.5 L11.5,4.5 L11.5,11.5 L4.5,11.5 Z";

        public MainWindow(string appDir, string selfExePath, bool isAutoStart)
        {
            _appDir = appDir;
            _selfExePath = selfExePath;
            _isAutoStart = isAutoStart;
            _settings = AppSettings.Load(_appDir);
            _config = GiteaConfigInfo.Load(_appDir);
            _manager = new GiteaManager(_appDir, _selfExePath);
            _installer = new GiteaInstaller();

            InitWindowProperties();
            InitTrayIcon();
            BuildUi();
            SyncSettingsControls();

            this.Closing += MainWindow_Closing;
            this.SourceInitialized += MainWindow_SourceInitialized;
            this.Loaded += MainWindow_Loaded;

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += Timer_Tick;
        }

        private void InitWindowProperties()
        {
            Title = "GiteaDesk";
            Width = 526;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(ColBg);
            FontFamily = new FontFamily("Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            try
            {
                int smallSz = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
                this.Icon = CreateBitmapSourceFromLogo(smallSz, TrayIconState.Running);
            }
            catch { }
        }

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int preference = 2; // DWMWCP_ROUND on Windows 11
                DwmSetWindowAttribute(hwnd, 33, ref preference, sizeof(int));
            }
            catch { }
        }

        private void InitTrayIcon()
        {
            int traySize = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
            _icoRunning = IconHelper.CreateIcon(traySize, TrayIconState.Running);
            _icoStarting = IconHelper.CreateIcon(traySize, TrayIconState.Starting);
            _icoStopped = IconHelper.CreateIcon(traySize, TrayIconState.Stopped);

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Font = new Drawing.Font("Microsoft YaHei UI", 9f, Drawing.FontStyle.Regular);
            menu.RenderMode = WinForms.ToolStripRenderMode.System;

            _menuOpenConsole = new WinForms.ToolStripMenuItem("打开 GiteaDesk");
            _menuOpenConsole.Font = new Drawing.Font(menu.Font, Drawing.FontStyle.Bold);
            _menuOpenConsole.Click += delegate { ShowMainWindow(); };

            _menuOpenWeb = new WinForms.ToolStripMenuItem("打开 Gitea 首页");
            _menuOpenWeb.Click += delegate { OpenHomePage(); };

            _menuSwitchMode = new WinForms.ToolStripMenuItem("切换为前台运行");
            _menuSwitchMode.Click += delegate { OnTraySwitchMode(); };

            _menuStopService = new WinForms.ToolStripMenuItem("停止 Gitea 服务");
            _menuStopService.Click += delegate { StopGiteaAsync(false); };

            _menuExitAndStop = new WinForms.ToolStripMenuItem("退出（停止 Gitea 服务）");
            _menuExitAndStop.Click += delegate { ExitAndStopService(); };

            menu.Items.Add(_menuOpenConsole);
            menu.Items.Add(_menuOpenWeb);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(_menuSwitchMode);
            menu.Items.Add(_menuStopService);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(_menuExitAndStop);

            _notifyIcon = new WinForms.NotifyIcon();
            _notifyIcon.Icon = _icoRunning;
            _notifyIcon.Text = "GiteaDesk";
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.Visible = false;
            _notifyIcon.MouseClick += NotifyIcon_MouseClick;
        }

        private void NotifyIcon_MouseClick(object sender, WinForms.MouseEventArgs e)
        {
            if (e.Button == WinForms.MouseButtons.Left)
            {
                ShowMainWindow();
            }
        }

        private void BuildUi()
        {
            StackPanel root = new StackPanel();
            root.Margin = new Thickness(16, 13, 16, 11);

            root.Children.Add(BuildHeader());

            _installCard = BuildInstallCard();
            root.Children.Add(_installCard);

            _statusCard = BuildStatusCard();
            root.Children.Add(_statusCard);

            _perfCard = BuildPerformanceCard();
            root.Children.Add(_perfCard);

            _ctrlCard = BuildControlCard();
            root.Children.Add(_ctrlCard);

            _settingsCard = BuildSettingsCard();
            root.Children.Add(_settingsCard);

            _footerNotice = new TextBlock();
            _footerNotice.FontSize = 11;
            _footerNotice.Foreground = new SolidColorBrush(ColTextMuted);
            _footerNotice.HorizontalAlignment = HorizontalAlignment.Center;
            _footerNotice.Margin = new Thickness(0, 2, 0, 0);
            root.Children.Add(_footerNotice);

            this.Content = root;
        }

        private UIElement BuildHeader()
        {
            Grid header = new Grid();
            header.Margin = new Thickness(2, 0, 2, 14);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Image logoImg = new Image();
            logoImg.Width = 44;
            logoImg.Height = 44;
            logoImg.Margin = new Thickness(0, 0, 12, 0);
            logoImg.VerticalAlignment = VerticalAlignment.Center;
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            try { logoImg.Source = CreateBitmapSourceFromLogo(128, TrayIconState.Running); } catch { }
            Grid.SetColumn(logoImg, 0);
            header.Children.Add(logoImg);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };

            TextBlock titleText = new TextBlock
            {
                Text = "GiteaDesk",
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(titleText);

            _versionChip = new Border
            {
                Background = new SolidColorBrush(ColGreenSoft),
                BorderBrush = new SolidColorBrush(ColGreenBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _versionChipText = new TextBlock
            {
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColGreenHover)
            };
            _versionChip.Child = _versionChipText;
            titleRow.Children.Add(_versionChip);
            titleStack.Children.Add(titleRow);

            _subtitleText = new TextBlock
            {
                Text = _appDir,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 12, 0)
            };
            titleStack.Children.Add(_subtitleText);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            _statusPill = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(11, 5, 11, 5),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel pillContent = new StackPanel { Orientation = Orientation.Horizontal };
            _statusDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _statusPillText = new TextBlock { FontSize = 12, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            pillContent.Children.Add(_statusDot);
            pillContent.Children.Add(_statusPillText);
            _statusPill.Child = pillContent;
            Grid.SetColumn(_statusPill, 2);
            header.Children.Add(_statusPill);

            return header;
        }

        private Border BuildInstallCard()
        {
            StackPanel body = new StackPanel();
            body.HorizontalAlignment = HorizontalAlignment.Stretch;
            body.Margin = new Thickness(8, 18, 8, 12);

            // Large hero logo with soft green halo
            Border halo = new Border
            {
                Width = 84,
                Height = 84,
                CornerRadius = new CornerRadius(42),
                Background = new SolidColorBrush(ColGreenSoft),
                BorderBrush = new SolidColorBrush(ColGreenBorder),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            };
            Image heroImg = new Image
            {
                Width = 56,
                Height = 56,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(heroImg, BitmapScalingMode.HighQuality);
            try { heroImg.Source = CreateBitmapSourceFromLogo(160, TrayIconState.Running); } catch { }
            halo.Child = heroImg;
            body.Children.Add(halo);

            _installTitle = new TextBlock
            {
                Text = "当前目录未检测到 Gitea",
                FontSize = 18.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            body.Children.Add(_installTitle);

            _installDesc = new TextBlock
            {
                Text = "可一键从 Gitea 官网下载最新 Windows 版本，完成后将自动后台启动并打开浏览器初始化设置页。",
                FontSize = 12.5,
                LineHeight = 20,
                Foreground = new SolidColorBrush(ColTextSecondary),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                MaxWidth = 390,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 14)
            };
            body.Children.Add(_installDesc);

            // Target directory pill (truncates long paths cleanly with ellipsis)
            Border dirChip = new Border
            {
                Background = new SolidColorBrush(ColTile),
                BorderBrush = new SolidColorBrush(ColTileBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                MaxWidth = 420,
                Margin = new Thickness(0, 0, 0, 18),
                ToolTip = _appDir
            };
            Grid dirChipInner = new Grid();
            dirChipInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dirChipInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            UIElement folderIco = CreateVectorIcon(IconFolder, ColTextMuted, 13, 1.4);
            ((FrameworkElement)folderIco).Margin = new Thickness(0, 0, 7, 0);
            Grid.SetColumn(folderIco, 0);
            dirChipInner.Children.Add(folderIco);
            TextBlock dirChipText = new TextBlock
            {
                Text = "安装目录：" + _appDir,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextSecondary),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(dirChipText, 1);
            dirChipInner.Children.Add(dirChipText);
            dirChip.Child = dirChipInner;
            body.Children.Add(dirChip);

            // Primary Install Button
            _btnInstallGitea = CreateIconButton("一键下载安装 Gitea（官方最新版）", IconDownload,
                ColGreen, Colors.White, ColGreen, ColGreenHover, 42, 13.5, FontWeights.SemiBold);
            _btnInstallGitea.HorizontalAlignment = HorizontalAlignment.Stretch;
            _btnInstallGitea.Margin = new Thickness(18, 0, 18, 0);
            _btnInstallGitea.Click += delegate { StartOneClickInstall(); };
            body.Children.Add(_btnInstallGitea);

            // Progress panel (hidden until clicked)
            _installProgressPanel = new StackPanel
            {
                Margin = new Thickness(18, 16, 18, 0),
                Visibility = Visibility.Collapsed
            };

            Grid stageRow = new Grid();
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installStageText = new TextBlock
            {
                Text = "正在获取最新版本信息...",
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColTextPrimary)
            };
            Grid.SetColumn(_installStageText, 0);
            stageRow.Children.Add(_installStageText);

            _installPercentText = new TextBlock
            {
                Text = "",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColGreenHover)
            };
            Grid.SetColumn(_installPercentText, 1);
            stageRow.Children.Add(_installPercentText);
            _installProgressPanel.Children.Add(stageRow);

            // Sleek rounded install progress bar
            _installBarTrack = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                Margin = new Thickness(0, 8, 0, 7),
                ClipToBounds = true
            };
            _installBarSlide = new TranslateTransform(0, 0);
            _installBarFill = new Border
            {
                Height = 7,
                Width = 0,
                CornerRadius = new CornerRadius(3.5),
                Background = new SolidColorBrush(ColGreen),
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = _installBarSlide
            };
            _installBarTrack.Child = _installBarFill;
            _installProgressPanel.Children.Add(_installBarTrack);

            Grid statsRow = new Grid();
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installStatsText = new TextBlock
            {
                Text = "正在连接 dl.gitea.com ...",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_installStatsText, 0);
            statsRow.Children.Add(_installStatsText);

            _btnCancelInstall = CreateStyledButton("取消下载", Colors.White, ColRed, ColRedBorder, ColRedSoft, 26);
            _btnCancelInstall.FontSize = 11.5;
            _btnCancelInstall.Padding = new Thickness(2, 0, 2, 0);
            _btnCancelInstall.Click += delegate { CancelOneClickInstall(); };
            Grid.SetColumn(_btnCancelInstall, 1);
            statsRow.Children.Add(_btnCancelInstall);

            _installProgressPanel.Children.Add(statsRow);
            body.Children.Add(_installProgressPanel);

            // Error banner (hidden unless install failed)
            _installErrorBanner = new Border
            {
                Background = new SolidColorBrush(ColRedSoft),
                BorderBrush = new SolidColorBrush(ColRedBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(18, 14, 18, 0),
                Visibility = Visibility.Collapsed
            };
            _installErrorText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColRed),
                TextWrapping = TextWrapping.Wrap
            };
            _installErrorBanner.Child = _installErrorText;
            body.Children.Add(_installErrorBanner);

            // Secondary row: Refresh / Open Folder
            Grid secondaryRow = new Grid
            {
                Margin = new Thickness(18, 18, 18, 0)
            };
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnRefreshDetect = CreateIconButton("刷新检测", IconRefresh, Colors.White, ColTextSecondary, ColBorder, ColGraySoft, 34, 12, FontWeights.Medium);
            _btnRefreshDetect.Click += delegate { ManualRefreshDetection(); };
            Grid.SetColumn(_btnRefreshDetect, 0);
            secondaryRow.Children.Add(_btnRefreshDetect);

            Button openDirBtn = CreateIconButton("打开目录", IconFolder, Colors.White, ColTextSecondary, ColBorder, ColGraySoft, 34, 12, FontWeights.Medium);
            openDirBtn.Click += delegate { OpenAppDirectory(); };
            Grid.SetColumn(openDirBtn, 2);
            secondaryRow.Children.Add(openDirBtn);

            body.Children.Add(secondaryRow);

            TextBlock hint = new TextBlock
            {
                Text = "若你已有 Gitea 安装文件，将其放入上述目录后点击「刷新检测」即可",
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 14, 0, 0)
            };
            body.Children.Add(hint);

            return CreateCard(body, 9);
        }

        private Border BuildStatusCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CreateSectionHeader("运行情况", IconPulse, ColGreen));

            Grid infoGrid = new Grid();
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.22, GridUnitType.Star) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9, GridUnitType.Pixel) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.78, GridUnitType.Star) });
            infoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            infoGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9, GridUnitType.Pixel) });
            infoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border tileUrl = CreateInfoTile("访问地址", out _valUrl, true);
            _valUrl.Cursor = Cursors.Hand;
            _valUrl.MouseLeftButtonUp += delegate { OpenHomePage(); };
            Grid.SetRow(tileUrl, 0); Grid.SetColumn(tileUrl, 0);
            infoGrid.Children.Add(tileUrl);

            Border tilePid = CreateInfoTile("进程 PID", out _valPid, false);
            Grid.SetRow(tilePid, 0); Grid.SetColumn(tilePid, 2);
            infoGrid.Children.Add(tilePid);

            Border tileUptime = CreateInfoTile("运行时长", out _valUptime, false);
            Grid.SetRow(tileUptime, 2); Grid.SetColumn(tileUptime, 0);
            infoGrid.Children.Add(tileUptime);

            Border tileMode = CreateInfoTile("运行模式", out _valMode, false);
            Grid.SetRow(tileMode, 2); Grid.SetColumn(tileMode, 2);
            infoGrid.Children.Add(tileMode);

            body.Children.Add(infoGrid);

            _uninitBanner = new Border
            {
                Background = new SolidColorBrush(ColGreenSoft),
                BorderBrush = new SolidColorBrush(ColGreenBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _uninitBannerText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColGreenHover),
                TextWrapping = TextWrapping.Wrap
            };
            _uninitBanner.Child = _uninitBannerText;
            body.Children.Add(_uninitBanner);

            _warningBanner = new Border
            {
                Background = new SolidColorBrush(ColAmberSoft),
                BorderBrush = new SolidColorBrush(ColAmberBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _warningText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColAmberText),
                TextWrapping = TextWrapping.Wrap
            };
            _warningBanner.Child = _warningText;
            body.Children.Add(_warningBanner);

            return CreateCard(body, 9);
        }

        private Border BuildPerformanceCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CreateSectionHeader("性能占用", IconChart, ColBlue));

            Grid perfGrid = new Grid();
            perfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            perfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
            perfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border cpuBox = CreateMetricBox("CPU 占用", ColGreen, out _cpuValueText, out _cpuBarTrack, out _cpuBarFill, out _cpuChartCanvas);
            Grid.SetColumn(cpuBox, 0);
            perfGrid.Children.Add(cpuBox);

            Border memBox = CreateMetricBox("内存占用", ColBlue, out _memValueText, out _memBarTrack, out _memBarFill, out _memChartCanvas);
            Grid.SetColumn(memBox, 2);
            perfGrid.Children.Add(memBox);

            body.Children.Add(perfGrid);

            StackPanel chips = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 10, 0, 0)
            };
            chips.Children.Add(CreateMetaChip("私有内存", out _chipPrivateMem));
            chips.Children.Add(CreateMetaChip("线程数", out _chipThreads));
            chips.Children.Add(CreateMetaChip("句柄数", out _chipHandles));
            body.Children.Add(chips);

            return CreateCard(body, 9);
        }

        private Border BuildControlCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CreateSectionHeader("服务控制", IconSliders, ColTextSecondary));

            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9, GridUnitType.Pixel) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116, GridUnitType.Pixel) });

            // Segmented Background / Foreground switcher
            Border segContainer = new Border
            {
                Background = new SolidColorBrush(ColSegmentBg),
                BorderBrush = new SolidColorBrush(ColTileBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3)
            };
            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Pixel) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnBackground = CreateStyledButton("后台运行", ColGreen, Colors.White, ColGreen, ColGreenHover, 32);
            _btnBackground.FontSize = 12.5;
            _btnBackground.Click += delegate { StartOrSwitchAsync(GiteaRunMode.Background); };
            Grid.SetColumn(_btnBackground, 0);
            segGrid.Children.Add(_btnBackground);

            _btnForeground = CreateStyledButton("前台运行", Colors.Transparent, ColTextSecondary, Colors.Transparent, Colors.White, 32);
            _btnForeground.FontSize = 12.5;
            _btnForeground.Click += delegate { StartOrSwitchAsync(GiteaRunMode.Foreground); };
            Grid.SetColumn(_btnForeground, 2);
            segGrid.Children.Add(_btnForeground);

            segContainer.Child = segGrid;
            Grid.SetColumn(segContainer, 0);
            topRow.Children.Add(segContainer);

            _btnStop = CreateIconButton("停止运行", IconStop, ColRedSoft, ColRed, ColRedBorder, ColRedHover, 38, 12.5, FontWeights.Medium);
            _btnStop.Click += delegate { StopGiteaAsync(false); };
            Grid.SetColumn(_btnStop, 2);
            topRow.Children.Add(_btnStop);

            body.Children.Add(topRow);

            Grid quickRow = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96, GridUnitType.Pixel) });

            _btnOpenWeb = CreateIconButton("打开 Gitea 首页", IconExternal,
                ColGreenSoft, ColGreenHover, ColGreenBorder, ColGreenSoftHover, 34, 12.5, FontWeights.Medium);
            _btnOpenWeb.Click += delegate { OpenHomePage(); };
            Grid.SetColumn(_btnOpenWeb, 0);
            quickRow.Children.Add(_btnOpenWeb);

            _btnRestart = CreateIconButton("重启", IconRefresh,
                Colors.White, ColTextSecondary, ColBorder, ColGraySoft, 34, 12, FontWeights.Medium);
            _btnRestart.Click += delegate { RestartCurrentModeAsync(); };
            Grid.SetColumn(_btnRestart, 2);
            quickRow.Children.Add(_btnRestart);

            _btnOpenDir = CreateIconButton("打开目录", IconFolder,
                Colors.White, ColTextSecondary, ColBorder, ColGraySoft, 34, 12, FontWeights.Medium);
            _btnOpenDir.Click += delegate { OpenAppDirectory(); };
            Grid.SetColumn(_btnOpenDir, 4);
            quickRow.Children.Add(_btnOpenDir);

            body.Children.Add(quickRow);
            return CreateCard(body, 9);
        }

        private Border BuildSettingsCard()
        {
            StackPanel body = new StackPanel();
            body.Children.Add(CreateSectionHeader("启动设置", IconGear, ColTextSecondary));

            body.Children.Add(CreateSettingRow(
                "开机自启 Gitea 服务",
                "登录 Windows 时自动在后台启动并驻留托盘（无需管理员）",
                out _chkBootAutoStart));
            _chkBootAutoStart.Checked += ChkBootAutoStart_Changed;
            _chkBootAutoStart.Unchecked += ChkBootAutoStart_Changed;

            body.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(239, 242, 246)),
                Margin = new Thickness(0, 8, 0, 8)
            });

            body.Children.Add(CreateSettingRow(
                "开启软件时自启 Gitea 服务",
                "双击打开本控制台时，若 Gitea 未运行则自动后台启动",
                out _chkAppAutoStart));
            _chkAppAutoStart.Checked += ChkAppAutoStart_Changed;
            _chkAppAutoStart.Unchecked += ChkAppAutoStart_Changed;

            return CreateCard(body, 8);
        }

        private Border CreateCard(UIElement child, double bottomMargin)
        {
            return new Border
            {
                Background = new SolidColorBrush(ColCard),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10.5, 14, 10.5),
                Margin = new Thickness(0, 0, 0, bottomMargin),
                Child = child
            };
        }

        private UIElement CreateSectionHeader(string text, string iconPathData, Color iconColor)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(1, 0, 0, 8)
            };
            UIElement ico = CreateVectorIcon(iconPathData, iconColor, 13.5, 1.6);
            ((FrameworkElement)ico).Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(ico);

            row.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextSecondary),
                VerticalAlignment = VerticalAlignment.Center
            });
            return row;
        }

        private Border CreateInfoTile(string label, out TextBlock valueText, bool isLink)
        {
            Border tile = new Border
            {
                Background = new SolidColorBrush(ColTile),
                BorderBrush = new SolidColorBrush(ColTileBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(11, 8, 11, 8)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted)
            });

            valueText = new TextBlock
            {
                Text = "—",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(isLink ? ColGreenHover : ColTextPrimary),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            if (isLink) valueText.TextDecorations = TextDecorations.Underline;
            sp.Children.Add(valueText);

            tile.Child = sp;
            return tile;
        }

        private Border CreateMetricBox(string label, Color accent, out TextBlock valueText, out Border barTrack, out Border barFill, out Canvas chartCanvas)
        {
            Border box = new Border
            {
                Background = new SolidColorBrush(ColTile),
                BorderBrush = new SolidColorBrush(ColTileBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 9)
            };

            StackPanel sp = new StackPanel();
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lbl, 0);
            top.Children.Add(lbl);

            valueText = new TextBlock
            {
                Text = "—",
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary)
            };
            Grid.SetColumn(valueText, 1);
            top.Children.Add(valueText);
            sp.Children.Add(top);

            barTrack = new Border
            {
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                Margin = new Thickness(0, 8, 0, 8),
                ClipToBounds = true
            };
            barFill = new Border
            {
                Height = 5,
                Width = 0,
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(accent),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            barTrack.Child = barFill;
            sp.Children.Add(barTrack);

            chartCanvas = new Canvas
            {
                Height = 29,
                ClipToBounds = true
            };
            sp.Children.Add(chartCanvas);

            box.Child = sp;
            return box;
        }

        private Border CreateMetaChip(string label, out TextBlock valueText)
        {
            Border chip = new Border
            {
                Background = new SolidColorBrush(ColTile),
                BorderBrush = new SolidColorBrush(ColTileBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3.5, 8, 3.5),
                Margin = new Thickness(0, 0, 7, 0)
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock
            {
                Text = label + " ",
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted)
            });
            valueText = new TextBlock
            {
                Text = "—",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextSecondary)
            };
            sp.Children.Add(valueText);
            chip.Child = sp;
            return chip;
        }

        private UIElement CreateVectorIcon(string pathData, Color color, double size, double strokeThickness)
        {
            Canvas canvas = new Canvas
            {
                Width = 16,
                Height = 16
            };
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(color),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            canvas.Children.Add(p);

            Viewbox vb = new Viewbox
            {
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
            return vb;
        }

        private Button CreateStyledButton(string text, Color bg, Color fg, Color border, Color hoverBg, double height)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(fg),
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = new SolidColorBrush(hoverBg)
            };
            ApplyButtonTemplate(btn, 8);
            return btn;
        }

        private Button CreateIconButton(string text, string iconPathData, Color bg, Color fg, Color border, Color hoverBg,
            double height, double fontSize, FontWeight fontWeight)
        {
            Button btn = new Button
            {
                Height = height,
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = new SolidColorBrush(fg),
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = new SolidColorBrush(hoverBg)
            };
            SetIconButtonContent(btn, text, iconPathData, fg);
            ApplyButtonTemplate(btn, 8);
            return btn;
        }

        private void SetIconButtonContent(Button btn, string text, string iconPathData, Color iconColor)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement ico = CreateVectorIcon(iconPathData, iconColor, 13.5, 1.6);
            ((FrameworkElement)ico).Margin = new Thickness(0, 0, 6, 0);
            sp.Children.Add(ico);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            btn.Content = sp;
        }

        private void ApplyButtonTemplate(Button btn, double cornerRadius)
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 0, 8, 0));
            bd.AppendChild(cp);
            template.VisualTree = bd;

            Trigger hoverTrigger = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            Binding hoverBinding = new Binding("Tag")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBinding, "bd"));
            template.Triggers.Add(hoverTrigger);

            Trigger pressedTrigger = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(Border.OpacityProperty, 0.85, "bd"));
            template.Triggers.Add(pressedTrigger);

            btn.Template = template;
        }

        private Grid CreateSettingRow(string title, string description, out CheckBox toggle)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColTextPrimary)
            });
            textStack.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted),
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(textStack, 0);
            row.Children.Add(textStack);

            toggle = CreateToggleSwitch();
            toggle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);

            return row;
        }

        private CheckBox CreateToggleSwitch()
        {
            CheckBox cb = new CheckBox { Cursor = Cursors.Hand, Width = 42, Height = 22 };

            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "track");
            track.SetValue(Border.WidthProperty, 42.0);
            track.SetValue(Border.HeightProperty, 22.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            track.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(203, 213, 225)));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Ellipse), "thumb");
            thumb.SetValue(Ellipse.WidthProperty, 16.0);
            thumb.SetValue(Ellipse.HeightProperty, 16.0);
            thumb.SetValue(Ellipse.FillProperty, Brushes.White);
            thumb.SetValue(Ellipse.StrokeProperty, new SolidColorBrush(Color.FromArgb(40, 15, 23, 42)));
            thumb.SetValue(Ellipse.StrokeThicknessProperty, 0.6);
            thumb.SetValue(Ellipse.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumb.SetValue(Ellipse.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(Ellipse.MarginProperty, new Thickness(3, 0, 0, 0));
            grid.AppendChild(thumb);
            track.AppendChild(grid);
            tpl.VisualTree = track;

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(ColGreen), "track"));
            checkedTrig.Setters.Add(new Setter(Ellipse.HorizontalAlignmentProperty, HorizontalAlignment.Right, "thumb"));
            checkedTrig.Setters.Add(new Setter(Ellipse.MarginProperty, new Thickness(0, 0, 3, 0), "thumb"));
            tpl.Triggers.Add(checkedTrig);

            cb.Template = tpl;
            return cb;
        }

        private BitmapSource CreateBitmapSourceFromLogo(int size, TrayIconState state)
        {
            using (Drawing.Bitmap bmp = IconHelper.DrawLogoBitmap(size, state))
            {
                IntPtr hBmp = bmp.GetHbitmap();
                try
                {
                    return Imaging.CreateBitmapSourceFromHBitmap(
                        hBmp, IntPtr.Zero, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                }
                finally
                {
                    DeleteObject(hBmp);
                }
            }
        }

        private void SyncSettingsControls()
        {
            _suppressSettingEvents = true;
            _chkBootAutoStart.IsChecked = AppSettings.IsBootAutoStartEnabled(_selfExePath);
            _chkAppAutoStart.IsChecked = _settings.AutoStartGiteaOnAppLaunch;
            _suppressSettingEvents = false;
        }

        private void ChkBootAutoStart_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressSettingEvents) return;
            bool enabled = _chkBootAutoStart.IsChecked == true;
            try
            {
                AppSettings.SetBootAutoStart(_selfExePath, enabled);
            }
            catch (Exception ex)
            {
                MessageBox.Show("设置开机自启失败：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                SyncSettingsControls();
            }
        }

        private void ChkAppAutoStart_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressSettingEvents) return;
            _settings.AutoStartGiteaOnAppLaunch = (_chkAppAutoStart.IsChecked == true);
            try
            {
                _settings.Save(_appDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存设置失败：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            PerformInitialStartup();
        }

        public void StartHiddenForAutoStart()
        {
            _config = GiteaConfigInfo.Load(_appDir);
            if (!_config.IsInstalled)
            {
                // Nothing to autostart yet — show installer view cleanly instead of staying invisible.
                this.Show();
                return;
            }
            _timer.Start();
            PerformInitialStartup();
        }

        private void PerformInitialStartup()
        {
            _config = GiteaConfigInfo.Load(_appDir);
            UpdateInstalledViewState();

            if (!_config.IsInstalled)
            {
                if (!_timer.IsEnabled) _timer.Start();
                return;
            }

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);
            if (!_timer.IsEnabled) _timer.Start();

            bool shouldAutoStart = _isAutoStart || _settings.AutoStartGiteaOnAppLaunch;
            if (shouldAutoStart && !snap.IsRunning)
            {
                StartOrSwitchAsync(GiteaRunMode.Background, _isAutoStart);
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_isExiting || _isBusy || _isInstalling) return;

            _configReloadTick++;
            if (_configReloadTick >= 3 || !_config.IsInstalled)
            {
                _configReloadTick = 0;
                _config = GiteaConfigInfo.Load(_appDir);
            }

            UpdateInstalledViewState();
            if (!_config.IsInstalled)
            {
                _lastSnapshot = new GiteaStatusSnapshot();
                _notifyIcon.Visible = false;
                return;
            }

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);
        }

        private void ManualRefreshDetection()
        {
            _config = GiteaConfigInfo.Load(_appDir);
            _installErrorBanner.Visibility = Visibility.Collapsed;
            UpdateInstalledViewState();
            if (_config.IsInstalled)
            {
                SyncSettingsControls();
                GiteaStatusSnapshot snap = _manager.GetSnapshot();
                _lastSnapshot = snap;
                ApplySnapshot(snap);
            }
            else
            {
                _installDesc.Text = "仍未检测到 gitea*.exe，可点击上方按钮一键下载安装官方最新版。";
            }
        }

        private void UpdateInstalledViewState()
        {
            bool installed = _config.IsInstalled;
            if (_uiShowingInstalled.HasValue && _uiShowingInstalled.Value == installed)
            {
                // Still keep version chip fresh if executable name changed
                UpdateHeaderMetadata();
                return;
            }

            _uiShowingInstalled = installed;
            UpdateHeaderMetadata();

            if (installed)
            {
                _installCard.Visibility = Visibility.Collapsed;
                _statusCard.Visibility = Visibility.Visible;
                _perfCard.Visibility = Visibility.Visible;
                _ctrlCard.Visibility = Visibility.Visible;
                _settingsCard.Visibility = Visibility.Visible;
                _footerNotice.Text = "服务运行时关闭窗口将收进系统托盘 · 右键托盘图标可停止服务并退出";
                SyncSettingsControls();
            }
            else
            {
                // Strictly hide all Gitea-related settings and control cards when not installed
                _installCard.Visibility = Visibility.Visible;
                _statusCard.Visibility = Visibility.Collapsed;
                _perfCard.Visibility = Visibility.Collapsed;
                _ctrlCard.Visibility = Visibility.Collapsed;
                _settingsCard.Visibility = Visibility.Collapsed;
                _notifyIcon.Visible = false;
                SetStatusPill("未安装", ColGraySoft, ColBorder, ColGrayDot, ColTextSecondary);
                _footerNotice.Text = "未检测到 Gitea 可执行文件，相关服务设置已自动隐藏";
            }
        }

        private void UpdateHeaderMetadata()
        {
            _subtitleText.Text = _config.IsInstalled ? _appDir : ("安装目录：" + _appDir);
            if (_config.IsInstalled && !string.IsNullOrEmpty(_config.Version))
            {
                _versionChipText.Text = "v" + _config.Version;
                _versionChip.Visibility = Visibility.Visible;
            }
            else
            {
                _versionChip.Visibility = Visibility.Collapsed;
            }
        }

        private void StartOneClickInstall()
        {
            if (_isInstalling) return;
            _isInstalling = true;
            _installer.ResetCancel();

            _btnInstallGitea.IsEnabled = false;
            _btnInstallGitea.Opacity = 0.65;
            _btnRefreshDetect.IsEnabled = false;
            _btnRefreshDetect.Opacity = 0.5;
            _installErrorBanner.Visibility = Visibility.Collapsed;
            _installProgressPanel.Visibility = Visibility.Visible;
            _btnCancelInstall.IsEnabled = true;
            _btnCancelInstall.Opacity = 1.0;

            SetStatusPill("安装中...", ColAmberSoft, ColAmberBorder, ColAmber, ColAmberText);
            SetInstallBarIndeterminate("正在获取官方最新版本信息...", "连接 dl.gitea.com ...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = "";
                GiteaReleaseInfo release = _installer.FetchLatestRelease(out err);
                if (release == null || _installer.IsCancelled)
                {
                    FinishInstallError(_installer.IsCancelled ? "已取消下载。" : err);
                    return;
                }

                string downloadedPath = _installer.DownloadRelease(release, _appDir, delegate(InstallProgressInfo info)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (info.IsIndeterminate)
                        {
                            SetInstallBarIndeterminate(info.StageText, "请稍候...");
                        }
                        else
                        {
                            SetInstallBarDeterminate(info.StageText, info.Percent, info.BytesReceived, info.TotalBytes, info.SpeedBytesPerSec);
                        }
                    }));
                }, out err);

                if (string.IsNullOrEmpty(downloadedPath))
                {
                    FinishInstallError(err);
                    return;
                }

                // Refresh config & launch Gitea in background for initial web setup
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _btnCancelInstall.IsEnabled = false;
                    _btnCancelInstall.Opacity = 0.5;
                    SetInstallBarIndeterminate("下载完成，正在启动 Gitea 并准备初始化向导...", "v" + release.Version);
                }));

                GiteaConfigInfo newCfg = GiteaConfigInfo.Load(_appDir);
                bool started = _manager.Start(newCfg, GiteaRunMode.Background, out err);
                if (started)
                {
                    int portNum = 3000;
                    int.TryParse(newCfg.HttpPort, out portNum);
                    GiteaInstaller.WaitForPortReady(portNum, 12000);
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    StopInstallBarAnimation();
                    _isInstalling = false;
                    _btnInstallGitea.IsEnabled = true;
                    _btnInstallGitea.Opacity = 1.0;
                    _btnRefreshDetect.IsEnabled = true;
                    _btnRefreshDetect.Opacity = 1.0;
                    _installProgressPanel.Visibility = Visibility.Collapsed;

                    _config = GiteaConfigInfo.Load(_appDir);
                    UpdateInstalledViewState();

                    if (_config.IsInstalled)
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);

                        if (started)
                        {
                            OpenHomePage();
                        }
                        else if (!string.IsNullOrEmpty(err))
                        {
                            MessageBox.Show("Gitea 已下载完成，但自动启动时出现提示：\n" + err,
                                "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }
                }));
            });
        }

        private void CancelOneClickInstall()
        {
            if (!_isInstalling) return;
            _installer.Cancel();
            _btnCancelInstall.IsEnabled = false;
            _btnCancelInstall.Opacity = 0.5;
            _installStageText.Text = "正在取消下载...";
        }

        private void FinishInstallError(string message)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                StopInstallBarAnimation();
                _isInstalling = false;
                _btnInstallGitea.IsEnabled = true;
                _btnInstallGitea.Opacity = 1.0;
                _btnRefreshDetect.IsEnabled = true;
                _btnRefreshDetect.Opacity = 1.0;
                _installProgressPanel.Visibility = Visibility.Collapsed;

                SetStatusPill("未安装", ColGraySoft, ColBorder, ColGrayDot, ColTextSecondary);

                if (!string.IsNullOrEmpty(message) && message != "已取消下载。")
                {
                    _installErrorText.Text = message;
                    _installErrorBanner.Visibility = Visibility.Visible;
                }
            }));
        }

        private void SetInstallBarIndeterminate(string stage, string stats)
        {
            _installStageText.Text = stage;
            _installPercentText.Text = "";
            _installStatsText.Text = stats;

            double trackW = _installBarTrack.ActualWidth;
            if (trackW < 20) trackW = 360;

            if (!_installBarIndeterminateActive)
            {
                _installBarIndeterminateActive = true;
                _installBarFill.Width = Math.Max(60, trackW * 0.28);
                DoubleAnimation anim = new DoubleAnimation(-_installBarFill.Width, trackW, TimeSpan.FromSeconds(1.15));
                anim.RepeatBehavior = RepeatBehavior.Forever;
                _installBarSlide.BeginAnimation(TranslateTransform.XProperty, anim);
            }
        }

        private void SetInstallBarDeterminate(string stage, double percent, long received, long total, double speed)
        {
            StopInstallBarAnimation();
            _installStageText.Text = stage;
            _installPercentText.Text = percent.ToString("0") + "%";

            double trackW = _installBarTrack.ActualWidth;
            if (trackW < 20) trackW = 360;
            _installBarFill.Width = Math.Max(4, trackW * (Math.Max(0, Math.Min(100, percent)) / 100.0));

            double recMb = received / 1048576.0;
            double totMb = total / 1048576.0;
            double spdMb = speed / 1048576.0;
            _installStatsText.Text = string.Format("{0:0.0} MB / {1:0.0} MB · {2:0.0} MB/s", recMb, totMb, spdMb);
        }

        private void StopInstallBarAnimation()
        {
            if (_installBarIndeterminateActive)
            {
                _installBarIndeterminateActive = false;
                _installBarSlide.BeginAnimation(TranslateTransform.XProperty, null);
                _installBarSlide.X = 0;
            }
        }

        private void ApplySnapshot(GiteaStatusSnapshot snap)
        {
            _valUrl.Text = _config.LocalUrl;
            SetIconButtonContent(_btnOpenWeb, "打开首页 · localhost:" + _config.HttpPort, IconExternal, ColGreenHover);
            _menuOpenWeb.Text = "打开 Gitea 首页 (" + _config.LocalUrl + ")";

            if (!_config.ConfigExists)
            {
                _uninitBannerText.Text = snap.IsRunning
                    ? "尚未完成初次安装配置，请点击「打开 Gitea 首页」完成设置向导。"
                    : "尚未完成初次安装配置，启动服务后打开首页即可完成设置向导。";
                _uninitBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _uninitBanner.Visibility = Visibility.Collapsed;
            }

            if (!string.IsNullOrEmpty(_config.PortMismatchWarning))
            {
                _warningText.Text = _config.PortMismatchWarning;
                _warningBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _warningBanner.Visibility = Visibility.Collapsed;
            }

            if (snap.IsRunning)
            {
                _forceTrayVisibleOnError = false;
                _lastRunningState = true;

                string pillLabel = snap.Mode == GiteaRunMode.Foreground ? "前台运行中" :
                                   snap.Mode == GiteaRunMode.Background ? "后台运行中" : "运行中";
                SetStatusPill(pillLabel, ColGreenSoft, ColGreenBorder, ColGreen, ColGreenHover);

                _valPid.Text = snap.Pid.ToString();
                _valUptime.Text = FormatUptime(snap.Uptime);
                _valMode.Text = snap.ModeLabel;

                _cpuHistory.Add(snap.CpuPercent);
                if (_cpuHistory.Count > MaxHistoryPoints) _cpuHistory.RemoveAt(0);
                _memHistory.Add(snap.WorkingSetMb);
                if (_memHistory.Count > MaxHistoryPoints) _memHistory.RemoveAt(0);

                _cpuValueText.Text = snap.CpuPercent.ToString("0.0") + "%";
                SetStaticProgressBar(_cpuBarTrack, _cpuBarFill, snap.CpuPercent, 100.0);

                _memValueText.Text = snap.WorkingSetMb.ToString("0.0") + " MB";
                double memMax = Math.Max(256.0, GetPeak(_memHistory) * 1.35);
                SetStaticProgressBar(_memBarTrack, _memBarFill, snap.WorkingSetMb, memMax);

                _chipPrivateMem.Text = snap.PrivateMemMb.ToString("0.0") + " MB";
                _chipThreads.Text = snap.ThreadCount.ToString();
                _chipHandles.Text = snap.HandleCount.ToString();

                DrawSparkline(_cpuChartCanvas, _cpuHistory, Math.Max(10.0, GetPeak(_cpuHistory) * 1.25), ColGreen);
                DrawSparkline(_memChartCanvas, _memHistory, memMax, ColBlue);

                bool inBg = snap.Mode == GiteaRunMode.Background;
                bool inFg = snap.Mode == GiteaRunMode.Foreground;

                UpdateButtonAppearance(_btnBackground, inBg ? "当前：后台" : "切换后台",
                    inBg ? Colors.White : Colors.Transparent,
                    inBg ? ColGreenHover : ColTextPrimary,
                    inBg ? ColGreenBorder : Colors.Transparent,
                    inBg ? Colors.White : Colors.White);
                _btnBackground.IsEnabled = !inBg;
                _btnBackground.Opacity = 1.0;

                UpdateButtonAppearance(_btnForeground, inFg ? "当前：前台" : "切换前台",
                    inFg ? Colors.White : Colors.Transparent,
                    inFg ? ColGreenHover : ColTextPrimary,
                    inFg ? ColGreenBorder : Colors.Transparent,
                    inFg ? Colors.White : Colors.White);
                _btnForeground.IsEnabled = !inFg;
                _btnForeground.Opacity = 1.0;

                _btnStop.IsEnabled = true;
                _btnStop.Opacity = 1.0;
                _btnRestart.IsEnabled = true;
                _btnRestart.Opacity = 1.0;

                UpdateTrayIcon(TrayIconState.Running);
                _notifyIcon.Visible = true;
                string tip = string.Format("Gitea 运行中 · :{0} · CPU {1:0.0}% · {2:0}MB",
                    _config.HttpPort, snap.CpuPercent, snap.WorkingSetMb);
                _notifyIcon.Text = SafeTruncate(tip, 60);
                _menuSwitchMode.Visible = true;
                _menuSwitchMode.Text = inFg ? "切换为后台运行" : "切换为前台运行";
                _menuStopService.Enabled = true;
            }
            else
            {
                bool wasRunning = _lastRunningState;
                _lastRunningState = false;

                SetStatusPill("未运行", ColGraySoft, ColBorder, ColGrayDot, ColTextSecondary);

                _valPid.Text = "—";
                _valUptime.Text = "—";
                _valMode.Text = "—";

                _cpuHistory.Clear();
                _memHistory.Clear();
                _cpuValueText.Text = "—";
                SetStaticProgressBar(_cpuBarTrack, _cpuBarFill, 0, 100);
                _cpuChartCanvas.Children.Clear();

                _memValueText.Text = "—";
                SetStaticProgressBar(_memBarTrack, _memBarFill, 0, 100);
                _memChartCanvas.Children.Clear();

                _chipPrivateMem.Text = "—";
                _chipThreads.Text = "—";
                _chipHandles.Text = "—";

                UpdateButtonAppearance(_btnBackground, "后台运行", ColGreen, Colors.White, ColGreen, ColGreenHover);
                _btnBackground.IsEnabled = true;
                _btnBackground.Opacity = 1.0;

                UpdateButtonAppearance(_btnForeground, "前台运行", Colors.White, ColTextPrimary, ColBorder, Colors.White);
                _btnForeground.IsEnabled = true;
                _btnForeground.Opacity = 1.0;

                _btnStop.IsEnabled = false;
                _btnStop.Opacity = 0.50;
                _btnRestart.IsEnabled = false;
                _btnRestart.Opacity = 0.45;

                _menuSwitchMode.Visible = false;
                _menuStopService.Enabled = false;

                if (_forceTrayVisibleOnError)
                {
                    UpdateTrayIcon(TrayIconState.Stopped);
                    _notifyIcon.Visible = true;
                    _notifyIcon.Text = "Gitea 启动失败（点击查看）";
                }
                else
                {
                    _notifyIcon.Visible = false;
                    if (wasRunning && !this.IsVisible)
                    {
                        ExitAppCleanly();
                    }
                }
            }
        }

        private void SetStaticProgressBar(Border track, Border fill, double value, double max)
        {
            double w = track.ActualWidth;
            if (w <= 0 || max <= 0 || value <= 0)
            {
                fill.Width = 0;
                return;
            }
            double ratio = Math.Max(0, Math.Min(1, value / max));
            fill.Width = Math.Max(ratio > 0 ? 4 : 0, w * ratio);
        }

        private void SetStatusPill(string text, Color bg, Color border, Color dot, Color fg)
        {
            _statusPill.Background = new SolidColorBrush(bg);
            _statusPill.BorderBrush = new SolidColorBrush(border);
            _statusDot.Fill = new SolidColorBrush(dot);
            _statusPillText.Text = text;
            _statusPillText.Foreground = new SolidColorBrush(fg);
        }

        private void SetBusyState(string statusText)
        {
            _isBusy = true;
            SetStatusPill(statusText, ColAmberSoft, ColAmberBorder, ColAmber, ColAmberText);
            _btnBackground.IsEnabled = false;
            _btnForeground.IsEnabled = false;
            _btnStop.IsEnabled = false;
            _btnRestart.IsEnabled = false;
            _btnStop.Opacity = 0.5;
            _btnRestart.Opacity = 0.45;
            if (_notifyIcon.Visible)
            {
                UpdateTrayIcon(TrayIconState.Starting);
                _notifyIcon.Text = SafeTruncate("Gitea " + statusText, 60);
            }
        }

        private void UpdateButtonAppearance(Button btn, string text, Color bg, Color fg, Color border, Color hoverBg)
        {
            btn.Content = text;
            btn.Background = new SolidColorBrush(bg);
            btn.Foreground = new SolidColorBrush(fg);
            btn.BorderBrush = new SolidColorBrush(border);
            btn.Tag = new SolidColorBrush(hoverBg);
        }

        private void UpdateTrayIcon(TrayIconState state)
        {
            if (_currentTrayState == state) return;
            _currentTrayState = state;
            if (state == TrayIconState.Running) _notifyIcon.Icon = _icoRunning;
            else if (state == TrayIconState.Starting) _notifyIcon.Icon = _icoStarting;
            else _notifyIcon.Icon = _icoStopped;
        }

        private void DrawSparkline(Canvas canvas, List<double> values, double maxVal, Color strokeColor)
        {
            canvas.Children.Clear();
            double w = canvas.ActualWidth;
            double h = canvas.ActualHeight;
            if (w < 10 || h < 8) return;

            // Subtle baseline rule
            Line baseline = new Line
            {
                X1 = 0, Y1 = h - 1, X2 = w, Y2 = h - 1,
                Stroke = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                StrokeThickness = 1
            };
            canvas.Children.Add(baseline);

            if (values.Count < 2) return;
            if (maxVal <= 0) maxVal = 1;

            double stepX = w / (MaxHistoryPoints - 1);
            int startIdx = MaxHistoryPoints - values.Count;

            PointCollection linePts = new PointCollection();
            PointCollection fillPts = new PointCollection();

            for (int i = 0; i < values.Count; i++)
            {
                double x = (startIdx + i) * stepX;
                double ratio = Math.Max(0, Math.Min(1, values[i] / maxVal));
                double y = h - 2 - ratio * (h - 5);
                if (i == 0) fillPts.Add(new Point(x, h - 1));
                linePts.Add(new Point(x, y));
                fillPts.Add(new Point(x, y));
            }
            fillPts.Add(new Point((startIdx + values.Count - 1) * stepX, h - 1));

            Polygon area = new Polygon
            {
                Points = fillPts,
                Fill = new SolidColorBrush(Color.FromArgb(34, strokeColor.R, strokeColor.G, strokeColor.B))
            };
            canvas.Children.Add(area);

            Polyline line = new Polyline
            {
                Points = linePts,
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round
            };
            canvas.Children.Add(line);
        }

        private double GetPeak(List<double> values)
        {
            double peak = 0;
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] > peak) peak = values[i];
            }
            return peak;
        }

        private string FormatUptime(TimeSpan ts)
        {
            if (ts.TotalDays >= 1)
                return string.Format("{0}天 {1:00}:{2:00}:{3:00}", (int)ts.TotalDays, ts.Hours, ts.Minutes, ts.Seconds);
            return string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        }

        private static string SafeTruncate(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length <= maxLen ? text : text.Substring(0, maxLen);
        }

        private void StartOrSwitchAsync(GiteaRunMode targetMode)
        {
            StartOrSwitchAsync(targetMode, false);
        }

        private void RestartCurrentModeAsync()
        {
            if (_lastSnapshot == null || !_lastSnapshot.IsRunning) return;
            GiteaRunMode mode = _lastSnapshot.Mode == GiteaRunMode.Foreground
                ? GiteaRunMode.Foreground
                : GiteaRunMode.Background;
            StartOrSwitchAsync(mode, false);
        }

        private void StartOrSwitchAsync(GiteaRunMode targetMode, bool silentBalloonOnFail)
        {
            if (_isBusy || _isInstalling) return;
            _config = GiteaConfigInfo.Load(_appDir);
            if (!_config.IsInstalled)
            {
                UpdateInstalledViewState();
                return;
            }

            bool needStopFirst = _lastSnapshot != null && _lastSnapshot.IsRunning;
            SetBusyState(needStopFirst ? "切换中..." : "启动中...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = "";
                bool ok = true;

                if (needStopFirst)
                {
                    ok = _manager.Stop(out err);
                    if (ok) Thread.Sleep(300);
                }

                if (ok)
                {
                    ok = _manager.Start(_config, targetMode, out err);
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    GiteaStatusSnapshot snap = _manager.GetSnapshot();
                    _lastSnapshot = snap;
                    if (!ok)
                    {
                        if (silentBalloonOnFail)
                        {
                            _forceTrayVisibleOnError = true;
                            ApplySnapshot(snap);
                            _notifyIcon.ShowBalloonTip(4000, "Gitea 自动启动失败", err, WinForms.ToolTipIcon.Warning);
                        }
                        else
                        {
                            ApplySnapshot(snap);
                            MessageBox.Show(err, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }
                    else
                    {
                        _forceTrayVisibleOnError = false;
                        ApplySnapshot(snap);
                    }
                }));
            });
        }

        private void StopGiteaAsync(bool exitAfterStop)
        {
            if (_isBusy) return;
            SetBusyState("停止中...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                bool ok = _manager.Stop(out err);

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    if (!ok && !exitAfterStop)
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);
                        MessageBox.Show(err, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (exitAfterStop)
                    {
                        if (!ok)
                        {
                            MessageBox.Show(err, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                        ExitAppCleanly();
                    }
                    else
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);
                    }
                }));
            });
        }

        private void OnTraySwitchMode()
        {
            if (_lastSnapshot == null || !_lastSnapshot.IsRunning) return;
            GiteaRunMode next = _lastSnapshot.Mode == GiteaRunMode.Foreground
                ? GiteaRunMode.Background
                : GiteaRunMode.Foreground;
            StartOrSwitchAsync(next);
        }

        private void ExitAndStopService()
        {
            if (_lastSnapshot != null && _lastSnapshot.IsRunning)
            {
                StopGiteaAsync(true);
            }
            else
            {
                ExitAppCleanly();
            }
        }

        private void OpenHomePage()
        {
            try
            {
                Process.Start(new ProcessStartInfo(_config.LocalUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开浏览器：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OpenAppDirectory()
        {
            try
            {
                Process.Start(new ProcessStartInfo(_appDir) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开目录：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public void ShowMainWindow()
        {
            if (!this.IsVisible) this.Show();
            if (this.WindowState == WindowState.Minimized) this.WindowState = WindowState.Normal;
            this.Activate();
            this.Topmost = true;
            this.Topmost = false;
            this.Focus();

            if (!_isBusy && !_isInstalling)
            {
                _config = GiteaConfigInfo.Load(_appDir);
                UpdateInstalledViewState();
                if (_config.IsInstalled)
                {
                    GiteaStatusSnapshot snap = _manager.GetSnapshot();
                    _lastSnapshot = snap;
                    ApplySnapshot(snap);
                }
            }
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isExiting) return;

            if (_isInstalling)
            {
                _installer.Cancel();
                ExitAppCleanly();
                return;
            }

            if (_config.IsInstalled && _lastSnapshot != null && _lastSnapshot.IsRunning)
            {
                e.Cancel = true;
                this.Hide();
                _notifyIcon.Visible = true;
                if (!_balloonShownOnce)
                {
                    _balloonShownOnce = true;
                    _notifyIcon.ShowBalloonTip(
                        2500,
                        "Gitea 仍在后台运行",
                        "已收进系统托盘，右键图标可打开首页或退出并停止服务。",
                        WinForms.ToolTipIcon.Info);
                }
            }
            else
            {
                ExitAppCleanly();
            }
        }

        public void ExitAppCleanly()
        {
            if (_isExiting) return;
            _isExiting = true;
            try { _timer.Stop(); } catch { }
            try { StopInstallBarAnimation(); } catch { }
            try
            {
                if (_notifyIcon != null)
                {
                    _notifyIcon.Visible = false;
                    _notifyIcon.Dispose();
                }
            }
            catch { }
            try
            {
                if (_icoRunning != null) _icoRunning.Dispose();
                if (_icoStarting != null) _icoStarting.Dispose();
                if (_icoStopped != null) _icoStopped.Dispose();
            }
            catch { }
            Application.Current.Shutdown();
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    }
}
