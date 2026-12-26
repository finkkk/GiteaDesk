using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace GiteaDesk
{
    public class AppSettings
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "GiteaDesk";

        public bool AutoStartGiteaOnAppLaunch { get; set; }
        public string PreferredMode { get; set; } // "background" or "foreground"
        public string GiteaDir { get; set; }
        public string GiteaExePath { get; set; }

        public static string GetConfigPath(string baseDir)
        {
            return Path.Combine(baseDir, "GiteaDesk.config");
        }

        public static AppSettings Load(string baseDir)
        {
            AppSettings s = new AppSettings();
            s.AutoStartGiteaOnAppLaunch = false;
            s.PreferredMode = "background";
            s.GiteaDir = "";
            s.GiteaExePath = "";

            string path = GetConfigPath(baseDir);
            if (!File.Exists(path))
            {
                return s;
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (key.Equals("AutoStartGiteaOnAppLaunch", StringComparison.OrdinalIgnoreCase))
                    {
                        bool b;
                        if (bool.TryParse(val, out b)) s.AutoStartGiteaOnAppLaunch = b;
                    }
                    else if (key.Equals("PreferredMode", StringComparison.OrdinalIgnoreCase))
                    {
                        if (val.Equals("foreground", StringComparison.OrdinalIgnoreCase))
                            s.PreferredMode = "foreground";
                        else
                            s.PreferredMode = "background";
                    }
                    else if (key.Equals("GiteaDir", StringComparison.OrdinalIgnoreCase))
                    {
                        s.GiteaDir = val;
                    }
                    else if (key.Equals("GiteaExePath", StringComparison.OrdinalIgnoreCase))
                    {
                        s.GiteaExePath = val;
                    }
                }
            }
            catch
            {
                // Ignore corrupted settings file and keep defaults
            }

            return s;
        }

        public void Save(string baseDir)
        {
            string path = GetConfigPath(baseDir);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# GiteaDesk 配置");
            sb.AppendLine("AutoStartGiteaOnAppLaunch=" + (AutoStartGiteaOnAppLaunch ? "true" : "false"));
            sb.AppendLine("PreferredMode=" + (PreferredMode == "foreground" ? "foreground" : "background"));
            if (!string.IsNullOrEmpty(GiteaDir))
                sb.AppendLine("GiteaDir=" + GiteaDir);
            if (!string.IsNullOrEmpty(GiteaExePath))
                sb.AppendLine("GiteaExePath=" + GiteaExePath);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static bool IsBootAutoStartEnabled(string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    if (val == null) return false;
                    string s = val.ToString();
                    return s.IndexOf(exePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetBootAutoStart(string exePath, bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("无法打开当前用户启动项注册表。");
                }

                if (enabled)
                {
                    string cmd = "\"" + exePath + "\" --autostart";
                    key.SetValue(RunValueName, cmd, RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }
    }
}
