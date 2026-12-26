using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

namespace GiteaDesk
{
    /// <summary>
    /// Gitea 运行模式。
    /// </summary>
    public enum GiteaRunMode
    {
        Unknown,
        Background,
        Foreground
    }

    public class GiteaStatusSnapshot
    {
        public bool IsRunning { get; set; }
        public int Pid { get; set; }
        public string ProcessName { get; set; }
        public GiteaRunMode Mode { get; set; }
        public TimeSpan Uptime { get; set; }
        public double CpuPercent { get; set; }
        public double WorkingSetMb { get; set; }
        public double PrivateMemMb { get; set; }
        public int ThreadCount { get; set; }
        public int HandleCount { get; set; }
        public string ModeLabel { get; set; }
    }

    /// <summary>
    /// 进程管理器：负责 Gitea 进程识别、前后台启停、外部启动模式推断及 CPU/内存采样。
    /// </summary>
    public class GiteaManager
    {
        private string _appDir;
        private string _appDirPrefix;
        private string _targetExePath;
        private string _targetExeNameNoExt;
        private readonly string _selfExeName;

        private int _cachedPid = -1;
        private GiteaRunMode _knownMode = GiteaRunMode.Unknown;
        private bool _launchedByUs = false;

        private int _lastCpuPid = -1;
        private TimeSpan _lastCpuTime = TimeSpan.Zero;
        private DateTime _lastSampleUtc = DateTime.MinValue;

        public GiteaManager(string appDir, string selfExePath)
        {
            _selfExeName = Path.GetFileNameWithoutExtension(selfExePath);
            UpdateTarget(appDir, null);
        }

        public void UpdateTarget(string appDir, string targetExePath)
        {
            if (string.IsNullOrEmpty(appDir))
            {
                _appDir = "";
                _appDirPrefix = "";
            }
            else
            {
                _appDir = Path.GetFullPath(appDir).TrimEnd(Path.DirectorySeparatorChar);
                _appDirPrefix = (_appDir + Path.DirectorySeparatorChar).ToLowerInvariant();
            }

            _targetExePath = string.IsNullOrEmpty(targetExePath) ? "" : targetExePath.ToLowerInvariant();
            _targetExeNameNoExt = string.IsNullOrEmpty(targetExePath) ? "" : Path.GetFileNameWithoutExtension(targetExePath);

            _cachedPid = -1;
            _knownMode = GiteaRunMode.Unknown;
            _launchedByUs = false;
            _lastCpuPid = -1;
            _lastSampleUtc = DateTime.MinValue;
        }

        public GiteaStatusSnapshot GetSnapshot()
        {
            GiteaStatusSnapshot snap = new GiteaStatusSnapshot();
            snap.Mode = GiteaRunMode.Unknown;
            snap.ModeLabel = "—";

            Process proc = FindRunningProcess();
            if (proc == null)
            {
                _cachedPid = -1;
                _knownMode = GiteaRunMode.Unknown;
                _launchedByUs = false;
                _lastCpuPid = -1;
                _lastSampleUtc = DateTime.MinValue;
                snap.IsRunning = false;
                return snap;
            }

            using (proc)
            {
                try
                {
                    if (proc.HasExited)
                    {
                        _cachedPid = -1;
                        _knownMode = GiteaRunMode.Unknown;
                        _launchedByUs = false;
                        snap.IsRunning = false;
                        return snap;
                    }

                    int pid = proc.Id;
                    if (_cachedPid != pid)
                    {
                        _cachedPid = pid;
                        if (!_launchedByUs)
                        {
                            _knownMode = DetectExternalRunMode(proc);
                        }
                    }

                    snap.IsRunning = true;
                    snap.Pid = pid;
                    snap.ProcessName = proc.ProcessName;
                    snap.Mode = _knownMode;
                    snap.ModeLabel = FormatModeLabel(_knownMode, _launchedByUs);

                    try { snap.Uptime = DateTime.Now - proc.StartTime; } catch { snap.Uptime = TimeSpan.Zero; }
                    if (snap.Uptime < TimeSpan.Zero) snap.Uptime = TimeSpan.Zero;

                    try { snap.WorkingSetMb = proc.WorkingSet64 / 1048576.0; } catch { snap.WorkingSetMb = 0; }
                    try { snap.PrivateMemMb = proc.PrivateMemorySize64 / 1048576.0; } catch { snap.PrivateMemMb = 0; }
                    try { snap.ThreadCount = proc.Threads.Count; } catch { snap.ThreadCount = 0; }
                    try { snap.HandleCount = proc.HandleCount; } catch { snap.HandleCount = 0; }

                    DateTime nowUtc = DateTime.UtcNow;
                    TimeSpan cpuTotal = TimeSpan.Zero;
                    bool gotCpu = false;
                    try
                    {
                        cpuTotal = proc.TotalProcessorTime;
                        gotCpu = true;
                    }
                    catch { }

                    if (gotCpu)
                    {
                        if (_lastCpuPid == pid && _lastSampleUtc != DateTime.MinValue)
                        {
                            double elapsedMs = (nowUtc - _lastSampleUtc).TotalMilliseconds;
                            if (elapsedMs > 150.0)
                            {
                                double cpuUsedMs = (cpuTotal - _lastCpuTime).TotalMilliseconds;
                                double pct = (cpuUsedMs / (elapsedMs * Environment.ProcessorCount)) * 100.0;
                                if (pct < 0) pct = 0;
                                if (pct > 100) pct = 100;
                                snap.CpuPercent = pct;
                            }
                        }
                        _lastCpuPid = pid;
                        _lastCpuTime = cpuTotal;
                        _lastSampleUtc = nowUtc;
                    }
                }
                catch
                {
                    snap.IsRunning = false;
                }
            }

            return snap;
        }

        private string FormatModeLabel(GiteaRunMode mode, bool launchedByUs)
        {
            if (mode == GiteaRunMode.Background)
                return launchedByUs ? "后台隐藏" : "后台（外部）";
            if (mode == GiteaRunMode.Foreground)
                return launchedByUs ? "前台窗口" : "前台（外部）";
            return "外部运行";
        }

        public bool Start(GiteaConfigInfo config, GiteaRunMode mode, out string errorMessage)
        {
            errorMessage = "";

            Process existing = FindRunningProcess();
            if (existing != null)
            {
                using (existing)
                {
                    errorMessage = "Gitea 已在运行中（PID: " + existing.Id + "）。";
                    return false;
                }
            }

            if (string.IsNullOrEmpty(config.ExePath) || !File.Exists(config.ExePath))
            {
                errorMessage = "未在 " + _appDir + " 找到 Gitea 可执行文件。";
                return false;
            }

            int portNum;
            if (int.TryParse(config.HttpPort, out portNum) && IsTcpPortInUse(portNum))
            {
                errorMessage = "端口 " + portNum + " 已被其他程序占用，请检查后再启动。";
                return false;
            }

            string args = "web";
            if (config.ConfigExists)
            {
                args = "web --config \"" + config.ConfigPath + "\"";
            }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = config.ExePath;
            psi.Arguments = args;
            psi.WorkingDirectory = _appDir;

            if (mode == GiteaRunMode.Background)
            {
                // 不重定向 stdout/stderr，避免退出 GiteaDesk 后 Gitea 写入日志触发管道断开
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
            }
            else
            {
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Normal;
            }

            try
            {
                Process p = Process.Start(psi);
                if (p == null)
                {
                    errorMessage = "无法启动 Gitea 进程。";
                    return false;
                }

                using (p)
                {
                    _cachedPid = p.Id;
                    _knownMode = mode;
                    _launchedByUs = true;
                    _lastCpuPid = -1;
                    _lastSampleUtc = DateTime.MinValue;

                    // Wait briefly to detect immediate exit (bad config / port error)
                    for (int i = 0; i < 12; i++)
                    {
                        Thread.Sleep(120);
                        if (p.HasExited)
                        {
                            int code = p.ExitCode;
                            _cachedPid = -1;
                            _knownMode = GiteaRunMode.Unknown;
                            _launchedByUs = false;
                            errorMessage = "Gitea 启动后立即退出（退出码: " + code + "）。\n可尝试切换到「前台运行」查看报错日志。";
                            return false;
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                _cachedPid = -1;
                _knownMode = GiteaRunMode.Unknown;
                _launchedByUs = false;
                errorMessage = "启动 Gitea 失败：" + ex.Message;
                return false;
            }
        }

        public bool Stop(out string errorMessage)
        {
            errorMessage = "";
            List<int> targetPids = FindAllRunningPids();
            if (targetPids.Count == 0)
            {
                _cachedPid = -1;
                _knownMode = GiteaRunMode.Unknown;
                _launchedByUs = false;
                return true;
            }

            foreach (int pid in targetPids)
            {
                TryKillProcessTree(pid);
            }

            for (int i = 0; i < 15; i++)
            {
                Thread.Sleep(150);
                if (FindAllRunningPids().Count == 0)
                {
                    _cachedPid = -1;
                    _knownMode = GiteaRunMode.Unknown;
                    _launchedByUs = false;
                    _lastCpuPid = -1;
                    _lastSampleUtc = DateTime.MinValue;
                    return true;
                }
            }

            List<int> remaining = FindAllRunningPids();
            if (remaining.Count > 0)
            {
                errorMessage = "以下 Gitea 进程未能停止（PID: " + string.Join(", ", remaining.ToArray()) + "）。\n如果它是以管理员权限启动的，请用管理员权限结束任务。";
                return false;
            }

            return true;
        }

        private void TryKillProcessTree(int pid)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "taskkill.exe";
                psi.Arguments = "/F /T /PID " + pid;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process tk = Process.Start(psi))
                {
                    if (tk != null) tk.WaitForExit(3000);
                }
            }
            catch
            {
                // Fallback below
            }

            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    if (!p.HasExited) p.Kill();
                }
            }
            catch
            {
                // Already exited or access denied
            }
        }

        private Process FindRunningProcess()
        {
            if (_cachedPid > 0)
            {
                try
                {
                    Process p = Process.GetProcessById(_cachedPid);
                    if (!p.HasExited && IsOurGiteaProcess(p))
                        return p;
                    p.Dispose();
                }
                catch
                {
                    // Cache stale
                }
                _cachedPid = -1;
                _knownMode = GiteaRunMode.Unknown;
                _launchedByUs = false;
            }

            Process[] all = Process.GetProcesses();
            Process found = null;
            foreach (Process p in all)
            {
                bool keep = false;
                try
                {
                    if (found == null && IsOurGiteaProcess(p))
                    {
                        found = p;
                        keep = true;
                    }
                }
                catch { }
                finally
                {
                    if (!keep) p.Dispose();
                }
            }
            return found;
        }

        private List<int> FindAllRunningPids()
        {
            List<int> pids = new List<int>();
            Process[] all = Process.GetProcesses();
            foreach (Process p in all)
            {
                try
                {
                    if (IsOurGiteaProcess(p))
                        pids.Add(p.Id);
                }
                catch { }
                finally
                {
                    p.Dispose();
                }
            }

            // WMI fallback in case an elevated gitea process blocked MainModule access
            if (pids.Count == 0)
            {
                try
                {
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                        "SELECT ProcessId, Name, ExecutablePath FROM Win32_Process WHERE Name LIKE 'gitea%.exe'"))
                    using (ManagementObjectCollection results = searcher.Get())
                    {
                        foreach (ManagementObject obj in results)
                        {
                            object pathObj = obj["ExecutablePath"];
                            if (pathObj == null) continue;
                            string path = pathObj.ToString().ToLowerInvariant();
                            string name = Path.GetFileNameWithoutExtension(path);
                            if (name.Equals(_selfExeName, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (path.StartsWith(_appDirPrefix))
                            {
                                pids.Add(Convert.ToInt32(obj["ProcessId"]));
                            }
                        }
                    }
                }
                catch { }
            }

            return pids;
        }

        private bool IsOurGiteaProcess(Process p)
        {
            if (string.IsNullOrEmpty(_appDirPrefix) && string.IsNullOrEmpty(_targetExePath))
                return false;

            string name = p.ProcessName;
            bool matchesTargetName = !string.IsNullOrEmpty(_targetExeNameNoExt) &&
                                     name.Equals(_targetExeNameNoExt, StringComparison.OrdinalIgnoreCase);

            if (!matchesTargetName && !name.StartsWith("gitea", StringComparison.OrdinalIgnoreCase))
                return false;
            if (name.Equals(_selfExeName, StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GiteaDesk", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GiteaConsole", StringComparison.OrdinalIgnoreCase))
                return false;
            if (name.IndexOf("console", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            string filePath = null;
            try
            {
                filePath = p.MainModule.FileName;
            }
            catch (Win32Exception)
            {
                filePath = QueryProcessPathWmi(p.Id);
            }
            catch
            {
                return false;
            }

            if (string.IsNullOrEmpty(filePath)) return false;
            string lower = filePath.ToLowerInvariant();
            if (!string.IsNullOrEmpty(_targetExePath) && lower == _targetExePath)
                return true;
            return !string.IsNullOrEmpty(_appDirPrefix) && lower.StartsWith(_appDirPrefix);
        }

        private string QueryProcessPathWmi(int pid)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ExecutablePath FROM Win32_Process WHERE ProcessId = " + pid))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        object pathObj = obj["ExecutablePath"];
                        return pathObj == null ? null : pathObj.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        private static bool IsTcpPortInUse(int port)
        {
            try
            {
                IPEndPoint[] listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (IPEndPoint ep in listeners)
                {
                    if (ep.Port == port) return true;
                }
            }
            catch { }
            return false;
        }

        private GiteaRunMode DetectExternalRunMode(Process proc)
        {
            try
            {
                if (proc.MainWindowHandle != IntPtr.Zero && IsWindowVisible(proc.MainWindowHandle))
                    return GiteaRunMode.Foreground;
            }
            catch { }

            try
            {
                int parentPid = GetParentProcessId(proc.Id);
                if (parentPid > 0)
                {
                    using (Process parent = Process.GetProcessById(parentPid))
                    {
                        string pname = parent.ProcessName.ToLowerInvariant();
                        if (pname == "wscript") return GiteaRunMode.Background;
                        if (pname == "explorer" || pname == "cmd" || pname == "windowsterminal" || pname == "powershell" || pname == "pwsh")
                            return GiteaRunMode.Foreground;
                    }
                }
            }
            catch { }

            return GiteaRunMode.Unknown;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        private const int TH32CS_SNAPPROCESS = 0x00000002;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static int GetParentProcessId(int pid)
        {
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1))
                return -1;
            try
            {
                PROCESSENTRY32 entry = new PROCESSENTRY32();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (Process32First(snap, ref entry))
                {
                    do
                    {
                        if (entry.th32ProcessID == (uint)pid)
                            return (int)entry.th32ParentProcessID;
                    } while (Process32Next(snap, ref entry));
                }
            }
            catch { }
            finally
            {
                CloseHandle(snap);
            }
            return -1;
        }
    }
}
