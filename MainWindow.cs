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
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace GiteaDesk
{
    public class MainWindow : Window
    {
        private readonly string _selfDir;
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
        private bool _inManualRelinkMode = false;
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
        private Drawing.Icon _winIconBig;
        private Drawing.Icon _winIconSmall;
        private TrayIconState _currentTrayState = TrayIconState.Stopped;

        // Header controls
        private Border _versionChip;
        private TextBlock _versionChipText;
        private TextBlock _subtitleText;
        private Button _btnChangePath;

        // Setup / Uninstalled view (shown when Gitea not found OR user clicks 更改)
        private StackPanel _installSection;
        private TextBlock _setupTitle;
        private TextBlock _setupDesc;
        private TextBox _txtManualPath;
        private TextBlock _manualPathPlaceholder;
        private TextBlock _manualPathHint;
        private Button _btnBrowseExe;
        private Button _btnCheckPath;
        private TextBox _txtInstallDir;
        private Button _btnBrowseInstallDir;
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
        private Button _btnCancelRelink;

        // Installed sections (ALL collapsed when not linked/installed)
        private StackPanel _installedSections;

        // Hero status controls
        private Ellipse _heroDot;
        private TextBlock _heroStatusText;
        private TextBlock _heroUrlText;
        private StackPanel _heroRightRunning;
        private TextBlock _heroPidUptimeText;
        private Border _heroModeBadge;
        private TextBlock _heroModeBadgeText;
        private Border _uninitBanner;
        private TextBlock _uninitBannerText;
        private Border _warningBanner;
        private TextBlock _warningText;

        // Control bar
        private Button _btnBackground;
        private Button _btnForeground;
        private Button _btnStartStop;
        private Button _btnOpenWeb;
        private Button _btnRestart;
        private Button _btnOpenDir;

        // Performance section
        private TextBlock _perfMetaText;
        private TextBlock _cpuValueText;
        private Border _cpuBarTrack;
        private Border _cpuBarFill;
        private Canvas _cpuChartCanvas;
        private TextBlock _memValueText;
        private Border _memBarTrack;
        private Border _memBarFill;
        private Canvas _memChartCanvas;

        // Settings section
        private CheckBox _chkBootAutoStart;
        private CheckBox _chkAppAutoStart;
        private TextBlock _footerNotice;

        // Modern Flat Zinc + Gitea Botanical Green Palette
        private static readonly Color ColSurface = Color.FromRgb(255, 255, 255);
        private static readonly Color ColFooterBg = Color.FromRgb(250, 250, 251);
        private static readonly Color ColFill = Color.FromRgb(244, 244, 245);       // zinc-100
        private static readonly Color ColFillHover = Color.FromRgb(233, 233, 236);
        private static readonly Color ColFillSubtle = Color.FromRgb(247, 247, 248);
        private static readonly Color ColBorder = Color.FromRgb(228, 228, 231);     // zinc-200
        private static readonly Color ColHairline = Color.FromRgb(239, 239, 242);

        private static readonly Color ColTextPrimary = Color.FromRgb(24, 24, 27);   // zinc-900
        private static readonly Color ColTextSecondary = Color.FromRgb(82, 82, 91); // zinc-600
        private static readonly Color ColTextMuted = Color.FromRgb(113, 113, 122);  // zinc-500
        private static readonly Color ColTextFaint = Color.FromRgb(161, 161, 170);  // zinc-400

        private static readonly Color ColGreen = Color.FromRgb(86, 151, 37);
        private static readonly Color ColGreenHover = Color.FromRgb(71, 128, 29);
        private static readonly Color ColGreenText = Color.FromRgb(63, 115, 24);
        private static readonly Color ColGreenDot = Color.FromRgb(34, 197, 94);
        private static readonly Color ColGreenSoft = Color.FromRgb(240, 248, 234);

        private static readonly Color ColBlue = Color.FromRgb(14, 165, 233);
        private static readonly Color ColAmberDot = Color.FromRgb(245, 158, 11);
        private static readonly Color ColAmberSoft = Color.FromRgb(255, 251, 235);
        private static readonly Color ColAmberText = Color.FromRgb(161, 98, 7);

        private static readonly Color ColRed = Color.FromRgb(220, 38, 38);
        private static readonly Color ColRedSoft = Color.FromRgb(254, 242, 242);
        private static readonly Color ColRedHover = Color.FromRgb(254, 226, 226);

        // Minimalist 16x16 vector icons
        private const string IconExternal = "M7,3.5 L3.5,3.5 L3.5,12.5 L12.5,12.5 L12.5,9 M9.5,3.5 L12.5,3.5 L12.5,6.5 M7.2,8.8 L12.5,3.5";
        private const string IconFolder = "M2.2,4.2 L6,4.2 L7.4,5.6 L13.8,5.6 L13.8,12.2 L2.2,12.2 Z";
        private const string IconRefresh = "M12.8,8 A4.8,4.8 0 1 1 11.3,4.4 M12.8,2.2 L12.8,5.2 L9.8,5.2";
        private const string IconDownload = "M8,2.5 L8,10.2 M4.8,7.2 L8,10.4 L11.2,7.2 M2.8,13 L13.2,13";
        private const string IconStop = "M4.8,4.8 L11.2,4.8 L11.2,11.2 L4.8,11.2 Z";
        private const string IconPlay = "M5.2,3.6 L12.4,8 L5.2,12.4 Z";
        private const string IconMin = "M3.5,8 L12.5,8";
        private const string IconClose = "M4,4 L12,12 M12,4 L4,12";
        private const string IconLinkMini = "M6.5,3.5 L12.5,3.5 L12.5,9.5 M4,12 L12.5,3.5";

        public MainWindow(string selfDir, string selfExePath, bool isAutoStart)
        {
            _selfDir = selfDir;
            _selfExePath = selfExePath;
            _isAutoStart = isAutoStart;
            _settings = AppSettings.Load(_selfDir);
            _installer = new GiteaInstaller();
            _config = ResolveInitialConfig(true);
            _manager = new GiteaManager(_config.AppDir, _selfExePath);
            if (_config.IsInstalled)
            {
                _manager.UpdateTarget(_config.AppDir, _config.ExePath);
            }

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

        /// <summary>
        /// Resolution order (all fast, safe, non-recursive):
        /// 1. Saved path in HKCU\Software\GiteaDesk (GiteaExePath / GiteaDir)
        /// 2. Same directory as GiteaDesk.exe
        /// 3. Optional lightweight probe (running gitea*.exe, Windows service 'gitea', PATH)
        /// </summary>
        private GiteaConfigInfo ResolveInitialConfig(bool allowQuickProbe)
        {
            // 1. Saved user-linked path
            if (!string.IsNullOrEmpty(_settings.GiteaExePath) || !string.IsNullOrEmpty(_settings.GiteaDir))
            {
                GiteaConfigInfo savedCfg = GiteaConfigInfo.Load(_settings.GiteaDir, _settings.GiteaExePath);
                if (savedCfg.IsInstalled)
                {
                    if (!string.Equals(_settings.GiteaExePath, savedCfg.ExePath, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(_settings.GiteaDir, savedCfg.AppDir, StringComparison.OrdinalIgnoreCase))
                    {
                        PersistLinkedGitea(savedCfg.AppDir, savedCfg.ExePath);
                    }
                    return savedCfg;
                }
            }

            // 2. Same directory as GiteaDesk.exe
            GiteaConfigInfo localCfg = GiteaConfigInfo.Load(_selfDir);
            if (localCfg.IsInstalled)
            {
                return localCfg;
            }

            // 3. Lightweight non-recursive probe
            if (allowQuickProbe)
            {
                string detectedExe = GiteaConfigInfo.QuickDetectInstalledExe(_selfExePath);
                if (!string.IsNullOrEmpty(detectedExe) && File.Exists(detectedExe))
                {
                    string detectedDir = System.IO.Path.GetDirectoryName(detectedExe);
                    GiteaConfigInfo probedCfg = GiteaConfigInfo.Load(detectedDir, detectedExe);
                    if (probedCfg.IsInstalled)
                    {
                        PersistLinkedGitea(probedCfg.AppDir, probedCfg.ExePath);
                        return probedCfg;
                    }
                }
            }

            // Not found anywhere fast
            string fallbackDir = !string.IsNullOrEmpty(_settings.GiteaDir) ? _settings.GiteaDir : _selfDir;
            GiteaConfigInfo emptyCfg = GiteaConfigInfo.Load(fallbackDir);
            emptyCfg.IsInstalled = false;
            return emptyCfg;
        }

        private void PersistLinkedGitea(string giteaDir, string giteaExePath)
        {
            _settings.GiteaDir = giteaDir ?? "";
            _settings.GiteaExePath = giteaExePath ?? "";
            try
            {
                _settings.Save(_selfDir);
            }
            catch { }
        }

        private void InitWindowProperties()
        {
            Title = "GiteaDesk";
            Width = 472; // 444px flat panel + 14px shadow margin on each side
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Auto);

            try
            {
                // Keep explicit high-res ICON_BIG for crisp taskbar & Alt-Tab rendering (matching Steam/Unity/Office)
                int bigSz = Math.Max(48, WinForms.SystemInformation.IconSize.Width * 2);
                int smallSz = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
                _winIconBig = IconHelper.CreateIcon(bigSz, TrayIconState.Running);
                _winIconSmall = IconHelper.CreateIcon(smallSz, TrayIconState.Running);
            }
            catch { }
        }

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (_winIconBig != null) SendMessage(hwnd, WM_SETICON, new IntPtr(ICON_BIG), _winIconBig.Handle);
                if (_winIconSmall != null) SendMessage(hwnd, WM_SETICON, new IntPtr(ICON_SMALL), _winIconSmall.Handle);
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
            Grid outer = new Grid { Margin = new Thickness(14) };

            Border shadowLayer = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                CornerRadius = new CornerRadius(16),
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(9, 9, 11),
                    BlurRadius = 20,
                    ShadowDepth = 4,
                    Opacity = 0.13
                }
            };
            outer.Children.Add(shadowLayer);

            Border shell = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16)
            };

            StackPanel mainStack = new StackPanel();
            mainStack.Children.Add(BuildTitleBar());
            mainStack.Children.Add(CreateHairline());

            _installSection = BuildSetupSection();
            mainStack.Children.Add(_installSection);

            _installedSections = new StackPanel();
            _installedSections.Children.Add(BuildHeroStatusSection());
            _installedSections.Children.Add(CreateHairline());
            _installedSections.Children.Add(BuildControlSection());
            _installedSections.Children.Add(CreateHairline());
            _installedSections.Children.Add(BuildPerformanceSection());
            _installedSections.Children.Add(CreateHairline());
            _installedSections.Children.Add(BuildSettingsSection());
            mainStack.Children.Add(_installedSections);

            mainStack.Children.Add(BuildFooterStrip());

            shell.Child = mainStack;
            outer.Children.Add(shell);

            this.Content = outer;
        }

        private UIElement BuildTitleBar()
        {
            Grid bar = new Grid
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(20, 14, 12, 12)
            };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.MouseLeftButtonDown += Header_MouseLeftButtonDown;

            Image logo = new Image
            {
                Width = 30,
                Height = 30,
                Margin = new Thickness(0, 0, 11, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            try { logo.Source = CreateBitmapSourceFromLogo(96, TrayIconState.Running); } catch { }
            Grid.SetColumn(logo, 0);
            bar.Children.Add(logo);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock
            {
                Text = "GiteaDesk",
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });

            _versionChip = new Border
            {
                Background = new SolidColorBrush(ColFill),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5.5, 1.5, 5.5, 1.5),
                Margin = new Thickness(7, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _versionChipText = new TextBlock
            {
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColTextSecondary)
            };
            _versionChip.Child = _versionChipText;
            nameRow.Children.Add(_versionChip);
            titleStack.Children.Add(nameRow);

            Grid subRow = new Grid { Margin = new Thickness(0, 1, 0, 0) };
            subRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            subRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            subRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _subtitleText = new TextBlock
            {
                Text = _selfDir,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 250,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_subtitleText, 0);
            subRow.Children.Add(_subtitleText);

            _btnChangePath = CreateTextLinkButton("· 更改", ColTextFaint, ColTextPrimary);
            _btnChangePath.Margin = new Thickness(5, 0, 0, 0);
            _btnChangePath.ToolTip = "更换已关联的 Gitea 路径";
            _btnChangePath.Visibility = Visibility.Collapsed;
            _btnChangePath.Click += delegate { EnterManualRelinkMode(); };
            Grid.SetColumn(_btnChangePath, 1);
            subRow.Children.Add(_btnChangePath);

            titleStack.Children.Add(subRow);
            Grid.SetColumn(titleStack, 1);
            bar.Children.Add(titleStack);

            StackPanel winBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button btnMin = CreateWindowChromeButton(IconMin, ColTextMuted, ColTextPrimary, ColFill, "最小化");
            btnMin.Margin = new Thickness(0, 0, 2, 0);
            btnMin.Click += delegate { this.WindowState = WindowState.Minimized; };
            winBtns.Children.Add(btnMin);

            Button btnClose = CreateWindowChromeButton(IconClose, ColTextMuted, ColRed, ColRedHover, "关闭");
            btnClose.Click += delegate { this.Close(); };
            winBtns.Children.Add(btnClose);

            Grid.SetColumn(winBtns, 2);
            bar.Children.Add(winBtns);

            return bar;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.ClickCount == 1)
            {
                try { this.DragMove(); } catch { }
            }
        }

        private StackPanel BuildSetupSection()
        {
            StackPanel section = new StackPanel
            {
                Margin = new Thickness(20, 20, 20, 18),
                Visibility = Visibility.Collapsed
            };

            // Compact flat emblem + headline
            StackPanel heroHeader = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
            Border badge = new Border
            {
                Width = 52,
                Height = 52,
                CornerRadius = new CornerRadius(15),
                Background = new SolidColorBrush(ColGreenSoft),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 11)
            };
            Image heroImg = new Image
            {
                Width = 34,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(heroImg, BitmapScalingMode.HighQuality);
            try { heroImg.Source = CreateBitmapSourceFromLogo(112, TrayIconState.Running); } catch { }
            badge.Child = heroImg;
            heroHeader.Children.Add(badge);

            _setupTitle = new TextBlock
            {
                Text = "未检测到 Gitea",
                FontSize = 18.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            heroHeader.Children.Add(_setupTitle);

            _setupDesc = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };
            heroHeader.Children.Add(_setupDesc);
            section.Children.Add(heroHeader);

            // Option 1: Already installed -> manually specify path
            Border manualBlock = new Border
            {
                Background = new SolidColorBrush(ColFillSubtle),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel manualStack = new StackPanel();
            manualStack.Children.Add(new TextBlock
            {
                Text = "手动定位",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextSecondary),
                Margin = new Thickness(1, 0, 0, 8)
            });

            Grid manualRow = new Grid();
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });

            Grid inputWrap = CreateFlatTextBox("目录或 gitea.exe 路径", out _txtManualPath, out _manualPathPlaceholder);
            _txtManualPath.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) ApplyManualPathCheck();
            };
            Grid.SetColumn(inputWrap, 0);
            manualRow.Children.Add(inputWrap);

            _btnBrowseExe = CreateFlatButton("浏览", ColSurface, ColTextSecondary, ColFillHover, 32, 7);
            _btnBrowseExe.FontSize = 11.5;
            _btnBrowseExe.BorderThickness = new Thickness(1);
            _btnBrowseExe.BorderBrush = new SolidColorBrush(ColBorder);
            _btnBrowseExe.Click += delegate { BrowseExistingGiteaExe(); };
            Grid.SetColumn(_btnBrowseExe, 2);
            manualRow.Children.Add(_btnBrowseExe);

            _btnCheckPath = CreateFlatButton("关联", ColTextPrimary, Colors.White, Color.FromRgb(48, 48, 54), 32, 7);
            _btnCheckPath.FontSize = 11.5;
            _btnCheckPath.FontWeight = FontWeights.Medium;
            _btnCheckPath.Click += delegate { ApplyManualPathCheck(); };
            Grid.SetColumn(_btnCheckPath, 4);
            manualRow.Children.Add(_btnCheckPath);

            manualStack.Children.Add(manualRow);

            _manualPathHint = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(ColRed),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(1, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            manualStack.Children.Add(_manualPathHint);

            manualBlock.Child = manualStack;
            section.Children.Add(manualBlock);

            // Option 2: Not installed -> pick target install dir & one-click install
            Border installBlock = new Border
            {
                Background = new SolidColorBrush(ColFillSubtle),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 12, 14, 12)
            };
            StackPanel installStack = new StackPanel();
            installStack.Children.Add(new TextBlock
            {
                Text = "一键安装",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextSecondary),
                Margin = new Thickness(1, 0, 0, 8)
            });

            Grid dirRow = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });

            TextBlock unusedPlaceholder;
            Grid installDirWrap = CreateFlatTextBox("选择安装目录", out _txtInstallDir, out unusedPlaceholder);
            _txtInstallDir.Text = GetSuggestedInstallDir();
            Grid.SetColumn(installDirWrap, 0);
            dirRow.Children.Add(installDirWrap);

            _btnBrowseInstallDir = CreateFlatButton("选择", ColSurface, ColTextSecondary, ColFillHover, 32, 7);
            _btnBrowseInstallDir.FontSize = 11.5;
            _btnBrowseInstallDir.BorderThickness = new Thickness(1);
            _btnBrowseInstallDir.BorderBrush = new SolidColorBrush(ColBorder);
            _btnBrowseInstallDir.Click += delegate { BrowseTargetInstallDir(); };
            Grid.SetColumn(_btnBrowseInstallDir, 2);
            dirRow.Children.Add(_btnBrowseInstallDir);
            installStack.Children.Add(dirRow);

            _btnInstallGitea = CreateFlatIconButton("下载并安装最新版", IconDownload,
                ColGreen, Colors.White, ColGreenHover, 38, 8.5, 12.5, FontWeights.SemiBold);
            _btnInstallGitea.HorizontalAlignment = HorizontalAlignment.Stretch;
            _btnInstallGitea.Click += delegate { StartOneClickInstall(); };
            installStack.Children.Add(_btnInstallGitea);

            // Progress panel
            _installProgressPanel = new StackPanel
            {
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid stageRow = new Grid();
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installStageText = new TextBlock
            {
                Text = "正在获取最新版本信息...",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColTextPrimary)
            };
            Grid.SetColumn(_installStageText, 0);
            stageRow.Children.Add(_installStageText);

            _installPercentText = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColGreenText)
            };
            Grid.SetColumn(_installPercentText, 1);
            stageRow.Children.Add(_installPercentText);
            _installProgressPanel.Children.Add(stageRow);

            _installBarTrack = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(ColBorder),
                Margin = new Thickness(0, 7, 0, 6),
                ClipToBounds = true
            };
            _installBarSlide = new TranslateTransform(0, 0);
            _installBarFill = new Border
            {
                Height = 4,
                Width = 0,
                CornerRadius = new CornerRadius(2),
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
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_installStatsText, 0);
            statsRow.Children.Add(_installStatsText);

            _btnCancelInstall = CreateFlatButton("取消", Colors.Transparent, ColRed, ColRedSoft, 22, 6);
            _btnCancelInstall.FontSize = 11;
            _btnCancelInstall.Padding = new Thickness(4, 0, 4, 0);
            _btnCancelInstall.Click += delegate { CancelOneClickInstall(); };
            Grid.SetColumn(_btnCancelInstall, 1);
            statsRow.Children.Add(_btnCancelInstall);
            _installProgressPanel.Children.Add(statsRow);
            installStack.Children.Add(_installProgressPanel);

            // Inline error banner
            _installErrorBanner = new Border
            {
                Background = new SolidColorBrush(ColRedSoft),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _installErrorText = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(ColRed),
                TextWrapping = TextWrapping.Wrap
            };
            _installErrorBanner.Child = _installErrorText;
            installStack.Children.Add(_installErrorBanner);

            installBlock.Child = installStack;
            section.Children.Add(installBlock);

            _btnCancelRelink = CreateFlatButton("返回控制台", ColFill, ColTextSecondary, ColFillHover, 30, 8);
            _btnCancelRelink.FontSize = 11.5;
            _btnCancelRelink.Margin = new Thickness(0, 12, 0, 0);
            _btnCancelRelink.Visibility = Visibility.Collapsed;
            _btnCancelRelink.Click += delegate { ExitManualRelinkMode(); };
            section.Children.Add(_btnCancelRelink);

            return section;
        }

        private Grid CreateFlatTextBox(string placeholder, out TextBox textBox, out TextBlock placeholderText)
        {
            Grid wrap = new Grid();
            Border bg = new Border
            {
                Background = new SolidColorBrush(ColSurface),
                BorderBrush = new SolidColorBrush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Height = 32
            };
            wrap.Children.Add(bg);

            TextBlock ph = new TextBlock
            {
                Text = placeholder,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextFaint),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0),
                IsHitTestVisible = false
            };
            wrap.Children.Add(ph);

            TextBox tb = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(9, 0, 9, 0),
                Height = 32
            };
            tb.TextChanged += delegate
            {
                ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            tb.GotFocus += delegate
            {
                bg.BorderBrush = new SolidColorBrush(ColGreen);
            };
            tb.LostFocus += delegate
            {
                bg.BorderBrush = new SolidColorBrush(ColBorder);
            };
            wrap.Children.Add(tb);

            textBox = tb;
            placeholderText = ph;
            return wrap;
        }

        private string GetSuggestedInstallDir()
        {
            if (!string.IsNullOrEmpty(_settings.GiteaDir))
                return _settings.GiteaDir;
            return _selfDir;
        }

        private StackPanel BuildHeroStatusSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };

            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel statusLine = new StackPanel { Orientation = Orientation.Horizontal };
            _heroDot = new Ellipse
            {
                Width = 8.5,
                Height = 8.5,
                Margin = new Thickness(0, 1, 9, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Fill = new SolidColorBrush(ColTextFaint)
            };
            statusLine.Children.Add(_heroDot);

            _heroStatusText = new TextBlock
            {
                Text = "未运行",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            statusLine.Children.Add(_heroStatusText);
            left.Children.Add(statusLine);

            StackPanel urlRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(17.5, 4, 0, 0),
                Cursor = Cursors.Hand
            };
            urlRow.MouseLeftButtonUp += delegate { OpenHomePage(); };
            _heroUrlText = new TextBlock
            {
                Text = _config.LocalUrl,
                FontSize = 12,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            urlRow.MouseEnter += delegate { _heroUrlText.Foreground = new SolidColorBrush(ColTextPrimary); };
            urlRow.MouseLeave += delegate { _heroUrlText.Foreground = new SolidColorBrush(ColTextMuted); };
            urlRow.Children.Add(_heroUrlText);

            UIElement linkIco = CreateVectorIcon(IconLinkMini, ColTextFaint, 11, 1.6);
            ((FrameworkElement)linkIco).Margin = new Thickness(4, 1, 0, 0);
            urlRow.Children.Add(linkIco);
            left.Children.Add(urlRow);

            Grid.SetColumn(left, 0);
            topRow.Children.Add(left);

            _heroRightRunning = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Visibility = Visibility.Collapsed
            };

            _heroModeBadge = new Border
            {
                Background = new SolidColorBrush(ColGreenSoft),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2.5, 8, 2.5),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _heroModeBadgeText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColGreenText)
            };
            _heroModeBadge.Child = _heroModeBadgeText;
            _heroRightRunning.Children.Add(_heroModeBadge);

            _heroPidUptimeText = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 5, 0, 0)
            };
            _heroRightRunning.Children.Add(_heroPidUptimeText);

            Grid.SetColumn(_heroRightRunning, 1);
            topRow.Children.Add(_heroRightRunning);

            section.Children.Add(topRow);

            _uninitBanner = new Border
            {
                Background = new SolidColorBrush(ColGreenSoft),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _uninitBannerText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColGreenText),
                TextWrapping = TextWrapping.Wrap
            };
            _uninitBanner.Child = _uninitBannerText;
            section.Children.Add(_uninitBanner);

            _warningBanner = new Border
            {
                Background = new SolidColorBrush(ColAmberSoft),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _warningText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColAmberText),
                TextWrapping = TextWrapping.Wrap
            };
            _warningBanner.Child = _warningText;
            section.Children.Add(_warningBanner);

            return section;
        }

        private StackPanel BuildControlSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(20, 14, 20, 14) };

            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98, GridUnitType.Pixel) });

            Border segTrack = new Border
            {
                Background = new SolidColorBrush(ColFill),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3)
            };
            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Pixel) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnBackground = CreateFlatButton("后台模式", ColSurface, ColTextPrimary, ColSurface, 34, 7.5);
            _btnBackground.FontWeight = FontWeights.SemiBold;
            _btnBackground.ToolTip = "仅选择并记住运行模式，点击右侧「启动」后生效";
            _btnBackground.Click += delegate { SelectPreferredMode(GiteaRunMode.Background); };
            Grid.SetColumn(_btnBackground, 0);
            segGrid.Children.Add(_btnBackground);

            _btnForeground = CreateFlatButton("前台模式", Colors.Transparent, ColTextMuted, ColFillHover, 34, 7.5);
            _btnForeground.FontWeight = FontWeights.Medium;
            _btnForeground.ToolTip = "仅选择并记住运行模式，点击右侧「启动」后生效";
            _btnForeground.Click += delegate { SelectPreferredMode(GiteaRunMode.Foreground); };
            Grid.SetColumn(_btnForeground, 2);
            segGrid.Children.Add(_btnForeground);

            segTrack.Child = segGrid;
            Grid.SetColumn(segTrack, 0);
            topRow.Children.Add(segTrack);

            _btnStartStop = CreateFlatIconButton("启动", IconPlay, ColGreen, Colors.White, ColGreenHover, 40, 10, 12.5, FontWeights.SemiBold);
            _btnStartStop.Click += delegate { OnStartStopClicked(); };
            Grid.SetColumn(_btnStartStop, 2);
            topRow.Children.Add(_btnStartStop);

            section.Children.Add(topRow);
            RefreshModeSelectorUi();

            Grid quickRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92, GridUnitType.Pixel) });

            _btnOpenWeb = CreateFlatIconButton("打开首页", IconExternal, ColFillSubtle, ColTextPrimary, ColFillHover, 32, 8, 12, FontWeights.Medium);
            _btnOpenWeb.Click += delegate { OpenHomePage(); };
            Grid.SetColumn(_btnOpenWeb, 0);
            quickRow.Children.Add(_btnOpenWeb);

            _btnRestart = CreateFlatIconButton("重启", IconRefresh, ColFillSubtle, ColTextSecondary, ColFillHover, 32, 8, 12, FontWeights.Medium);
            _btnRestart.Click += delegate { RestartCurrentModeAsync(); };
            Grid.SetColumn(_btnRestart, 2);
            quickRow.Children.Add(_btnRestart);

            _btnOpenDir = CreateFlatIconButton("打开目录", IconFolder, ColFillSubtle, ColTextSecondary, ColFillHover, 32, 8, 12, FontWeights.Medium);
            _btnOpenDir.Click += delegate { OpenAppDirectory(); };
            Grid.SetColumn(_btnOpenDir, 4);
            quickRow.Children.Add(_btnOpenDir);

            section.Children.Add(quickRow);
            return section;
        }

        private StackPanel BuildPerformanceSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(20, 14, 20, 14) };

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            header.Children.Add(new TextBlock
            {
                Text = "性能监控",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });

            _perfMetaText = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = new SolidColorBrush(ColTextFaint),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_perfMetaText, 1);
            header.Children.Add(_perfMetaText);
            section.Children.Add(header);

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22, GridUnitType.Pixel) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel cpuCol = CreateFlatMetricColumn("CPU", ColGreen, out _cpuValueText, out _cpuBarTrack, out _cpuBarFill, out _cpuChartCanvas);
            Grid.SetColumn(cpuCol, 0);
            grid.Children.Add(cpuCol);

            StackPanel memCol = CreateFlatMetricColumn("内存", ColBlue, out _memValueText, out _memBarTrack, out _memBarFill, out _memChartCanvas);
            Grid.SetColumn(memCol, 2);
            grid.Children.Add(memCol);

            section.Children.Add(grid);
            return section;
        }

        private StackPanel BuildSettingsSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(20, 12, 20, 14) };

            section.Children.Add(CreateSettingRow(
                "开机自启",
                "登录 Windows 后后台启动并驻留托盘",
                out _chkBootAutoStart));
            _chkBootAutoStart.Checked += ChkBootAutoStart_Changed;
            _chkBootAutoStart.Unchecked += ChkBootAutoStart_Changed;

            StackPanel row2 = CreateSettingRow(
                "启动时自启",
                "打开本软件时自动后台启动",
                out _chkAppAutoStart);
            row2.Margin = new Thickness(0, 11, 0, 0);
            section.Children.Add(row2);
            _chkAppAutoStart.Checked += ChkAppAutoStart_Changed;
            _chkAppAutoStart.Unchecked += ChkAppAutoStart_Changed;

            return section;
        }

        private Border BuildFooterStrip()
        {
            Border footer = new Border
            {
                Background = new SolidColorBrush(ColFooterBg),
                BorderBrush = new SolidColorBrush(ColHairline),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 15, 15),
                Padding = new Thickness(16, 9, 16, 9)
            };
            _footerNotice = new TextBlock
            {
                FontSize = 10.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            footer.Child = _footerNotice;
            return footer;
        }

        private Border CreateHairline()
        {
            return new Border { Height = 1, Background = new SolidColorBrush(ColHairline) };
        }

        private StackPanel CreateFlatMetricColumn(string label, Color accent, out TextBlock valueText, out Border barTrack, out Border barFill, out Canvas chartCanvas)
        {
            StackPanel col = new StackPanel();
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            top.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(ColTextMuted),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 2)
            });

            valueText = new TextBlock
            {
                Text = "—",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ColTextFaint),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(valueText, 1);
            top.Children.Add(valueText);
            col.Children.Add(top);

            barTrack = new Border
            {
                Height = 3.5,
                CornerRadius = new CornerRadius(1.75),
                Background = new SolidColorBrush(ColFill),
                Margin = new Thickness(0, 7, 0, 8),
                ClipToBounds = true
            };
            barFill = new Border
            {
                Height = 3.5,
                Width = 0,
                CornerRadius = new CornerRadius(1.75),
                Background = new SolidColorBrush(accent),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            barTrack.Child = barFill;
            col.Children.Add(barTrack);

            chartCanvas = new Canvas { Height = 28, ClipToBounds = true };
            col.Children.Add(chartCanvas);
            return col;
        }

        private StackPanel CreateSettingRow(string title, string description, out CheckBox toggle)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12.5,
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

            StackPanel wrap = new StackPanel();
            wrap.Children.Add(row);
            return wrap;
        }

        private CheckBox CreateToggleSwitch()
        {
            CheckBox cb = new CheckBox { Cursor = Cursors.Hand, Width = 38, Height = 20, FocusVisualStyle = null };

            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "track");
            track.SetValue(Border.WidthProperty, 38.0);
            track.SetValue(Border.HeightProperty, 20.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            track.SetValue(Border.BackgroundProperty, new SolidColorBrush(ColBorder));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Ellipse), "thumb");
            thumb.SetValue(Ellipse.WidthProperty, 14.0);
            thumb.SetValue(Ellipse.HeightProperty, 14.0);
            thumb.SetValue(Ellipse.FillProperty, Brushes.White);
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

        private Button CreateTextLinkButton(string text, Color fg, Color hoverFg)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(fg),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                VerticalAlignment = VerticalAlignment.Center
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            tpl.VisualTree = cp;
            btn.Template = tpl;
            btn.MouseEnter += delegate { btn.Foreground = new SolidColorBrush(hoverFg); };
            btn.MouseLeave += delegate { btn.Foreground = new SolidColorBrush(fg); };
            return btn;
        }

        private Button CreateWindowChromeButton(string iconPathData, Color fg, Color hoverFg, Color hoverBg, string tooltip)
        {
            Button btn = new Button
            {
                Width = 28,
                Height = 28,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                ToolTip = tooltip,
                Content = CreateVectorIcon(iconPathData, fg, 11.5, 1.55)
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger over = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(hoverBg), "bd"));
            tpl.Triggers.Add(over);

            Trigger down = new Trigger { Property = Button.IsPressedProperty, Value = true };
            down.Setters.Add(new Setter(Border.OpacityProperty, 0.78, "bd"));
            tpl.Triggers.Add(down);

            btn.Template = tpl;
            btn.MouseEnter += delegate { btn.Content = CreateVectorIcon(iconPathData, hoverFg, 11.5, 1.55); };
            btn.MouseLeave += delegate { btn.Content = CreateVectorIcon(iconPathData, fg, 11.5, 1.55); };
            return btn;
        }

        private Button CreateFlatButton(string text, Color bg, Color fg, Color hoverBg, double height, double cornerRadius)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                FontSize = 12.5,
                Foreground = new SolidColorBrush(fg),
                Background = new SolidColorBrush(bg),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Tag = new SolidColorBrush(hoverBg)
            };
            ApplyFlatButtonTemplate(btn, cornerRadius);
            return btn;
        }

        private Button CreateFlatIconButton(string text, string iconPathData, Color bg, Color fg, Color hoverBg,
            double height, double cornerRadius, double fontSize, FontWeight fontWeight)
        {
            Button btn = new Button
            {
                Height = height,
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = new SolidColorBrush(fg),
                Background = new SolidColorBrush(bg),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Tag = new SolidColorBrush(hoverBg)
            };
            SetFlatIconButtonContent(btn, text, iconPathData, fg);
            ApplyFlatButtonTemplate(btn, cornerRadius);
            return btn;
        }

        private void SetFlatIconButtonContent(Button btn, string text, string iconPathData, Color iconColor)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement ico = CreateVectorIcon(iconPathData, iconColor, 13, 1.6);
            ((FrameworkElement)ico).Margin = new Thickness(0, 0, 5.5, 0);
            sp.Children.Add(ico);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            btn.Content = sp;
        }

        private void ApplyFlatButtonTemplate(Button btn, double cornerRadius)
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
            pressedTrigger.Setters.Add(new Setter(Border.OpacityProperty, 0.82, "bd"));
            template.Triggers.Add(pressedTrigger);

            btn.Template = template;
        }

        private UIElement CreateVectorIcon(string pathData, Color color, double size, double strokeThickness)
        {
            Canvas canvas = new Canvas { Width = 16, Height = 16 };
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(color),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            return new Viewbox
            {
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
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
                _settings.Save(_selfDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存设置失败：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BrowseExistingGiteaExe()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Title = "选择已安装的 Gitea 可执行文件";
            dlg.Filter = "Gitea 可执行文件 (gitea*.exe)|gitea*.exe|所有程序 (*.exe)|*.exe";
            if (!string.IsNullOrEmpty(_config.AppDir) && Directory.Exists(_config.AppDir))
                dlg.InitialDirectory = _config.AppDir;
            else if (Directory.Exists(_selfDir))
                dlg.InitialDirectory = _selfDir;

            if (dlg.ShowDialog(this) == true)
            {
                _txtManualPath.Text = dlg.FileName;
                ApplyManualPathCheck();
            }
        }

        private void BrowseTargetInstallDir()
        {
            using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "选择 Gitea 的安装目录";
                dlg.ShowNewFolderButton = true;
                string cur = GiteaConfigInfo.CleanUserPath(_txtInstallDir.Text);
                if (!string.IsNullOrEmpty(cur) && Directory.Exists(cur))
                    dlg.SelectedPath = cur;
                else if (Directory.Exists(_selfDir))
                    dlg.SelectedPath = _selfDir;

                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    _txtInstallDir.Text = dlg.SelectedPath;
                    _installErrorBanner.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void ApplyManualPathCheck()
        {
            _manualPathHint.Visibility = Visibility.Collapsed;
            _installErrorBanner.Visibility = Visibility.Collapsed;

            string resolvedDir, resolvedExe, err;
            if (!GiteaConfigInfo.ResolveUserPath(_txtManualPath.Text, out resolvedDir, out resolvedExe, out err))
            {
                _manualPathHint.Text = err;
                _manualPathHint.Foreground = new SolidColorBrush(ColRed);
                _manualPathHint.Visibility = Visibility.Visible;
                return;
            }

            LinkGiteaAndEnterConsole(resolvedDir, resolvedExe);
        }

        private void LinkGiteaAndEnterConsole(string giteaDir, string giteaExe)
        {
            PersistLinkedGitea(giteaDir, giteaExe);
            _config = GiteaConfigInfo.Load(giteaDir, giteaExe);
            _manager.UpdateTarget(_config.AppDir, _config.ExePath);
            _inManualRelinkMode = false;
            _uiShowingInstalled = null;

            _cpuHistory.Clear();
            _memHistory.Clear();

            UpdateViewState();
            SyncSettingsControls();

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);
        }

        private void EnterManualRelinkMode()
        {
            if (_isBusy || _isInstalling) return;
            _inManualRelinkMode = true;
            _manualPathHint.Visibility = Visibility.Collapsed;
            _installErrorBanner.Visibility = Visibility.Collapsed;
            _txtManualPath.Text = _config.IsInstalled ? _config.AppDir : "";
            _txtInstallDir.Text = _config.IsInstalled ? _config.AppDir : GetSuggestedInstallDir();
            _uiShowingInstalled = null;
            UpdateViewState();
        }

        private void ExitManualRelinkMode()
        {
            _inManualRelinkMode = false;
            _uiShowingInstalled = null;
            UpdateViewState();
            if (_config.IsInstalled)
            {
                GiteaStatusSnapshot snap = _manager.GetSnapshot();
                _lastSnapshot = snap;
                ApplySnapshot(snap);
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            PerformInitialStartup();
        }

        public void StartHiddenForAutoStart()
        {
            if (!_config.IsInstalled)
            {
                this.Show();
                return;
            }
            _timer.Start();
            PerformInitialStartup();
        }

        private void PerformInitialStartup()
        {
            UpdateViewState();
            if (!_timer.IsEnabled) _timer.Start();

            if (!_config.IsInstalled)
                return;

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);

            bool shouldAutoStart = _isAutoStart || _settings.AutoStartGiteaOnAppLaunch;
            if (shouldAutoStart && !snap.IsRunning)
            {
                StartOrSwitchAsync(GiteaRunMode.Background, _isAutoStart);
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_isExiting || _isBusy || _isInstalling || _inManualRelinkMode) return;

            _configReloadTick++;
            if (_configReloadTick >= 3)
            {
                _configReloadTick = 0;
                if (_config.IsInstalled)
                {
                    GiteaConfigInfo refreshed = GiteaConfigInfo.Load(_config.AppDir, _config.ExePath);
                    if (!refreshed.IsInstalled)
                    {
                        string missingDir = _config.AppDir;
                        _config = refreshed;
                        _manualPathHint.Text = "原路径未再找到 Gitea：" + missingDir;
                        _manualPathHint.Foreground = new SolidColorBrush(ColRed);
                        _manualPathHint.Visibility = Visibility.Visible;
                        UpdateViewState();
                        return;
                    }
                    _config = refreshed;
                }
            }

            if (!_config.IsInstalled)
            {
                _notifyIcon.Visible = false;
                return;
            }

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);
        }

        private void UpdateViewState()
        {
            bool showConsole = _config.IsInstalled && !_inManualRelinkMode;
            if (_uiShowingInstalled.HasValue && _uiShowingInstalled.Value == showConsole)
            {
                UpdateHeaderMetadata(showConsole);
                return;
            }

            _uiShowingInstalled = showConsole;
            UpdateHeaderMetadata(showConsole);

            if (showConsole)
            {
                _installSection.Visibility = Visibility.Collapsed;
                _installedSections.Visibility = Visibility.Visible;
                _btnChangePath.Visibility = Visibility.Visible;
                _footerNotice.Text = "关闭窗口收进托盘 · 右键图标退出并停服";
                SyncSettingsControls();
            }
            else
            {
                _installSection.Visibility = Visibility.Visible;
                _installedSections.Visibility = Visibility.Collapsed;
                _btnChangePath.Visibility = Visibility.Collapsed;

                if (_inManualRelinkMode && _config.IsInstalled)
                {
                    _setupTitle.Text = "更改 Gitea 路径";
                    _setupDesc.Visibility = Visibility.Collapsed;
                    _btnCancelRelink.Visibility = Visibility.Visible;
                }
                else
                {
                    _setupTitle.Text = "未检测到 Gitea";
                    _setupDesc.Visibility = Visibility.Collapsed;
                    _btnCancelRelink.Visibility = Visibility.Collapsed;
                    _notifyIcon.Visible = false;
                }

                _footerNotice.Text = "关联后显示服务控制与自启设置";
            }
        }

        private void UpdateHeaderMetadata(bool showConsole)
        {
            if (showConsole)
            {
                _subtitleText.Text = _config.AppDir;
                if (!string.IsNullOrEmpty(_config.Version))
                {
                    _versionChipText.Text = "v" + _config.Version;
                    _versionChip.Visibility = Visibility.Visible;
                }
                else
                {
                    _versionChip.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _subtitleText.Text = _inManualRelinkMode && _config.IsInstalled
                    ? _config.AppDir
                    : "未关联";
                _versionChip.Visibility = Visibility.Collapsed;
            }
        }

        private void StartOneClickInstall()
        {
            if (_isInstalling) return;

            _installErrorBanner.Visibility = Visibility.Collapsed;
            _manualPathHint.Visibility = Visibility.Collapsed;

            string targetDir = GiteaConfigInfo.CleanUserPath(_txtInstallDir.Text);
            if (string.IsNullOrEmpty(targetDir))
            {
                ShowInstallError("请先填写或选择 Gitea 的安装目录。");
                return;
            }

            try
            {
                targetDir = System.IO.Path.GetFullPath(targetDir).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                if (!Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);
            }
            catch (Exception ex)
            {
                ShowInstallError("无法创建或访问该安装目录：" + ex.Message);
                return;
            }

            // If Gitea already exists in chosen install directory, link it instead of re-downloading
            string existingExe = GiteaConfigInfo.FindGiteaExe(targetDir);
            if (!string.IsNullOrEmpty(existingExe) && File.Exists(existingExe))
            {
                LinkGiteaAndEnterConsole(targetDir, existingExe);
                return;
            }

            _txtInstallDir.Text = targetDir;
            _isInstalling = true;
            _installer.ResetCancel();

            SetSetupControlsEnabled(false);
            _installProgressPanel.Visibility = Visibility.Visible;
            _btnCancelInstall.IsEnabled = true;
            _btnCancelInstall.Opacity = 1.0;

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

                string downloadedPath = _installer.DownloadRelease(release, targetDir, delegate(InstallProgressInfo info)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (info.IsIndeterminate)
                            SetInstallBarIndeterminate(info.StageText, "请稍候...");
                        else
                            SetInstallBarDeterminate(info.StageText, info.Percent, info.BytesReceived, info.TotalBytes, info.SpeedBytesPerSec);
                    }));
                }, out err);

                if (string.IsNullOrEmpty(downloadedPath))
                {
                    FinishInstallError(err);
                    return;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _btnCancelInstall.IsEnabled = false;
                    _btnCancelInstall.Opacity = 0.5;
                    SetInstallBarIndeterminate("下载完成，正在启动 Gitea 并打开向导...", "v" + release.Version);
                }));

                // Persist path immediately so GiteaDesk always remembers this install directory
                PersistLinkedGitea(targetDir, downloadedPath);
                GiteaConfigInfo newCfg = GiteaConfigInfo.Load(targetDir, downloadedPath);
                _manager.UpdateTarget(newCfg.AppDir, newCfg.ExePath);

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
                    SetSetupControlsEnabled(true);
                    _installProgressPanel.Visibility = Visibility.Collapsed;

                    _config = GiteaConfigInfo.Load(targetDir, downloadedPath);
                    _inManualRelinkMode = false;
                    _uiShowingInstalled = null;
                    UpdateViewState();

                    if (_config.IsInstalled)
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);

                        if (started) OpenHomePage();
                        else if (!string.IsNullOrEmpty(err))
                        {
                            MessageBox.Show("Gitea 已下载到 " + targetDir + "，但自动启动时出现提示：\n" + err,
                                "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }
                }));
            });
        }

        private void SetSetupControlsEnabled(bool enabled)
        {
            double op = enabled ? 1.0 : 0.55;
            _btnInstallGitea.IsEnabled = enabled;
            _btnInstallGitea.Opacity = op;
            _btnBrowseExe.IsEnabled = enabled;
            _btnCheckPath.IsEnabled = enabled;
            _btnBrowseInstallDir.IsEnabled = enabled;
            _txtManualPath.IsEnabled = enabled;
            _txtInstallDir.IsEnabled = enabled;
            _btnCancelRelink.IsEnabled = enabled;
        }

        private void ShowInstallError(string message)
        {
            _installErrorText.Text = message;
            _installErrorBanner.Visibility = Visibility.Visible;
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
                SetSetupControlsEnabled(true);
                _installProgressPanel.Visibility = Visibility.Collapsed;

                if (!string.IsNullOrEmpty(message) && message != "已取消下载。")
                {
                    ShowInstallError(message);
                }
            }));
        }

        private void SetInstallBarIndeterminate(string stage, string stats)
        {
            _installStageText.Text = stage;
            _installPercentText.Text = "";
            _installStatsText.Text = stats;

            double trackW = _installBarTrack.ActualWidth;
            if (trackW < 20) trackW = 340;

            if (!_installBarIndeterminateActive)
            {
                _installBarIndeterminateActive = true;
                _installBarFill.Width = Math.Max(56, trackW * 0.28);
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
            if (trackW < 20) trackW = 340;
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
            _heroUrlText.Text = "localhost:" + _config.HttpPort;
            SetFlatIconButtonContent(_btnOpenWeb, "打开首页 · :" + _config.HttpPort, IconExternal, ColTextPrimary);
            _menuOpenWeb.Text = "打开 Gitea 首页 (" + _config.LocalUrl + ")";

            if (!_config.ConfigExists)
            {
                _uninitBannerText.Text = snap.IsRunning
                    ? "尚未完成初次安装配置，点击「打开首页」即可进入向导。"
                    : "尚未完成初次安装配置，启动服务后打开首页即可完成设置。";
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

                _heroDot.Fill = new SolidColorBrush(ColGreenDot);
                _heroStatusText.Text = "运行中";

                _heroRightRunning.Visibility = Visibility.Visible;
                _heroPidUptimeText.Text = "PID " + snap.Pid + " · " + FormatUptime(snap.Uptime);
                _heroModeBadgeText.Text = snap.ModeLabel;

                _cpuHistory.Add(snap.CpuPercent);
                if (_cpuHistory.Count > MaxHistoryPoints) _cpuHistory.RemoveAt(0);
                _memHistory.Add(snap.WorkingSetMb);
                if (_memHistory.Count > MaxHistoryPoints) _memHistory.RemoveAt(0);

                _cpuValueText.Text = snap.CpuPercent.ToString("0.0") + "%";
                _cpuValueText.Foreground = new SolidColorBrush(ColTextPrimary);
                SetStaticProgressBar(_cpuBarTrack, _cpuBarFill, snap.CpuPercent, 100.0);

                _memValueText.Text = snap.WorkingSetMb.ToString("0.0") + " MB";
                _memValueText.Foreground = new SolidColorBrush(ColTextPrimary);
                double memMax = Math.Max(256.0, GetPeak(_memHistory) * 1.35);
                SetStaticProgressBar(_memBarTrack, _memBarFill, snap.WorkingSetMb, memMax);

                _perfMetaText.Text = string.Format("私有 {0:0.0} MB · {1} 线程 · {2} 句柄",
                    snap.PrivateMemMb, snap.ThreadCount, snap.HandleCount);
                _perfMetaText.Foreground = new SolidColorBrush(ColTextMuted);

                DrawSparkline(_cpuChartCanvas, _cpuHistory, Math.Max(10.0, GetPeak(_cpuHistory) * 1.25), ColGreen);
                DrawSparkline(_memChartCanvas, _memHistory, memMax, ColBlue);

                bool inFg = snap.Mode == GiteaRunMode.Foreground;
                RefreshModeSelectorUi();

                _btnStartStop.Background = new SolidColorBrush(ColRedSoft);
                _btnStartStop.Tag = new SolidColorBrush(ColRedHover);
                _btnStartStop.Foreground = new SolidColorBrush(ColRed);
                SetFlatIconButtonContent(_btnStartStop, "停止", IconStop, ColRed);
                _btnStartStop.IsEnabled = true;
                _btnStartStop.Opacity = 1.0;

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

                _heroDot.Fill = new SolidColorBrush(ColTextFaint);
                _heroStatusText.Text = "未运行";
                _heroRightRunning.Visibility = Visibility.Collapsed;

                _cpuHistory.Clear();
                _memHistory.Clear();
                _cpuValueText.Text = "—";
                _cpuValueText.Foreground = new SolidColorBrush(ColTextFaint);
                SetStaticProgressBar(_cpuBarTrack, _cpuBarFill, 0, 100);
                DrawSparkline(_cpuChartCanvas, _cpuHistory, 10, ColGreen);

                _memValueText.Text = "—";
                _memValueText.Foreground = new SolidColorBrush(ColTextFaint);
                SetStaticProgressBar(_memBarTrack, _memBarFill, 0, 100);
                DrawSparkline(_memChartCanvas, _memHistory, 100, ColBlue);

                _perfMetaText.Text = "";

                RefreshModeSelectorUi();

                _btnStartStop.Background = new SolidColorBrush(ColGreen);
                _btnStartStop.Tag = new SolidColorBrush(ColGreenHover);
                _btnStartStop.Foreground = new SolidColorBrush(Colors.White);
                SetFlatIconButtonContent(_btnStartStop, "启动", IconPlay, Colors.White);
                _btnStartStop.IsEnabled = true;
                _btnStartStop.Opacity = 1.0;

                _btnRestart.IsEnabled = false;
                _btnRestart.Opacity = 0.42;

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

        private void SetBusyState(string statusText)
        {
            _isBusy = true;
            _heroDot.Fill = new SolidColorBrush(ColAmberDot);
            _heroStatusText.Text = statusText;
            _btnBackground.IsEnabled = false;
            _btnForeground.IsEnabled = false;
            _btnStartStop.IsEnabled = false;
            _btnRestart.IsEnabled = false;
            _btnStartStop.Opacity = 0.55;
            _btnRestart.Opacity = 0.42;
            if (_notifyIcon.Visible)
            {
                UpdateTrayIcon(TrayIconState.Starting);
                _notifyIcon.Text = SafeTruncate("Gitea " + statusText, 60);
            }
        }

        private GiteaRunMode GetPreferredRunMode()
        {
            return string.Equals(_settings.PreferredMode, "foreground", StringComparison.OrdinalIgnoreCase)
                ? GiteaRunMode.Foreground
                : GiteaRunMode.Background;
        }

        private void SelectPreferredMode(GiteaRunMode mode)
        {
            if (_isBusy) return;
            _settings.PreferredMode = (mode == GiteaRunMode.Foreground) ? "foreground" : "background";
            try { _settings.Save(_selfDir); } catch { }
            RefreshModeSelectorUi();
        }

        private void RefreshModeSelectorUi()
        {
            if (_btnBackground == null || _btnForeground == null) return;
            bool bgSelected = GetPreferredRunMode() == GiteaRunMode.Background;

            UpdateFlatButton(_btnBackground, "后台模式",
                bgSelected ? ColSurface : Colors.Transparent,
                bgSelected ? ColTextPrimary : ColTextMuted,
                bgSelected ? ColSurface : ColFillHover);
            _btnBackground.FontWeight = bgSelected ? FontWeights.SemiBold : FontWeights.Medium;
            _btnBackground.BorderThickness = new Thickness(bgSelected ? 1 : 0);
            _btnBackground.BorderBrush = new SolidColorBrush(bgSelected ? ColBorder : Colors.Transparent);
            _btnBackground.IsEnabled = true;

            UpdateFlatButton(_btnForeground, "前台模式",
                !bgSelected ? ColSurface : Colors.Transparent,
                !bgSelected ? ColTextPrimary : ColTextMuted,
                !bgSelected ? ColSurface : ColFillHover);
            _btnForeground.FontWeight = !bgSelected ? FontWeights.SemiBold : FontWeights.Medium;
            _btnForeground.BorderThickness = new Thickness(!bgSelected ? 1 : 0);
            _btnForeground.BorderBrush = new SolidColorBrush(!bgSelected ? ColBorder : Colors.Transparent);
            _btnForeground.IsEnabled = true;

            // Hint on restart button if running mode differs from newly selected mode
            if (_btnRestart != null && _lastSnapshot != null && _lastSnapshot.IsRunning &&
                _lastSnapshot.Mode != GiteaRunMode.Unknown && _lastSnapshot.Mode != GetPreferredRunMode())
            {
                _btnRestart.ToolTip = "重启并应用新选择的" + (bgSelected ? "后台模式" : "前台模式");
            }
            else if (_btnRestart != null)
            {
                _btnRestart.ToolTip = "按当前选定模式重启 Gitea";
            }
        }

        private void OnStartStopClicked()
        {
            if (_isBusy) return;
            if (_lastSnapshot != null && _lastSnapshot.IsRunning)
            {
                StopGiteaAsync(false);
            }
            else
            {
                StartOrSwitchAsync(GetPreferredRunMode(), false);
            }
        }

        private void UpdateFlatButton(Button btn, string text, Color bg, Color fg, Color hoverBg)
        {
            btn.Content = text;
            btn.Background = new SolidColorBrush(bg);
            btn.Foreground = new SolidColorBrush(fg);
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

            canvas.Children.Add(new Line
            {
                X1 = 0, Y1 = h - 1, X2 = w, Y2 = h - 1,
                Stroke = new SolidColorBrush(ColHairline),
                StrokeThickness = 1
            });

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

            canvas.Children.Add(new Polygon
            {
                Points = fillPts,
                Fill = new SolidColorBrush(Color.FromArgb(26, strokeColor.R, strokeColor.G, strokeColor.B))
            });
            canvas.Children.Add(new Polyline
            {
                Points = linePts,
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round
            });
        }

        private double GetPeak(List<double> values)
        {
            double peak = 0;
            for (int i = 0; i < values.Count; i++)
                if (values[i] > peak) peak = values[i];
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
            StartOrSwitchAsync(GetPreferredRunMode(), false);
        }

        private void StartOrSwitchAsync(GiteaRunMode targetMode, bool silentBalloonOnFail)
        {
            if (_isBusy || _isInstalling) return;
            _config = GiteaConfigInfo.Load(_config.AppDir, _config.ExePath);
            if (!_config.IsInstalled)
            {
                UpdateViewState();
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
                StopGiteaAsync(true);
            else
                ExitAppCleanly();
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
                string dir = !string.IsNullOrEmpty(_config.AppDir) && Directory.Exists(_config.AppDir)
                    ? _config.AppDir
                    : _selfDir;
                Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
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

            if (!_isBusy && !_isInstalling && !_inManualRelinkMode)
            {
                if (_config.IsInstalled)
                {
                    _config = GiteaConfigInfo.Load(_config.AppDir, _config.ExePath);
                    UpdateViewState();
                    if (_config.IsInstalled)
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);
                    }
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
                if (_winIconBig != null) _winIconBig.Dispose();
                if (_winIconSmall != null) _winIconSmall.Dispose();
            }
            catch { }
            Application.Current.Shutdown();
        }

        private const int WM_SETICON = 0x0080;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
    }
}
