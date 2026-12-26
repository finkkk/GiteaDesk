using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace GiteaDesk
{
    /// <summary>
    /// 应用设置存储（HKCU\Software\GiteaDesk），支持从旧版 GiteaDesk.config 无感迁移及开机自启注册。
    /// </summary>
    public class AppSettings
    {
        private const string SettingsKeyPath = @"Software\GiteaDesk";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "GiteaDesk";

        public bool AutoStartGiteaOnAppLaunch { get; set; }
        public string PreferredMode { get; set; } // "background" or "foreground"
        public string GiteaDir { get; set; }
        public string GiteaExePath { get; set; }

        public static string GetLegacyConfigPath(string baseDir)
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

            bool loadedFromRegistry = false;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, false))
                {
                    if (key != null)
                    {
                        loadedFromRegistry = true;

                        object autoObj = key.GetValue("AutoStartGiteaOnAppLaunch");
                        if (autoObj is int)
                        {
                            s.AutoStartGiteaOnAppLaunch = ((int)autoObj) != 0;
                        }
                        else if (autoObj != null)
                        {
                            bool b;
                            if (bool.TryParse(autoObj.ToString(), out b))
                                s.AutoStartGiteaOnAppLaunch = b;
                        }

                        object modeObj = key.GetValue("PreferredMode");
                        if (modeObj != null && modeObj.ToString().Equals("foreground", StringComparison.OrdinalIgnoreCase))
                            s.PreferredMode = "foreground";

                        object dirObj = key.GetValue("GiteaDir");
                        if (dirObj != null) s.GiteaDir = dirObj.ToString();

                        object exeObj = key.GetValue("GiteaExePath");
                        if (exeObj != null) s.GiteaExePath = exeObj.ToString();
                    }
                }
            }
            catch
            {
                // Ignore registry read error and keep defaults
            }

            // One-time silent migration from legacy GiteaDesk.config if present
            if (!loadedFromRegistry && !string.IsNullOrEmpty(baseDir))
            {
                string legacyPath = GetLegacyConfigPath(baseDir);
                if (File.Exists(legacyPath))
                {
                    if (TryLoadLegacyFile(legacyPath, s))
                    {
                        try
                        {
                            s.Save(baseDir);
                            File.Delete(legacyPath);
                        }
                        catch { }
                    }
                }
            }

            return s;
        }

        private static bool TryLoadLegacyFile(string path, AppSettings target)
        {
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
                        if (bool.TryParse(val, out b)) target.AutoStartGiteaOnAppLaunch = b;
                    }
                    else if (key.Equals("PreferredMode", StringComparison.OrdinalIgnoreCase))
                    {
                        target.PreferredMode = val.Equals("foreground", StringComparison.OrdinalIgnoreCase)
                            ? "foreground"
                            : "background";
                    }
                    else if (key.Equals("GiteaDir", StringComparison.OrdinalIgnoreCase))
                    {
                        target.GiteaDir = val;
                    }
                    else if (key.Equals("GiteaExePath", StringComparison.OrdinalIgnoreCase))
                    {
                        target.GiteaExePath = val;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Save(string baseDir)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("无法写入当前用户注册表设置项。");
                }

                key.SetValue("AutoStartGiteaOnAppLaunch", AutoStartGiteaOnAppLaunch ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("PreferredMode", PreferredMode == "foreground" ? "foreground" : "background", RegistryValueKind.String);

                if (!string.IsNullOrEmpty(GiteaDir))
                    key.SetValue("GiteaDir", GiteaDir, RegistryValueKind.String);
                else
                    key.DeleteValue("GiteaDir", false);

                if (!string.IsNullOrEmpty(GiteaExePath))
                    key.SetValue("GiteaExePath", GiteaExePath, RegistryValueKind.String);
                else
                    key.DeleteValue("GiteaExePath", false);
            }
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
