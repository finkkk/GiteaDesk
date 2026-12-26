using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace GiteaDesk
{
    /// <summary>
    /// 主窗口：负责无边框扁平界面布局、状态刷新、安装引导与服务启停编排。
    /// </summary>
    public class MainWindow : Window
    {
        private const int MaxHistoryPoints = 48;
        private const int WM_SETICON = 0x0080;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;

        private readonly string _selfDir;
        private readonly string _selfExePath;
        private readonly bool _isAutoStart;
        private readonly AppSettings _settings;
        private readonly GiteaManager _manager;
        private readonly GiteaInstaller _installer;
        private readonly TrayController _tray;
        private readonly DispatcherTimer _timer;

        private readonly List<double> _cpuHistory = new List<double>();
        private readonly List<double> _memHistory = new List<double>();

        private GiteaConfigInfo _config;
        private GiteaStatusSnapshot _lastSnapshot = new GiteaStatusSnapshot();
        private Drawing.Icon _winIconBig;
        private Drawing.Icon _winIconSmall;

        private bool _isBusy;
        private bool _isInstalling;
        private bool _isExiting;
        private bool _suppressSettingEvents;
        private bool _lastRunningState;
        private bool _forceTrayVisibleOnError;
        private bool _inManualRelinkMode;
        private bool? _uiShowingConsole;
        private int _configReloadTick;

        // 顶部栏
        private Border _versionChip;
        private TextBlock _versionChipText;
        private TextBlock _subtitleText;
        private Button _btnChangePath;

        // 引导视图（未关联或点击「更改」时显示）
        private StackPanel _setupSection;
        private TextBlock _setupTitle;
        private TextBox _txtManualPath;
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
        private bool _installBarIndeterminateActive;
        private TextBlock _installStatsText;
        private Button _btnCancelInstall;
        private Border _installErrorBanner;
        private TextBlock _installErrorText;
        private Button _btnCancelRelink;

        // 主控台视图（已关联时显示）
        private StackPanel _consoleSections;
        private Ellipse _heroDot;
        private TextBlock _heroStatusText;
        private TextBlock _heroUrlText;
        private StackPanel _heroRightRunning;
        private Border _heroModeBadge;
        private TextBlock _heroModeBadgeText;
        private TextBlock _heroPidUptimeText;
        private Border _uninitBanner;
        private TextBlock _uninitBannerText;
        private Border _warningBanner;
        private TextBlock _warningText;

        private Button _btnModeBg;
        private Button _btnModeFg;
        private Button _btnStartStop;
        private Button _btnOpenWeb;
        private Button _btnRestart;
        private Button _btnOpenDir;

        private TextBlock _perfMetaText;
        private TextBlock _cpuValueText;
        private Border _cpuBarTrack;
        private Border _cpuBarFill;
        private Canvas _cpuChartCanvas;
        private TextBlock _memValueText;
        private Border _memBarTrack;
        private Border _memBarFill;
        private Canvas _memChartCanvas;

        private CheckBox _chkBootAutoStart;
        private CheckBox _chkAppAutoStart;
        private TextBlock _footerNotice;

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
                _manager.UpdateTarget(_config.AppDir, _config.ExePath);

            _tray = new TrayController(
                ShowMainWindow,
                OpenHomePage,
                OnTraySwitchMode,
                delegate { StopGiteaAsync(false); },
                ExitAndStopService);

            InitWindowProperties();
            BuildUi();
            SyncSettingsControls();

            Closing += MainWindow_Closing;
            SourceInitialized += MainWindow_SourceInitialized;
            Loaded += MainWindow_Loaded;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += Timer_Tick;
        }

        #region 路径解析与窗口初始化

        /// <summary>
        /// 按优先级执行快速非递归发现：注册表已保存路径 → 程序同目录 → 轻检测（运行进程 / 系统服务 / PATH）。
        /// </summary>
        private GiteaConfigInfo ResolveInitialConfig(bool allowQuickProbe)
        {
            if (!string.IsNullOrEmpty(_settings.GiteaExePath) || !string.IsNullOrEmpty(_settings.GiteaDir))
            {
                GiteaConfigInfo saved = GiteaConfigInfo.Load(_settings.GiteaDir, _settings.GiteaExePath);
                if (saved.IsInstalled)
                {
                    if (!string.Equals(_settings.GiteaExePath, saved.ExePath, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(_settings.GiteaDir, saved.AppDir, StringComparison.OrdinalIgnoreCase))
                    {
                        PersistLinkedGitea(saved.AppDir, saved.ExePath);
                    }
                    return saved;
                }
            }

            GiteaConfigInfo local = GiteaConfigInfo.Load(_selfDir);
            if (local.IsInstalled)
                return local;

            if (allowQuickProbe)
            {
                string detectedExe = GiteaConfigInfo.QuickDetectInstalledExe(_selfExePath);
                if (!string.IsNullOrEmpty(detectedExe) && File.Exists(detectedExe))
                {
                    string detectedDir = System.IO.Path.GetDirectoryName(detectedExe);
                    GiteaConfigInfo probed = GiteaConfigInfo.Load(detectedDir, detectedExe);
                    if (probed.IsInstalled)
                    {
                        PersistLinkedGitea(probed.AppDir, probed.ExePath);
                        return probed;
                    }
                }
            }

            string fallbackDir = !string.IsNullOrEmpty(_settings.GiteaDir) ? _settings.GiteaDir : _selfDir;
            GiteaConfigInfo empty = GiteaConfigInfo.Load(fallbackDir);
            empty.IsInstalled = false;
            return empty;
        }

        private void PersistLinkedGitea(string giteaDir, string giteaExePath)
        {
            _settings.GiteaDir = giteaDir ?? "";
            _settings.GiteaExePath = giteaExePath ?? "";
            try { _settings.Save(_selfDir); } catch { }
        }

        private void InitWindowProperties()
        {
            Title = "GiteaDesk";
            Width = 468; // 440px 主体面板 + 左右各 14px 阴影留白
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
                // 单独生成高分屏大图与小图，避免 WPF 默认把 20px 小图同时塞给任务栏 ICON_BIG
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

        #endregion

        #region 界面构建

        private void BuildUi()
        {
            Grid outer = new Grid { Margin = new Thickness(14) };

            // 独立阴影层与内容层分离，确保圆角边缘锐利且无系统白框
            outer.Children.Add(new Border
            {
                Background = UiTheme.Brush(UiTheme.Surface),
                CornerRadius = new CornerRadius(16),
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(9, 9, 11),
                    BlurRadius = 20,
                    ShadowDepth = 4,
                    Opacity = 0.13
                }
            });

            Border shell = new Border
            {
                Background = UiTheme.Brush(UiTheme.Surface),
                BorderBrush = UiTheme.Brush(UiTheme.BorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16)
            };

            StackPanel stack = new StackPanel();
            stack.Children.Add(BuildTitleBar());
            stack.Children.Add(UiTheme.CreateHairline());

            _setupSection = BuildSetupSection();
            stack.Children.Add(_setupSection);

            _consoleSections = new StackPanel();
            _consoleSections.Children.Add(BuildHeroSection());
            _consoleSections.Children.Add(UiTheme.CreateHairline());
            _consoleSections.Children.Add(BuildControlSection());
            _consoleSections.Children.Add(UiTheme.CreateHairline());
            _consoleSections.Children.Add(BuildPerformanceSection());
            _consoleSections.Children.Add(UiTheme.CreateHairline());
            _consoleSections.Children.Add(BuildSettingsSection());
            stack.Children.Add(_consoleSections);

            stack.Children.Add(BuildFooterStrip());

            shell.Child = stack;
            outer.Children.Add(shell);
            Content = outer;
        }

        private UIElement BuildTitleBar()
        {
            Grid bar = new Grid
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(22, 14, 12, 12)
            };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.ClickCount == 1)
                {
                    try { DragMove(); } catch { }
                }
            };

            Image logo = new Image
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(0, 0, 11, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            try { logo.Source = UiTheme.CreateLogoBitmapSource(96, TrayIconState.Running); } catch { }
            Grid.SetColumn(logo, 0);
            bar.Children.Add(logo);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock
            {
                Text = "GiteaDesk",
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });

            _versionChip = new Border
            {
                Background = UiTheme.Brush(UiTheme.Fill),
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
                Foreground = UiTheme.Brush(UiTheme.TextSecondary)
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
                Text = "未关联",
                FontSize = 10.5,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 250,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_subtitleText, 0);
            subRow.Children.Add(_subtitleText);

            _btnChangePath = UiTheme.CreateTextLinkButton("· 更改", UiTheme.TextFaint, UiTheme.TextPrimary);
            _btnChangePath.Margin = new Thickness(5, 0, 0, 0);
            _btnChangePath.ToolTip = "更换 Gitea 路径";
            _btnChangePath.Visibility = Visibility.Collapsed;
            _btnChangePath.Click += delegate { EnterManualRelinkMode(); };
            Grid.SetColumn(_btnChangePath, 1);
            subRow.Children.Add(_btnChangePath);

            titleStack.Children.Add(subRow);
            Grid.SetColumn(titleStack, 1);
            bar.Children.Add(titleStack);

            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnMin = UiTheme.CreateWindowChromeButton(UiTheme.IconMin, UiTheme.TextMuted, UiTheme.TextPrimary, UiTheme.Fill, "最小化");
            btnMin.Margin = new Thickness(0, 0, 2, 0);
            btnMin.Click += delegate { WindowState = WindowState.Minimized; };
            winBtns.Children.Add(btnMin);

            Button btnClose = UiTheme.CreateWindowChromeButton(UiTheme.IconClose, UiTheme.TextMuted, UiTheme.Red, UiTheme.RedHover, "关闭");
            btnClose.Click += delegate { Close(); };
            winBtns.Children.Add(btnClose);

            Grid.SetColumn(winBtns, 2);
            bar.Children.Add(winBtns);
            return bar;
        }

        private StackPanel BuildSetupSection()
        {
            StackPanel section = new StackPanel
            {
                Margin = new Thickness(22, 22, 22, 22),
                Visibility = Visibility.Collapsed
            };

            // 与主界面保持统一左对齐网格，去除重复大图标
            _setupTitle = new TextBlock
            {
                Text = "未检测到 Gitea",
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.TextPrimary),
                Margin = new Thickness(0, 0, 0, 16)
            };
            section.Children.Add(_setupTitle);

            // 模块 1：手动关联已有路径
            Border manualBlock = new Border
            {
                Background = UiTheme.Brush(UiTheme.FillSubtle),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 13, 14, 13),
                Margin = new Thickness(0, 0, 0, 11)
            };
            StackPanel manualStack = new StackPanel();
            manualStack.Children.Add(CreateSubLabel("手动定位", new Thickness(1, 0, 0, 8)));

            Grid manualRow = new Grid();
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            manualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });

            Grid inputWrap = UiTheme.CreateFlatTextBox("目录或 gitea.exe 路径", out _txtManualPath);
            _txtManualPath.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) ApplyManualPathCheck();
            };
            Grid.SetColumn(inputWrap, 0);
            manualRow.Children.Add(inputWrap);

            _btnBrowseExe = UiTheme.CreateFlatButton("浏览", UiTheme.Surface, UiTheme.TextSecondary, UiTheme.FillHover, 33, 7);
            _btnBrowseExe.FontSize = 11.5;
            _btnBrowseExe.BorderThickness = new Thickness(1);
            _btnBrowseExe.BorderBrush = UiTheme.Brush(UiTheme.BorderColor);
            _btnBrowseExe.Click += delegate { BrowseExistingGiteaExe(); };
            Grid.SetColumn(_btnBrowseExe, 2);
            manualRow.Children.Add(_btnBrowseExe);

            _btnCheckPath = UiTheme.CreateFlatButton("关联", UiTheme.TextPrimary, Colors.White, Color.FromRgb(48, 48, 54), 33, 7);
            _btnCheckPath.FontSize = 11.5;
            _btnCheckPath.FontWeight = FontWeights.Medium;
            _btnCheckPath.Click += delegate { ApplyManualPathCheck(); };
            Grid.SetColumn(_btnCheckPath, 4);
            manualRow.Children.Add(_btnCheckPath);
            manualStack.Children.Add(manualRow);

            _manualPathHint = new TextBlock
            {
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.Red),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(1, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            manualStack.Children.Add(_manualPathHint);
            manualBlock.Child = manualStack;
            section.Children.Add(manualBlock);

            // 模块 2：指定安装目录并一键下载官方最新版
            Border installBlock = new Border
            {
                Background = UiTheme.Brush(UiTheme.FillSubtle),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 13, 14, 13)
            };
            StackPanel installStack = new StackPanel();
            installStack.Children.Add(CreateSubLabel("一键安装", new Thickness(1, 0, 0, 8)));

            Grid dirRow = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Pixel) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52, GridUnitType.Pixel) });

            Grid installDirWrap = UiTheme.CreateFlatTextBox("选择安装目录", out _txtInstallDir);
            _txtInstallDir.Text = GetSuggestedInstallDir();
            Grid.SetColumn(installDirWrap, 0);
            dirRow.Children.Add(installDirWrap);

            _btnBrowseInstallDir = UiTheme.CreateFlatButton("选择", UiTheme.Surface, UiTheme.TextSecondary, UiTheme.FillHover, 33, 7);
            _btnBrowseInstallDir.FontSize = 11.5;
            _btnBrowseInstallDir.BorderThickness = new Thickness(1);
            _btnBrowseInstallDir.BorderBrush = UiTheme.Brush(UiTheme.BorderColor);
            _btnBrowseInstallDir.Click += delegate { BrowseTargetInstallDir(); };
            Grid.SetColumn(_btnBrowseInstallDir, 2);
            dirRow.Children.Add(_btnBrowseInstallDir);
            installStack.Children.Add(dirRow);

            _btnInstallGitea = UiTheme.CreateFlatButton("下载并安装最新版", UiTheme.Green, Colors.White, UiTheme.GreenHover, 38, 8.5);
            _btnInstallGitea.FontWeight = FontWeights.SemiBold;
            _btnInstallGitea.HorizontalAlignment = HorizontalAlignment.Stretch;
            _btnInstallGitea.Click += delegate { StartOneClickInstall(); };
            installStack.Children.Add(_btnInstallGitea);

            _installProgressPanel = BuildInstallProgressPanel();
            installStack.Children.Add(_installProgressPanel);

            _installErrorBanner = new Border
            {
                Background = UiTheme.Brush(UiTheme.RedSoft),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _installErrorText = new TextBlock
            {
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.Red),
                TextWrapping = TextWrapping.Wrap
            };
            _installErrorBanner.Child = _installErrorText;
            installStack.Children.Add(_installErrorBanner);

            installBlock.Child = installStack;
            section.Children.Add(installBlock);

            _btnCancelRelink = UiTheme.CreateFlatButton("返回控制台", UiTheme.Fill, UiTheme.TextSecondary, UiTheme.FillHover, 32, 8);
            _btnCancelRelink.FontSize = 11.5;
            _btnCancelRelink.Margin = new Thickness(0, 12, 0, 0);
            _btnCancelRelink.Visibility = Visibility.Collapsed;
            _btnCancelRelink.Click += delegate { ExitManualRelinkMode(); };
            section.Children.Add(_btnCancelRelink);

            return section;
        }

        private StackPanel BuildInstallProgressPanel()
        {
            StackPanel panel = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };

            Grid stageRow = new Grid();
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installStageText = new TextBlock
            {
                Text = "正在获取最新版本信息...",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = UiTheme.Brush(UiTheme.TextPrimary)
            };
            Grid.SetColumn(_installStageText, 0);
            stageRow.Children.Add(_installStageText);

            _installPercentText = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.GreenText)
            };
            Grid.SetColumn(_installPercentText, 1);
            stageRow.Children.Add(_installPercentText);
            panel.Children.Add(stageRow);

            _installBarTrack = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = UiTheme.Brush(UiTheme.BorderColor),
                Margin = new Thickness(0, 7, 0, 6),
                ClipToBounds = true
            };
            _installBarSlide = new TranslateTransform(0, 0);
            _installBarFill = new Border
            {
                Height = 4,
                Width = 0,
                CornerRadius = new CornerRadius(2),
                Background = UiTheme.Brush(UiTheme.Green),
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = _installBarSlide
            };
            _installBarTrack.Child = _installBarFill;
            panel.Children.Add(_installBarTrack);

            Grid statsRow = new Grid();
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installStatsText = new TextBlock
            {
                Text = "正在连接 dl.gitea.com ...",
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_installStatsText, 0);
            statsRow.Children.Add(_installStatsText);

            _btnCancelInstall = UiTheme.CreateFlatButton("取消", Colors.Transparent, UiTheme.Red, UiTheme.RedSoft, 22, 6);
            _btnCancelInstall.FontSize = 11;
            _btnCancelInstall.Padding = new Thickness(4, 0, 4, 0);
            _btnCancelInstall.Click += delegate { CancelOneClickInstall(); };
            Grid.SetColumn(_btnCancelInstall, 1);
            statsRow.Children.Add(_btnCancelInstall);
            panel.Children.Add(statsRow);

            return panel;
        }

        private StackPanel BuildHeroSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(22, 17, 22, 16) };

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
                Fill = UiTheme.Brush(UiTheme.TextFaint)
            };
            statusLine.Children.Add(_heroDot);

            _heroStatusText = new TextBlock
            {
                Text = "未运行",
                FontSize = 20.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            statusLine.Children.Add(_heroStatusText);
            left.Children.Add(statusLine);

            _heroUrlText = new TextBlock
            {
                Text = _config.LocalUrl,
                FontSize = 12,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                Margin = new Thickness(17.5, 4, 0, 0),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _heroUrlText.MouseEnter += delegate { _heroUrlText.Foreground = UiTheme.Brush(UiTheme.TextPrimary); };
            _heroUrlText.MouseLeave += delegate { _heroUrlText.Foreground = UiTheme.Brush(UiTheme.TextMuted); };
            _heroUrlText.MouseLeftButtonUp += delegate { OpenHomePage(); };
            left.Children.Add(_heroUrlText);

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
                Background = UiTheme.Brush(UiTheme.GreenSoft),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2.5, 8, 2.5),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _heroModeBadgeText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = UiTheme.Brush(UiTheme.GreenText)
            };
            _heroModeBadge.Child = _heroModeBadgeText;
            _heroRightRunning.Children.Add(_heroModeBadge);

            _heroPidUptimeText = new TextBlock
            {
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 5, 0, 0)
            };
            _heroRightRunning.Children.Add(_heroPidUptimeText);
            Grid.SetColumn(_heroRightRunning, 1);
            topRow.Children.Add(_heroRightRunning);

            section.Children.Add(topRow);

            _uninitBanner = CreateNoticeBanner(UiTheme.GreenSoft, UiTheme.GreenText, out _uninitBannerText);
            section.Children.Add(_uninitBanner);

            _warningBanner = CreateNoticeBanner(UiTheme.AmberSoft, UiTheme.AmberText, out _warningText);
            section.Children.Add(_warningBanner);

            return section;
        }

        private StackPanel BuildControlSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(22, 14, 22, 14) };

            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94, GridUnitType.Pixel) });

            Border segTrack = new Border
            {
                Background = UiTheme.Brush(UiTheme.Fill),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3)
            };
            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Pixel) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnModeBg = UiTheme.CreateFlatButton("后台模式", UiTheme.Surface, UiTheme.TextPrimary, UiTheme.Surface, 34, 7.5);
            _btnModeBg.ToolTip = "选择并记住运行模式，点击右侧「启动」后生效";
            _btnModeBg.Click += delegate { SelectPreferredMode(GiteaRunMode.Background); };
            Grid.SetColumn(_btnModeBg, 0);
            segGrid.Children.Add(_btnModeBg);

            _btnModeFg = UiTheme.CreateFlatButton("前台模式", Colors.Transparent, UiTheme.TextMuted, UiTheme.FillHover, 34, 7.5);
            _btnModeFg.ToolTip = "选择并记住运行模式，点击右侧「启动」后生效";
            _btnModeFg.Click += delegate { SelectPreferredMode(GiteaRunMode.Foreground); };
            Grid.SetColumn(_btnModeFg, 2);
            segGrid.Children.Add(_btnModeFg);

            segTrack.Child = segGrid;
            Grid.SetColumn(segTrack, 0);
            topRow.Children.Add(segTrack);

            _btnStartStop = UiTheme.CreateFlatButton("启动", UiTheme.Green, Colors.White, UiTheme.GreenHover, 40, 10);
            _btnStartStop.FontWeight = FontWeights.SemiBold;
            _btnStartStop.Click += delegate { OnStartStopClicked(); };
            Grid.SetColumn(_btnStartStop, 2);
            topRow.Children.Add(_btnStartStop);
            section.Children.Add(topRow);

            // 纯文字快捷操作行，清爽无多余图标
            Grid quickRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Pixel) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84, GridUnitType.Pixel) });

            _btnOpenWeb = UiTheme.CreateFlatButton("打开首页", UiTheme.FillSubtle, UiTheme.TextPrimary, UiTheme.FillHover, 32, 8);
            _btnOpenWeb.FontSize = 12;
            _btnOpenWeb.FontWeight = FontWeights.Medium;
            _btnOpenWeb.Click += delegate { OpenHomePage(); };
            Grid.SetColumn(_btnOpenWeb, 0);
            quickRow.Children.Add(_btnOpenWeb);

            _btnRestart = UiTheme.CreateFlatButton("重启", UiTheme.FillSubtle, UiTheme.TextSecondary, UiTheme.FillHover, 32, 8);
            _btnRestart.FontSize = 12;
            _btnRestart.FontWeight = FontWeights.Medium;
            _btnRestart.Click += delegate { RestartSelectedModeAsync(); };
            Grid.SetColumn(_btnRestart, 2);
            quickRow.Children.Add(_btnRestart);

            _btnOpenDir = UiTheme.CreateFlatButton("打开目录", UiTheme.FillSubtle, UiTheme.TextSecondary, UiTheme.FillHover, 32, 8);
            _btnOpenDir.FontSize = 12;
            _btnOpenDir.FontWeight = FontWeights.Medium;
            _btnOpenDir.Click += delegate { OpenAppDirectory(); };
            Grid.SetColumn(_btnOpenDir, 4);
            quickRow.Children.Add(_btnOpenDir);

            section.Children.Add(quickRow);
            RefreshModeSelectorUi();
            return section;
        }

        private StackPanel BuildPerformanceSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(22, 13, 22, 14) };

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            header.Children.Add(new TextBlock
            {
                Text = "性能监控",
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });

            _perfMetaText = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.TextFaint),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_perfMetaText, 1);
            header.Children.Add(_perfMetaText);
            section.Children.Add(header);

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24, GridUnitType.Pixel) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel cpuCol = CreateMetricColumn("CPU", UiTheme.Green, out _cpuValueText, out _cpuBarTrack, out _cpuBarFill, out _cpuChartCanvas);
            Grid.SetColumn(cpuCol, 0);
            grid.Children.Add(cpuCol);

            StackPanel memCol = CreateMetricColumn("内存", UiTheme.Blue, out _memValueText, out _memBarTrack, out _memBarFill, out _memChartCanvas);
            Grid.SetColumn(memCol, 2);
            grid.Children.Add(memCol);

            section.Children.Add(grid);
            return section;
        }

        private StackPanel BuildSettingsSection()
        {
            StackPanel section = new StackPanel { Margin = new Thickness(22, 13, 22, 15) };

            section.Children.Add(CreateSettingRow("开机自启", "登录 Windows 后后台启动并驻留托盘", out _chkBootAutoStart));
            _chkBootAutoStart.Checked += ChkBootAutoStart_Changed;
            _chkBootAutoStart.Unchecked += ChkBootAutoStart_Changed;

            Grid row2 = CreateSettingRow("启动时自启", "打开本软件时自动后台启动", out _chkAppAutoStart);
            row2.Margin = new Thickness(0, 12, 0, 0);
            section.Children.Add(row2);
            _chkAppAutoStart.Checked += ChkAppAutoStart_Changed;
            _chkAppAutoStart.Unchecked += ChkAppAutoStart_Changed;

            return section;
        }

        private Border BuildFooterStrip()
        {
            Border footer = new Border
            {
                Background = UiTheme.Brush(UiTheme.FooterBg),
                BorderBrush = UiTheme.Brush(UiTheme.Hairline),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 15, 15),
                Padding = new Thickness(16, 9, 16, 9)
            };
            _footerNotice = new TextBlock
            {
                FontSize = 10.5,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            footer.Child = _footerNotice;
            return footer;
        }

        private static TextBlock CreateSubLabel(string text, Thickness margin)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.TextSecondary),
                Margin = margin
            };
        }

        private static Border CreateNoticeBanner(Color bg, Color fg, out TextBlock textBlock)
        {
            Border b = new Border
            {
                Background = UiTheme.Brush(bg),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };
            textBlock = new TextBlock
            {
                FontSize = 11.5,
                Foreground = UiTheme.Brush(fg),
                TextWrapping = TextWrapping.Wrap
            };
            b.Child = textBlock;
            return b;
        }

        private static StackPanel CreateMetricColumn(string label, Color accent, out TextBlock valueText, out Border barTrack, out Border barFill, out Canvas chartCanvas)
        {
            StackPanel col = new StackPanel();
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            top.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 2)
            });

            valueText = new TextBlock
            {
                Text = "—",
                FontSize = 18.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.TextFaint),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(valueText, 1);
            top.Children.Add(valueText);
            col.Children.Add(top);

            barTrack = new Border
            {
                Height = 3.5,
                CornerRadius = new CornerRadius(1.75),
                Background = UiTheme.Brush(UiTheme.Fill),
                Margin = new Thickness(0, 7, 0, 8),
                ClipToBounds = true
            };
            barFill = new Border
            {
                Height = 3.5,
                Width = 0,
                CornerRadius = new CornerRadius(1.75),
                Background = UiTheme.Brush(accent),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            barTrack.Child = barFill;
            col.Children.Add(barTrack);

            chartCanvas = new Canvas { Height = 28, ClipToBounds = true };
            col.Children.Add(chartCanvas);
            return col;
        }

        private static Grid CreateSettingRow(string title, string description, out CheckBox toggle)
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
                Foreground = UiTheme.Brush(UiTheme.TextPrimary)
            });
            textStack.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 11,
                Foreground = UiTheme.Brush(UiTheme.TextMuted),
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(textStack, 0);
            row.Children.Add(textStack);

            toggle = UiTheme.CreateToggleSwitch();
            toggle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);
            return row;
        }

        #endregion

        #region 设置与路径关联

        private string GetSuggestedInstallDir()
        {
            return !string.IsNullOrEmpty(_settings.GiteaDir) ? _settings.GiteaDir : _selfDir;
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
            try
            {
                AppSettings.SetBootAutoStart(_selfExePath, _chkBootAutoStart.IsChecked == true);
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
            try { _settings.Save(_selfDir); }
            catch (Exception ex)
            {
                MessageBox.Show("保存设置失败：" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            if (_btnModeBg == null || _btnModeFg == null) return;
            bool bgSelected = GetPreferredRunMode() == GiteaRunMode.Background;

            ApplySegmentStyle(_btnModeBg, bgSelected);
            ApplySegmentStyle(_btnModeFg, !bgSelected);

            if (_btnRestart != null)
            {
                bool differs = _lastSnapshot != null && _lastSnapshot.IsRunning &&
                               _lastSnapshot.Mode != GiteaRunMode.Unknown &&
                               _lastSnapshot.Mode != GetPreferredRunMode();
                _btnRestart.ToolTip = differs
                    ? ("重启并应用新选择的" + (bgSelected ? "后台模式" : "前台模式"))
                    : "按当前所选模式重启 Gitea";
            }
        }

        private static void ApplySegmentStyle(Button btn, bool selected)
        {
            string label = btn.Content as string ?? "";
            UiTheme.UpdateFlatButton(btn, label,
                selected ? UiTheme.Surface : Colors.Transparent,
                selected ? UiTheme.TextPrimary : UiTheme.TextMuted,
                selected ? UiTheme.Surface : UiTheme.FillHover);
            btn.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Medium;
            btn.BorderThickness = new Thickness(selected ? 1 : 0);
            btn.BorderBrush = UiTheme.Brush(selected ? UiTheme.BorderColor : Colors.Transparent);
            btn.IsEnabled = true;
        }

        private void BrowseExistingGiteaExe()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择已安装的 Gitea 可执行文件",
                Filter = "Gitea 可执行文件 (gitea*.exe)|gitea*.exe|所有程序 (*.exe)|*.exe"
            };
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
            _uiShowingConsole = null;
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
            _uiShowingConsole = null;
            UpdateViewState();
        }

        private void ExitManualRelinkMode()
        {
            _inManualRelinkMode = false;
            _uiShowingConsole = null;
            UpdateViewState();
            if (_config.IsInstalled)
            {
                GiteaStatusSnapshot snap = _manager.GetSnapshot();
                _lastSnapshot = snap;
                ApplySnapshot(snap);
            }
        }

        #endregion

        #region 一键下载安装

        private void StartOneClickInstall()
        {
            if (_isInstalling) return;
            _installErrorBanner.Visibility = Visibility.Collapsed;
            _manualPathHint.Visibility = Visibility.Collapsed;

            string targetDir = GiteaConfigInfo.CleanUserPath(_txtInstallDir.Text);
            if (string.IsNullOrEmpty(targetDir))
            {
                ShowInstallError("请先填写或选择安装目录。");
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
                ShowInstallError("无法创建或访问该目录：" + ex.Message);
                return;
            }

            // 若目标目录已存在 Gitea 可执行文件，直接关联而不重复下载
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
            SetInstallBarIndeterminate("正在查询官方最新版本...", "连接 dl.gitea.com ...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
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
                    SetInstallBarIndeterminate("正在启动 Gitea 并打开向导...", "v" + release.Version);
                }));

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
                    _uiShowingConsole = null;
                    UpdateViewState();

                    if (_config.IsInstalled)
                    {
                        GiteaStatusSnapshot snap = _manager.GetSnapshot();
                        _lastSnapshot = snap;
                        ApplySnapshot(snap);

                        if (started) OpenHomePage();
                        else if (!string.IsNullOrEmpty(err))
                            MessageBox.Show("Gitea 已下载完成，但自动启动时出现提示：\n" + err, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                    ShowInstallError(message);
            }));
        }

        private void SetInstallBarIndeterminate(string stage, string stats)
        {
            _installStageText.Text = stage;
            _installPercentText.Text = "";
            _installStatsText.Text = stats;

            double trackW = _installBarTrack.ActualWidth < 20 ? 340 : _installBarTrack.ActualWidth;
            if (!_installBarIndeterminateActive)
            {
                _installBarIndeterminateActive = true;
                _installBarFill.Width = Math.Max(56, trackW * 0.28);
                DoubleAnimation anim = new DoubleAnimation(-_installBarFill.Width, trackW, TimeSpan.FromSeconds(1.15))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                };
                _installBarSlide.BeginAnimation(TranslateTransform.XProperty, anim);
            }
        }

        private void SetInstallBarDeterminate(string stage, double percent, long received, long total, double speed)
        {
            StopInstallBarAnimation();
            _installStageText.Text = stage;
            _installPercentText.Text = percent.ToString("0") + "%";

            double trackW = _installBarTrack.ActualWidth < 20 ? 340 : _installBarTrack.ActualWidth;
            _installBarFill.Width = Math.Max(4, trackW * (Math.Max(0, Math.Min(100, percent)) / 100.0));
            _installStatsText.Text = string.Format("{0:0.0} MB / {1:0.0} MB · {2:0.0} MB/s",
                received / 1048576.0, total / 1048576.0, speed / 1048576.0);
        }

        private void StopInstallBarAnimation()
        {
            if (!_installBarIndeterminateActive) return;
            _installBarIndeterminateActive = false;
            _installBarSlide.BeginAnimation(TranslateTransform.XProperty, null);
            _installBarSlide.X = 0;
        }

        #endregion

        #region 生命周期、定时刷新与服务控制

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            PerformInitialStartup();
        }

        public void StartHiddenForAutoStart()
        {
            // 未关联 Gitea 时不空挂后台，直接弹出引导页
            if (!_config.IsInstalled)
            {
                Show();
                return;
            }
            _timer.Start();
            PerformInitialStartup();
        }

        private void PerformInitialStartup()
        {
            UpdateViewState();
            if (!_timer.IsEnabled) _timer.Start();
            if (!_config.IsInstalled) return;

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);

            bool shouldAutoStart = _isAutoStart || _settings.AutoStartGiteaOnAppLaunch;
            if (shouldAutoStart && !snap.IsRunning)
                StartOrSwitchAsync(GiteaRunMode.Background, _isAutoStart);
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
                        _manualPathHint.Visibility = Visibility.Visible;
                        UpdateViewState();
                        return;
                    }
                    _config = refreshed;
                }
            }

            if (!_config.IsInstalled)
            {
                _tray.Visible = false;
                return;
            }

            GiteaStatusSnapshot snap = _manager.GetSnapshot();
            _lastSnapshot = snap;
            ApplySnapshot(snap);
        }

        private void UpdateViewState()
        {
            bool showConsole = _config.IsInstalled && !_inManualRelinkMode;
            if (_uiShowingConsole.HasValue && _uiShowingConsole.Value == showConsole)
            {
                UpdateHeaderMetadata(showConsole);
                return;
            }

            _uiShowingConsole = showConsole;
            UpdateHeaderMetadata(showConsole);

            if (showConsole)
            {
                _setupSection.Visibility = Visibility.Collapsed;
                _consoleSections.Visibility = Visibility.Visible;
                _btnChangePath.Visibility = Visibility.Visible;
                _footerNotice.Text = "关闭窗口收进托盘 · 右键图标退出并停服";
                SyncSettingsControls();
            }
            else
            {
                _setupSection.Visibility = Visibility.Visible;
                _consoleSections.Visibility = Visibility.Collapsed;
                _btnChangePath.Visibility = Visibility.Collapsed;
                _setupTitle.Text = _inManualRelinkMode && _config.IsInstalled ? "更改 Gitea 路径" : "未检测到 Gitea";
                _btnCancelRelink.Visibility = _inManualRelinkMode && _config.IsInstalled ? Visibility.Visible : Visibility.Collapsed;
                if (!_inManualRelinkMode) _tray.Visible = false;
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
                _subtitleText.Text = _inManualRelinkMode && _config.IsInstalled ? _config.AppDir : "未关联";
                _versionChip.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplySnapshot(GiteaStatusSnapshot snap)
        {
            _heroUrlText.Text = "localhost:" + _config.HttpPort;

            if (!_config.ConfigExists)
            {
                _uninitBannerText.Text = snap.IsRunning
                    ? "尚未完成初次配置，点击「打开首页」进入安装向导。"
                    : "尚未完成初次配置，启动后打开首页即可完成设置。";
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

                _heroDot.Fill = UiTheme.Brush(UiTheme.GreenDot);
                _heroStatusText.Text = "运行中";
                _heroRightRunning.Visibility = Visibility.Visible;
                _heroModeBadgeText.Text = snap.ModeLabel;
                _heroPidUptimeText.Text = "PID " + snap.Pid + " · " + FormatUptime(snap.Uptime);

                _cpuHistory.Add(snap.CpuPercent);
                if (_cpuHistory.Count > MaxHistoryPoints) _cpuHistory.RemoveAt(0);
                _memHistory.Add(snap.WorkingSetMb);
                if (_memHistory.Count > MaxHistoryPoints) _memHistory.RemoveAt(0);

                _cpuValueText.Text = snap.CpuPercent.ToString("0.0") + "%";
                _cpuValueText.Foreground = UiTheme.Brush(UiTheme.TextPrimary);
                SetBarFill(_cpuBarTrack, _cpuBarFill, snap.CpuPercent, 100.0);

                double memMax = Math.Max(256.0, GetPeak(_memHistory) * 1.35);
                _memValueText.Text = snap.WorkingSetMb.ToString("0.0") + " MB";
                _memValueText.Foreground = UiTheme.Brush(UiTheme.TextPrimary);
                SetBarFill(_memBarTrack, _memBarFill, snap.WorkingSetMb, memMax);

                _perfMetaText.Text = string.Format("私有 {0:0.0} MB · {1} 线程 · {2} 句柄",
                    snap.PrivateMemMb, snap.ThreadCount, snap.HandleCount);
                _perfMetaText.Foreground = UiTheme.Brush(UiTheme.TextMuted);

                DrawSparkline(_cpuChartCanvas, _cpuHistory, Math.Max(10.0, GetPeak(_cpuHistory) * 1.25), UiTheme.Green);
                DrawSparkline(_memChartCanvas, _memHistory, memMax, UiTheme.Blue);

                RefreshModeSelectorUi();
                UiTheme.UpdateFlatButton(_btnStartStop, "停止", UiTheme.RedSoft, UiTheme.Red, UiTheme.RedHover);
                _btnStartStop.IsEnabled = true;
                _btnStartStop.Opacity = 1.0;
                _btnRestart.IsEnabled = true;
                _btnRestart.Opacity = 1.0;

                string tip = string.Format("Gitea 运行中 · :{0} · CPU {1:0.0}% · {2:0}MB",
                    _config.HttpPort, snap.CpuPercent, snap.WorkingSetMb);
                _tray.SetState(TrayIconState.Running, tip);
                _tray.UpdateRunningMenu(_config.LocalUrl, snap.Mode == GiteaRunMode.Foreground);
                _tray.Visible = true;
            }
            else
            {
                bool wasRunning = _lastRunningState;
                _lastRunningState = false;

                _heroDot.Fill = UiTheme.Brush(UiTheme.TextFaint);
                _heroStatusText.Text = "未运行";
                _heroRightRunning.Visibility = Visibility.Collapsed;

                _cpuHistory.Clear();
                _memHistory.Clear();
                _cpuValueText.Text = "—";
                _cpuValueText.Foreground = UiTheme.Brush(UiTheme.TextFaint);
                SetBarFill(_cpuBarTrack, _cpuBarFill, 0, 100);
                DrawSparkline(_cpuChartCanvas, _cpuHistory, 10, UiTheme.Green);

                _memValueText.Text = "—";
                _memValueText.Foreground = UiTheme.Brush(UiTheme.TextFaint);
                SetBarFill(_memBarTrack, _memBarFill, 0, 100);
                DrawSparkline(_memChartCanvas, _memHistory, 100, UiTheme.Blue);
                _perfMetaText.Text = "";

                RefreshModeSelectorUi();
                UiTheme.UpdateFlatButton(_btnStartStop, "启动", UiTheme.Green, Colors.White, UiTheme.GreenHover);
                _btnStartStop.IsEnabled = true;
                _btnStartStop.Opacity = 1.0;
                _btnRestart.IsEnabled = false;
                _btnRestart.Opacity = 0.42;

                _tray.UpdateStoppedMenu(_config.LocalUrl);
                if (_forceTrayVisibleOnError)
                {
                    _tray.SetState(TrayIconState.Stopped, "Gitea 启动失败（点击查看）");
                    _tray.Visible = true;
                }
                else
                {
                    _tray.Visible = false;
                    // 若窗口已收进托盘且 Gitea 从外部被关闭，则一并退出控制台
                    if (wasRunning && !IsVisible)
                        ExitAppCleanly();
                }
            }
        }

        private void OnStartStopClicked()
        {
            if (_isBusy) return;
            if (_lastSnapshot != null && _lastSnapshot.IsRunning)
                StopGiteaAsync(false);
            else
                StartOrSwitchAsync(GetPreferredRunMode(), false);
        }

        private void RestartSelectedModeAsync()
        {
            if (_lastSnapshot == null || !_lastSnapshot.IsRunning) return;
            StartOrSwitchAsync(GetPreferredRunMode(), false);
        }

        private void SetBusyState(string statusText)
        {
            _isBusy = true;
            _heroDot.Fill = UiTheme.Brush(UiTheme.AmberDot);
            _heroStatusText.Text = statusText;
            _btnModeBg.IsEnabled = false;
            _btnModeFg.IsEnabled = false;
            _btnStartStop.IsEnabled = false;
            _btnRestart.IsEnabled = false;
            _btnStartStop.Opacity = 0.55;
            _btnRestart.Opacity = 0.42;
            if (_tray.Visible)
                _tray.SetState(TrayIconState.Starting, "Gitea " + statusText);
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
                    ok = _manager.Start(_config, targetMode, out err);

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
                            _tray.ShowWarningBalloon("Gitea 自动启动失败", err);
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
                            MessageBox.Show(err, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            _settings.PreferredMode = next == GiteaRunMode.Foreground ? "foreground" : "background";
            try { _settings.Save(_selfDir); } catch { }
            StartOrSwitchAsync(next, false);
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
            try { Process.Start(new ProcessStartInfo(_config.LocalUrl) { UseShellExecute = true }); }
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
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();

            if (!_isBusy && !_isInstalling && !_inManualRelinkMode && _config.IsInstalled)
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
                Hide();
                _tray.Visible = true;
                _tray.ShowHiddenHintOnce();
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
            try { _tray.Dispose(); } catch { }
            try
            {
                if (_winIconBig != null) _winIconBig.Dispose();
                if (_winIconSmall != null) _winIconSmall.Dispose();
            }
            catch { }
            Application.Current.Shutdown();
        }

        #endregion

        #region 绘图与格式化辅助

        private static void SetBarFill(Border track, Border fill, double value, double max)
        {
            double w = track.ActualWidth;
            if (w <= 0 || max <= 0 || value <= 0)
            {
                fill.Width = 0;
                return;
            }
            double ratio = Math.Max(0, Math.Min(1, value / max));
            fill.Width = Math.Max(4, w * ratio);
        }

        private static void DrawSparkline(Canvas canvas, List<double> values, double maxVal, Color strokeColor)
        {
            canvas.Children.Clear();
            double w = canvas.ActualWidth;
            double h = canvas.ActualHeight;
            if (w < 10 || h < 8) return;

            canvas.Children.Add(new Line
            {
                X1 = 0, Y1 = h - 1, X2 = w, Y2 = h - 1,
                Stroke = UiTheme.Brush(UiTheme.Hairline),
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
                Stroke = UiTheme.Brush(strokeColor),
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round
            });
        }

        private static double GetPeak(List<double> values)
        {
            double peak = 0;
            for (int i = 0; i < values.Count; i++)
                if (values[i] > peak) peak = values[i];
            return peak;
        }

        private static string FormatUptime(TimeSpan ts)
        {
            return ts.TotalDays >= 1
                ? string.Format("{0}天 {1:00}:{2:00}:{3:00}", (int)ts.TotalDays, ts.Hours, ts.Minutes, ts.Seconds)
                : string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
        }

        #endregion

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
    }
}
