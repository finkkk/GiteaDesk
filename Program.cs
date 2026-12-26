using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace GiteaDesk
{
    /// <summary>
    /// 程序入口：处理构建期图标导出、单实例互斥唤起与开机自启参数。
    /// </summary>
    public static class Program
    {
        private const string MutexName = @"Local\GiteaDesk_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\GiteaDesk_ShowWindow_Event";

        [STAThread]
        public static void Main(string[] args)
        {
            // 构建脚本调用的辅助参数，用于导出多尺寸 app.ico
            if (args.Length == 2 && args[0] == "--gen-icon")
            {
                IconHelper.SaveMultiSizeIco(args[1], TrayIconState.Running);
                return;
            }

            bool isAutoStart = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--autostart", StringComparison.OrdinalIgnoreCase))
                    isAutoStart = true;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Signal existing instance to bring window to front
                    if (!isAutoStart)
                    {
                        try
                        {
                            using (EventWaitHandle showEvt = EventWaitHandle.OpenExisting(ShowEventName))
                            {
                                showEvt.Set();
                            }
                        }
                        catch { }
                    }
                    return;
                }

                string selfExePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string appDir = Path.GetDirectoryName(selfExePath);

                EventWaitHandle localShowEvt = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                MainWindow win = null;
                app.SessionEnding += delegate
                {
                    if (win != null) win.ExitAppCleanly();
                };

                try
                {
                    win = new MainWindow(appDir, selfExePath, isAutoStart);
                    app.MainWindow = win;

                    // Background listener to wake window when user double-clicks exe again
                    Thread wakeThread = new Thread(delegate()
                    {
                        while (true)
                        {
                            localShowEvt.WaitOne();
                            try
                            {
                                app.Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    if (win != null) win.ShowMainWindow();
                                }));
                            }
                            catch
                            {
                                break;
                            }
                        }
                    });
                    wakeThread.IsBackground = true;
                    wakeThread.Start();

                    if (isAutoStart)
                    {
                        // Initialize hidden without showing main window
                        win.StartHiddenForAutoStart();
                        app.Run();
                    }
                    else
                    {
                        win.Show();
                        app.Run();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("GiteaDesk 遇到异常：\n" + ex.Message, "GiteaDesk", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    localShowEvt.Close();
                }
            }
        }
    }
}
