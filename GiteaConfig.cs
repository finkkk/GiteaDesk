using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GiteaDesk
{
    public class GiteaConfigInfo
    {
        public string AppDir { get; set; }
        public string ExePath { get; set; }
        public string ExeName { get; set; }
        public string Version { get; set; }
        public bool IsInstalled { get; set; }
        public string ConfigPath { get; set; }
        public bool ConfigExists { get; set; }
        public string AppName { get; set; }
        public string HttpPort { get; set; }
        public string RootUrl { get; set; }
        public string LocalUrl { get; set; }
        public string RunMode { get; set; }
        public string DbType { get; set; }
        public string PortMismatchWarning { get; set; }

        public static GiteaConfigInfo Load(string appDir)
        {
            return Load(appDir, null);
        }

        public static GiteaConfigInfo Load(string appDir, string explicitExePath)
        {
            GiteaConfigInfo info = new GiteaConfigInfo();
            info.AppDir = appDir ?? "";
            info.ConfigPath = string.IsNullOrEmpty(info.AppDir) ? "" : Path.Combine(info.AppDir, @"custom\conf\app.ini");
            info.ConfigExists = !string.IsNullOrEmpty(info.ConfigPath) && File.Exists(info.ConfigPath);
            info.HttpPort = "3000";
            info.AppName = "Gitea";
            info.RootUrl = "";
            info.RunMode = "";
            info.DbType = "";
            info.Version = "";
            info.PortMismatchWarning = "";

            string exePath = null;
            if (!string.IsNullOrEmpty(explicitExePath) && File.Exists(explicitExePath))
            {
                string expDir = Path.GetDirectoryName(explicitExePath);
                if (string.IsNullOrEmpty(info.AppDir) ||
                    string.Equals(Path.GetFullPath(expDir).TrimEnd('\\'), Path.GetFullPath(info.AppDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    exePath = Path.GetFullPath(explicitExePath);
                    info.AppDir = expDir;
                    info.ConfigPath = Path.Combine(info.AppDir, @"custom\conf\app.ini");
                    info.ConfigExists = File.Exists(info.ConfigPath);
                }
            }

            if (string.IsNullOrEmpty(exePath) && !string.IsNullOrEmpty(info.AppDir))
            {
                exePath = FindGiteaExe(info.AppDir);
            }

            info.IsInstalled = !string.IsNullOrEmpty(exePath) && File.Exists(exePath);
            info.ExePath = info.IsInstalled ? exePath : "";
            info.ExeName = info.IsInstalled ? Path.GetFileName(exePath) : "";

            if (info.IsInstalled)
            {
                Match vm = Regex.Match(info.ExeName, @"^gitea-([0-9]+\.[0-9]+\.[0-9]+[^-]*)-", RegexOptions.IgnoreCase);
                if (vm.Success)
                {
                    info.Version = vm.Groups[1].Value;
                }
            }

            if (info.ConfigExists)
            {
                try
                {
                    string[] lines = File.ReadAllLines(info.ConfigPath, Encoding.UTF8);
                    string section = "";
                    foreach (string raw in lines)
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                            continue;
                        if (line.StartsWith("[") && line.EndsWith("]"))
                        {
                            section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim().ToUpperInvariant();
                        string val = line.Substring(eq + 1).Trim();

                        if (section == "" && key == "APP_NAME") info.AppName = val;
                        else if (section == "" && key == "RUN_MODE") info.RunMode = val;
                        else if (section == "database" && key == "DB_TYPE") info.DbType = val;
                        else if (section == "server" && key == "HTTP_PORT" && val.Length > 0) info.HttpPort = val;
                        else if (section == "server" && key == "ROOT_URL") info.RootUrl = val;
                    }
                }
                catch
                {
                    // Keep defaults if unreadable
                }
            }

            info.LocalUrl = "http://localhost:" + info.HttpPort + "/";

            if (info.ConfigExists && !string.IsNullOrEmpty(info.RootUrl))
            {
                try
                {
                    Uri uri = new Uri(info.RootUrl);
                    int rootPort = uri.Port;
                    int httpPortNum;
                    if (int.TryParse(info.HttpPort, out httpPortNum) && rootPort != httpPortNum)
                    {
                        info.PortMismatchWarning = "app.ini 中 ROOT_URL 端口 (" + rootPort + ") 与实际监听端口 HTTP_PORT (" + httpPortNum + ") 不一致";
                    }
                }
                catch
                {
                    // Ignore malformed ROOT_URL
                }
            }

            return info;
        }

        public static string CleanUserPath(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            while (s.Length >= 2 && s.StartsWith("\"") && s.EndsWith("\""))
            {
                s = s.Substring(1, s.Length - 2).Trim();
            }
            return s;
        }

        public static bool ResolveUserPath(string rawInput, out string resolvedDir, out string resolvedExe, out string errorMessage)
        {
            resolvedDir = "";
            resolvedExe = "";
            errorMessage = "";

            string cleaned = CleanUserPath(rawInput);
            if (string.IsNullOrEmpty(cleaned))
            {
                errorMessage = "请输入 Gitea 所在目录或可执行文件路径。";
                return false;
            }

            string full;
            try
            {
                full = Path.GetFullPath(cleaned);
            }
            catch
            {
                errorMessage = "路径格式不正确，请检查后重试。";
                return false;
            }

            if (File.Exists(full))
            {
                string fileName = Path.GetFileName(full);
                if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "请选择 Gitea 的 .exe 可执行文件或所在文件夹。";
                    return false;
                }
                if (IsDeskAppName(fileName))
                {
                    errorMessage = "这是 GiteaDesk 本身，请选择 Gitea 的可执行文件。";
                    return false;
                }
                resolvedExe = full;
                resolvedDir = Path.GetDirectoryName(full);
                return true;
            }

            if (Directory.Exists(full))
            {
                string found = FindGiteaExe(full);
                if (string.IsNullOrEmpty(found))
                {
                    errorMessage = "该路径下未找到 Gitea（未检测到 gitea*.exe），请确认路径或直接在下方一键安装。";
                    return false;
                }
                resolvedDir = full.TrimEnd(Path.DirectorySeparatorChar);
                resolvedExe = found;
                return true;
            }

            errorMessage = "路径不存在，请检查是否输入正确，或直接在下方一键安装。";
            return false;
        }

        /// <summary>
        /// Fast, safe, non-recursive detection (<5 ms): checks running processes,
        /// Windows 'gitea' service registry ImagePath, and PATH entries only.
        /// </summary>
        public static string QuickDetectInstalledExe(string selfExePath)
        {
            string selfName = Path.GetFileNameWithoutExtension(selfExePath ?? "");

            // 1. Running gitea*.exe process
            try
            {
                Process[] procs = Process.GetProcesses();
                foreach (Process p in procs)
                {
                    try
                    {
                        string pname = p.ProcessName;
                        if (pname.StartsWith("gitea", StringComparison.OrdinalIgnoreCase) &&
                            !pname.Equals(selfName, StringComparison.OrdinalIgnoreCase) &&
                            !IsDeskAppName(pname + ".exe"))
                        {
                            string path = p.MainModule.FileName;
                            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                                return path;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }

            // 2. Windows Service named 'gitea' (registry read, no admin needed)
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\gitea", false))
                {
                    if (key != null)
                    {
                        string imagePath = key.GetValue("ImagePath") as string;
                        string exe = ExtractExeFromCommandLine(imagePath);
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe) && !IsDeskAppName(Path.GetFileName(exe)))
                            return exe;
                    }
                }
            }
            catch { }

            // 3. PATH environment variable entries
            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] dirs = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string d in dirs)
                {
                    string trimmed = d.Trim().Trim('"');
                    if (trimmed.Length == 0) continue;
                    string candidate = Path.Combine(trimmed, "gitea.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch { }

            return null;
        }

        private static string ExtractExeFromCommandLine(string cmdLine)
        {
            if (string.IsNullOrEmpty(cmdLine)) return null;
            string s = cmdLine.Trim();
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                if (end > 1) return s.Substring(1, end - 1);
            }
            int exeIdx = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0) return s.Substring(0, exeIdx + 4).Trim();
            return null;
        }

        public static bool IsDeskAppName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            if (fileName.Equals("GiteaDesk.exe", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("GiteaConsole.exe", StringComparison.OrdinalIgnoreCase))
                return true;
            if (fileName.IndexOf("console", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        public static string FindGiteaExe(string appDir)
        {
            if (string.IsNullOrEmpty(appDir) || !Directory.Exists(appDir))
                return null;

            string preferred = Path.Combine(appDir, "gitea.exe");
            if (File.Exists(preferred))
                return preferred;

            string bestPath = null;
            DateTime bestTime = DateTime.MinValue;
            try
            {
                string[] files = Directory.GetFiles(appDir, "gitea*.exe", SearchOption.TopDirectoryOnly);
                foreach (string f in files)
                {
                    string name = Path.GetFileName(f);
                    if (IsDeskAppName(name)) continue;
                    DateTime t = File.GetLastWriteTimeUtc(f);
                    if (bestPath == null || t > bestTime)
                    {
                        bestPath = f;
                        bestTime = t;
                    }
                }
            }
            catch
            {
                return null;
            }
            return bestPath;
        }
    }
}
