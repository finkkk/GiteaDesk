using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GiteaDesk
{
    /// <summary>
    /// 最新官方版本元信息。
    /// </summary>
    public class GiteaReleaseInfo
    {
        public string Version { get; set; }
        public string FileName { get; set; }
        public string DownloadUrl { get; set; }
        public string Sha256Url { get; set; }
    }

    public class InstallProgressInfo
    {
        public string StageText { get; set; }
        public bool IsIndeterminate { get; set; }
        public double Percent { get; set; }
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public double SpeedBytesPerSec { get; set; }
    }

    /// <summary>
    /// 一键下载安装器：优先查询官方 dl.gitea.com（GitHub API 备用），流式下载并校验 SHA256。
    /// </summary>
    public class GiteaInstaller
    {
        private volatile bool _cancelRequested = false;

        public void Cancel()
        {
            _cancelRequested = true;
        }

        public void ResetCancel()
        {
            _cancelRequested = false;
        }

        public bool IsCancelled
        {
            get { return _cancelRequested; }
        }

        private static void EnsureTls()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
            try
            {
                // TLS 1.3 (12288) on newer .NET / Windows 11
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288;
            }
            catch { }
        }

        private static string GetTargetArch()
        {
            string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
            string archW64 = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? "";
            if (arch.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0 ||
                archW64.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "arm64";
            }
            return "amd64";
        }

        public GiteaReleaseInfo FetchLatestRelease(out string errorMessage)
        {
            errorMessage = "";
            EnsureTls();
            string arch = GetTargetArch();

            // Primary source: official Gitea download server version.json
            try
            {
                string json = HttpGetString("https://dl.gitea.com/gitea/version.json", 12000);
                Match m = Regex.Match(json, "\"latest\"\\s*:\\s*\\{[^}]*\"version\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success)
                {
                    string ver = m.Groups[1].Value.Trim();
                    if (Regex.IsMatch(ver, @"^[0-9]+\.[0-9]+\.[0-9]+([a-zA-Z0-9.\-]*)$"))
                    {
                        string fileName = "gitea-" + ver + "-windows-" + arch + ".exe";
                        GiteaReleaseInfo info = new GiteaReleaseInfo();
                        info.Version = ver;
                        info.FileName = fileName;
                        info.DownloadUrl = "https://dl.gitea.com/gitea/" + ver + "/" + fileName;
                        info.Sha256Url = info.DownloadUrl + ".sha256";
                        return info;
                    }
                }
            }
            catch (Exception ex)
            {
                errorMessage = "官方源查询失败：" + ex.Message;
            }

            // Fallback source: GitHub latest release API
            try
            {
                string ghJson = HttpGetString("https://api.github.com/repos/go-gitea/gitea/releases/latest", 12000);
                string pattern = "\"browser_download_url\"\\s*:\\s*\"(https://github\\.com/go-gitea/gitea/releases/download/([^/\"]+)/(gitea-[^\"]*-windows-" + arch + "\\.exe))\"";
                Match m = Regex.Match(ghJson, pattern, RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string url = m.Groups[1].Value;
                    string tag = m.Groups[2].Value.TrimStart('v', 'V');
                    string fileName = m.Groups[3].Value;
                    GiteaReleaseInfo info = new GiteaReleaseInfo();
                    info.Version = tag;
                    info.FileName = fileName;
                    info.DownloadUrl = url;
                    info.Sha256Url = url + ".sha256";
                    errorMessage = "";
                    return info;
                }
            }
            catch (Exception ex)
            {
                if (string.IsNullOrEmpty(errorMessage))
                    errorMessage = "GitHub 查询失败：" + ex.Message;
                else
                    errorMessage += "\n备用源查询失败：" + ex.Message;
            }

            if (string.IsNullOrEmpty(errorMessage))
                errorMessage = "未能解析出最新版本的下载地址。";
            return null;
        }

        public string DownloadRelease(GiteaReleaseInfo release, string targetDir, Action<InstallProgressInfo> onProgress, out string errorMessage)
        {
            errorMessage = "";
            EnsureTls();

            if (!Directory.Exists(targetDir))
                Directory.CreateDirectory(targetDir);

            string finalPath = Path.Combine(targetDir, release.FileName);
            string tempPath = finalPath + ".downloading";

            // Try to fetch expected SHA256 checksum (non-fatal if endpoint unreachable)
            string expectedSha = null;
            try
            {
                string shaBody = HttpGetString(release.Sha256Url, 8000);
                Match m = Regex.Match(shaBody.Trim(), @"^([0-9a-fA-F]{64})\b");
                if (m.Success) expectedSha = m.Groups[1].Value.ToLowerInvariant();
            }
            catch { }

            if (_cancelRequested)
            {
                errorMessage = "已取消下载。";
                return null;
            }

            try
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(release.DownloadUrl);
                req.Method = "GET";
                req.UserAgent = "GiteaDesk/1.0";
                req.Timeout = 15000;
                req.ReadWriteTimeout = 30000;
                req.AllowAutoRedirect = true;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    long totalBytes = resp.ContentLength;
                    using (Stream netStream = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[65536];
                        long received = 0;
                        DateTime startUtc = DateTime.UtcNow;
                        DateTime lastReportUtc = DateTime.MinValue;
                        DateTime lastSpeedUtc = startUtc;
                        long lastSpeedBytes = 0;
                        double smoothedSpeed = 0;

                        int read;
                        while ((read = netStream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (_cancelRequested)
                            {
                                errorMessage = "已取消下载。";
                                fs.Close();
                                TryDeleteFile(tempPath);
                                return null;
                            }

                            fs.Write(buffer, 0, read);
                            received += read;

                            DateTime nowUtc = DateTime.UtcNow;
                            double dtSpeed = (nowUtc - lastSpeedUtc).TotalSeconds;
                            if (dtSpeed >= 0.35)
                            {
                                double instSpeed = (received - lastSpeedBytes) / dtSpeed;
                                smoothedSpeed = smoothedSpeed <= 0 ? instSpeed : (smoothedSpeed * 0.6 + instSpeed * 0.4);
                                lastSpeedUtc = nowUtc;
                                lastSpeedBytes = received;
                            }

                            if ((nowUtc - lastReportUtc).TotalMilliseconds >= 100 || (totalBytes > 0 && received >= totalBytes))
                            {
                                lastReportUtc = nowUtc;
                                if (onProgress != null)
                                {
                                    InstallProgressInfo p = new InstallProgressInfo();
                                    p.StageText = "正在下载 Gitea v" + release.Version + " ...";
                                    p.IsIndeterminate = (totalBytes <= 0);
                                    p.BytesReceived = received;
                                    p.TotalBytes = totalBytes;
                                    p.Percent = totalBytes > 0 ? Math.Min(100.0, (received * 100.0) / totalBytes) : 0;
                                    p.SpeedBytesPerSec = smoothedSpeed;
                                    onProgress(p);
                                }
                            }
                        }
                    }
                }

                if (_cancelRequested)
                {
                    TryDeleteFile(tempPath);
                    errorMessage = "已取消下载。";
                    return null;
                }

                if (!string.IsNullOrEmpty(expectedSha))
                {
                    if (onProgress != null)
                    {
                        InstallProgressInfo p = new InstallProgressInfo();
                        p.StageText = "正在校验文件完整性 (SHA256)...";
                        p.IsIndeterminate = true;
                        onProgress(p);
                    }

                    string actualSha = ComputeSha256(tempPath);
                    if (!actualSha.Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
                    {
                        TryDeleteFile(tempPath);
                        errorMessage = "安装包 SHA256 校验未通过，文件可能已损坏，请重试下载。";
                        return null;
                    }
                }

                if (File.Exists(finalPath))
                {
                    File.Delete(finalPath);
                }
                File.Move(tempPath, finalPath);
                return finalPath;
            }
            catch (Exception ex)
            {
                TryDeleteFile(tempPath);
                if (_cancelRequested)
                    errorMessage = "已取消下载。";
                else
                    errorMessage = "下载失败：" + ex.Message;
                return null;
            }
        }

        public static bool WaitForPortReady(int port, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using (TcpClient client = new TcpClient())
                    {
                        IAsyncResult ar = client.BeginConnect("127.0.0.1", port, null, null);
                        bool connected = ar.AsyncWaitHandle.WaitOne(250);
                        if (connected && client.Connected)
                        {
                            client.EndConnect(ar);
                            return true;
                        }
                    }
                }
                catch { }
                Thread.Sleep(250);
            }
            return false;
        }

        private static string HttpGetString(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "GiteaDesk/1.0";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static string ComputeSha256(string filePath)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }
}
