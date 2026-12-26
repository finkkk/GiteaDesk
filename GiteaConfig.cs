using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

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
            GiteaConfigInfo info = new GiteaConfigInfo();
            info.AppDir = appDir;
            info.ConfigPath = Path.Combine(appDir, @"custom\conf\app.ini");
            info.ConfigExists = File.Exists(info.ConfigPath);
            info.HttpPort = "3000";
            info.AppName = "Gitea";
            info.RootUrl = "";
            info.RunMode = "";
            info.DbType = "";
            info.Version = "";
            info.PortMismatchWarning = "";

            string exePath = FindGiteaExe(appDir);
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
                    if (name.Equals("GiteaDesk.exe", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("GiteaConsole.exe", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (name.IndexOf("console", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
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
