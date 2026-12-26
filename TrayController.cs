using System;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace GiteaDesk
{
    /// <summary>
    /// 系统托盘图标与右键菜单控制器，仅在 Gitea 运行（或自启异常提示）时显示图标。
    /// </summary>
    internal sealed class TrayController : IDisposable
    {
        private readonly WinForms.NotifyIcon _notifyIcon;
        private readonly WinForms.ToolStripMenuItem _menuOpenWeb;
        private readonly WinForms.ToolStripMenuItem _menuSwitchMode;
        private readonly WinForms.ToolStripMenuItem _menuStopService;

        private readonly Drawing.Icon _icoRunning;
        private readonly Drawing.Icon _icoStarting;
        private readonly Drawing.Icon _icoStopped;
        private TrayIconState _currentState = TrayIconState.Stopped;
        private bool _balloonShownOnce = false;
        private bool _disposed = false;

        public bool Visible
        {
            get { return _notifyIcon.Visible; }
            set { _notifyIcon.Visible = value; }
        }

        public TrayController(
            Action onOpenWindow,
            Action onOpenWeb,
            Action onSwitchMode,
            Action onStopService,
            Action onExitAndStop)
        {
            int traySize = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
            _icoRunning = IconHelper.CreateIcon(traySize, TrayIconState.Running);
            _icoStarting = IconHelper.CreateIcon(traySize, TrayIconState.Starting);
            _icoStopped = IconHelper.CreateIcon(traySize, TrayIconState.Stopped);

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Font = new Drawing.Font("Microsoft YaHei UI", 9f, Drawing.FontStyle.Regular);
            menu.RenderMode = WinForms.ToolStripRenderMode.System;

            WinForms.ToolStripMenuItem menuOpen = new WinForms.ToolStripMenuItem("打开 GiteaDesk");
            menuOpen.Font = new Drawing.Font(menu.Font, Drawing.FontStyle.Bold);
            menuOpen.Click += delegate { if (onOpenWindow != null) onOpenWindow(); };

            _menuOpenWeb = new WinForms.ToolStripMenuItem("打开 Gitea 首页");
            _menuOpenWeb.Click += delegate { if (onOpenWeb != null) onOpenWeb(); };

            _menuSwitchMode = new WinForms.ToolStripMenuItem("切换为前台运行");
            _menuSwitchMode.Click += delegate { if (onSwitchMode != null) onSwitchMode(); };

            _menuStopService = new WinForms.ToolStripMenuItem("停止 Gitea 服务");
            _menuStopService.Click += delegate { if (onStopService != null) onStopService(); };

            WinForms.ToolStripMenuItem menuExit = new WinForms.ToolStripMenuItem("退出（停止 Gitea 服务）");
            menuExit.Click += delegate { if (onExitAndStop != null) onExitAndStop(); };

            menu.Items.Add(menuOpen);
            menu.Items.Add(_menuOpenWeb);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(_menuSwitchMode);
            menu.Items.Add(_menuStopService);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(menuExit);

            _notifyIcon = new WinForms.NotifyIcon();
            _notifyIcon.Icon = _icoRunning;
            _notifyIcon.Text = "GiteaDesk";
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.Visible = false;
            _notifyIcon.MouseClick += delegate(object sender, WinForms.MouseEventArgs e)
            {
                if (e.Button == WinForms.MouseButtons.Left && onOpenWindow != null)
                    onOpenWindow();
            };
        }

        public void SetState(TrayIconState state, string tooltipText)
        {
            if (_currentState != state)
            {
                _currentState = state;
                _notifyIcon.Icon = state == TrayIconState.Running ? _icoRunning :
                                   state == TrayIconState.Starting ? _icoStarting : _icoStopped;
            }
            // .NET Framework 的 NotifyIcon.Text 超过 63 字符会抛异常，这里严格截断
            _notifyIcon.Text = Truncate(tooltipText, 60);
        }

        public void UpdateRunningMenu(string localUrl, bool isForeground)
        {
            _menuOpenWeb.Text = "打开 Gitea 首页 (" + localUrl + ")";
            _menuSwitchMode.Visible = true;
            _menuSwitchMode.Text = isForeground ? "切换为后台运行" : "切换为前台运行";
            _menuStopService.Enabled = true;
        }

        public void UpdateStoppedMenu(string localUrl)
        {
            _menuOpenWeb.Text = "打开 Gitea 首页 (" + localUrl + ")";
            _menuSwitchMode.Visible = false;
            _menuStopService.Enabled = false;
        }

        public void ShowHiddenHintOnce()
        {
            if (_balloonShownOnce) return;
            _balloonShownOnce = true;
            _notifyIcon.ShowBalloonTip(
                2500,
                "Gitea 仍在后台运行",
                "已收进系统托盘，右键图标可停止服务并退出。",
                WinForms.ToolTipIcon.Info);
        }

        public void ShowWarningBalloon(string title, string message)
        {
            _notifyIcon.ShowBalloonTip(4000, title, message, WinForms.ToolTipIcon.Warning);
        }

        private static string Truncate(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length <= maxLen ? text : text.Substring(0, maxLen);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch { }
            try
            {
                _icoRunning.Dispose();
                _icoStarting.Dispose();
                _icoStopped.Dispose();
            }
            catch { }
        }
    }
}
