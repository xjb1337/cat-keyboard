using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public sealed class UpdateReleaseInfo
    {
        public string TagName { get; set; }
        public string Version { get; set; }
        public string Title { get; set; }
        public string ReleaseNotes { get; set; }
        public string HtmlUrl { get; set; }
        public string DownloadUrl { get; set; }
        public long AssetSize { get; set; }
        public bool HasUpdate { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class UpdateService
    {
        [DataContract]
        private sealed class GitHubReleaseDto
        {
            [DataMember(Name = "tag_name")] public string TagName { get; set; }
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "body")] public string Body { get; set; }
            [DataMember(Name = "html_url")] public string HtmlUrl { get; set; }
            [DataMember(Name = "draft")] public bool Draft { get; set; }
            [DataMember(Name = "prerelease")] public bool Prerelease { get; set; }
            [DataMember(Name = "assets")] public List<GitHubAssetDto> Assets { get; set; }
        }

        [DataContract]
        private sealed class GitHubAssetDto
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "browser_download_url")] public string BrowserDownloadUrl { get; set; }
            [DataMember(Name = "size")] public long Size { get; set; }
        }

        private static bool _tlsConfigured;

        private static void EnsureTls12()
        {
            if (_tlsConfigured) return;
            try
            {
                // 3072 = SecurityProtocolType.Tls12 on .NET Framework 4.x
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                ServicePointManager.Expect100Continue = false;
            }
            catch
            {
            }
            _tlsConfigured = true;
        }

        public static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "0.0.0";
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
            }
            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0) s = s.Substring(0, dashIdx);
            int plusIdx = s.IndexOf('+');
            if (plusIdx >= 0) s = s.Substring(0, plusIdx);
            return s.Trim();
        }

        public static int CompareVersions(string left, string right)
        {
            int[] a = ParseVersionParts(left);
            int[] b = ParseVersionParts(right);
            int maxLen = Math.Max(a.Length, b.Length);
            for (int i = 0; i < maxLen; i++)
            {
                int va = i < a.Length ? a[i] : 0;
                int vb = i < b.Length ? b[i] : 0;
                if (va != vb) return va.CompareTo(vb);
            }
            return 0;
        }

        private static int[] ParseVersionParts(string raw)
        {
            string norm = NormalizeVersion(raw);
            string[] tokens = norm.Split('.');
            int[] parts = new int[Math.Max(3, tokens.Length)];
            for (int i = 0; i < tokens.Length; i++)
            {
                int val;
                if (int.TryParse(tokens[i], out val))
                {
                    parts[i] = val;
                }
            }
            return parts;
        }

        public static void CheckForUpdatesAsync(Action<UpdateReleaseInfo> onCompleted)
        {
            Thread worker = new Thread(delegate()
            {
                UpdateReleaseInfo info = CheckForUpdatesSync();
                if (onCompleted != null)
                {
                    onCompleted(info);
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public static UpdateReleaseInfo CheckForUpdatesSync()
        {
            EnsureTls12();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(AppInfo.ReleasesApiUrl);
                req.Method = "GET";
                req.UserAgent = "CatKeyboard/" + AppInfo.Version;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 12000;
                req.ReadWriteTimeout = 12000;
                req.AllowAutoRedirect = true;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null)
                    {
                        return new UpdateReleaseInfo { ErrorMessage = "GitHub 未返回响应内容" };
                    }
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(GitHubReleaseDto));
                    GitHubReleaseDto dto = ser.ReadObject(stream) as GitHubReleaseDto;
                    if (dto == null || string.IsNullOrEmpty(dto.TagName))
                    {
                        return new UpdateReleaseInfo { ErrorMessage = "无法解析 GitHub Release 数据" };
                    }

                    string latestVersion = NormalizeVersion(dto.TagName);
                    string downloadUrl = null;
                    long assetSize = 0;
                    if (dto.Assets != null)
                    {
                        for (int i = 0; i < dto.Assets.Count; i++)
                        {
                            GitHubAssetDto asset = dto.Assets[i];
                            if (asset != null && string.Equals(asset.Name, AppInfo.WindowsAssetName, StringComparison.OrdinalIgnoreCase))
                            {
                                downloadUrl = asset.BrowserDownloadUrl;
                                assetSize = asset.Size;
                                break;
                            }
                        }
                        if (string.IsNullOrEmpty(downloadUrl))
                        {
                            for (int i = 0; i < dto.Assets.Count; i++)
                            {
                                GitHubAssetDto asset = dto.Assets[i];
                                if (asset != null && asset.Name != null &&
                                    asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    downloadUrl = asset.BrowserDownloadUrl;
                                    assetSize = asset.Size;
                                    break;
                                }
                            }
                        }
                    }

                    return new UpdateReleaseInfo
                    {
                        TagName = dto.TagName,
                        Version = latestVersion,
                        Title = string.IsNullOrEmpty(dto.Name) ? dto.TagName : dto.Name,
                        ReleaseNotes = dto.Body ?? string.Empty,
                        HtmlUrl = string.IsNullOrEmpty(dto.HtmlUrl) ? AppInfo.ReleasesPageUrl : dto.HtmlUrl,
                        DownloadUrl = downloadUrl,
                        AssetSize = assetSize,
                        HasUpdate = CompareVersions(latestVersion, AppInfo.Version) > 0
                    };
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.Forbidden)
                {
                    return new UpdateReleaseInfo { ErrorMessage = "GitHub API 请求频率受限，请稍后再试" };
                }
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotFound)
                {
                    return new UpdateReleaseInfo { ErrorMessage = "尚未找到已发布的 Release 版本" };
                }
                return new UpdateReleaseInfo { ErrorMessage = "连接 GitHub 失败：" + wex.Message };
            }
            catch (Exception ex)
            {
                return new UpdateReleaseInfo { ErrorMessage = "检查更新失败：" + ex.Message };
            }
        }

        public static void DownloadAndStageUpdateAsync(
            UpdateReleaseInfo release,
            Action<int> onProgressPercent,
            Action<string, string> onCompleted)
        {
            Thread worker = new Thread(delegate()
            {
                string downloadedPath = null;
                string error = null;
                try
                {
                    if (release == null || string.IsNullOrEmpty(release.DownloadUrl))
                    {
                        throw new InvalidOperationException("该版本未附带 Windows 安装文件");
                    }

                    EnsureTls12();
                    string tempDir = Path.Combine(Path.GetTempPath(), "CatKeyboardUpdate");
                    if (!Directory.Exists(tempDir))
                    {
                        Directory.CreateDirectory(tempDir);
                    }
                    string safeVer = NormalizeVersion(release.Version).Replace('.', '_');
                    string targetPath = Path.Combine(tempDir, "CatKeyboard_" + safeVer + ".exe");
                    string partPath = targetPath + ".part";
                    if (File.Exists(partPath)) File.Delete(partPath);

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(release.DownloadUrl);
                    req.Method = "GET";
                    req.UserAgent = "CatKeyboard/" + AppInfo.Version;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;
                    req.AllowAutoRedirect = true;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream input = resp.GetResponseStream())
                    {
                        if (input == null)
                        {
                            throw new IOException("下载流为空");
                        }
                        long totalBytes = resp.ContentLength > 0 ? resp.ContentLength : release.AssetSize;
                        long received = 0;
                        int lastPct = -1;
                        byte[] buffer = new byte[16384];

                        using (FileStream output = File.Create(partPath))
                        {
                            int read;
                            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                output.Write(buffer, 0, read);
                                received += read;
                                if (totalBytes > 0 && onProgressPercent != null)
                                {
                                    int pct = (int)Math.Min(100L, (received * 100L) / totalBytes);
                                    if (pct != lastPct)
                                    {
                                        lastPct = pct;
                                        onProgressPercent(pct);
                                    }
                                }
                            }
                            output.Flush(true);
                        }
                    }

                    if (!IsValidPeExecutable(partPath))
                    {
                        try { File.Delete(partPath); } catch { }
                        throw new InvalidDataException("下载的文件校验失败（非有效 Windows 可执行程序）");
                    }

                    if (File.Exists(targetPath)) File.Delete(targetPath);
                    File.Move(partPath, targetPath);
                    downloadedPath = targetPath;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                if (onCompleted != null)
                {
                    onCompleted(downloadedPath, error);
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private static bool IsValidPeExecutable(string filePath)
        {
            try
            {
                FileInfo fi = new FileInfo(filePath);
                if (!fi.Exists || fi.Length < 4096) return false;
                byte[] header = new byte[2];
                using (FileStream fs = File.OpenRead(filePath))
                {
                    if (fs.Read(header, 0, 2) != 2) return false;
                }
                return header[0] == (byte)'M' && header[1] == (byte)'Z';
            }
            catch
            {
                return false;
            }
        }

        public static bool LaunchSelfReplaceAndRestart(string stagedExePath, out string error)
        {
            error = null;
            try
            {
                string currentExe = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe))
                {
                    error = "无法定位当前程序路径";
                    return false;
                }

                // Check write permission to target directory
                string targetDir = Path.GetDirectoryName(currentExe);
                string probePath = Path.Combine(targetDir, ".ck_update_probe_" + Guid.NewGuid().ToString("N"));
                try
                {
                    File.WriteAllText(probePath, "ok");
                    File.Delete(probePath);
                }
                catch
                {
                    error = "当前目录无写入权限，请将 CatKeyboard.exe 移至普通目录或在浏览器手动下载更新";
                    return false;
                }

                int currentPid = Process.GetCurrentProcess().Id;
                string scriptPath = Path.Combine(Path.GetTempPath(), "CatKeyboardUpdate", "apply_update_" + currentPid + ".ps1");
                string escStaged = stagedExePath.Replace("'", "''");
                string escTarget = currentExe.Replace("'", "''");
                string escScript = scriptPath.Replace("'", "''");

                StringBuilder ps = new StringBuilder();
                ps.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
                ps.AppendLine("$pidToWait = " + currentPid);
                ps.AppendLine("for ($i = 0; $i -lt 80; $i++) {");
                ps.AppendLine("    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }");
                ps.AppendLine("    Start-Sleep -Milliseconds 150");
                ps.AppendLine("}");
                ps.AppendLine("Start-Sleep -Milliseconds 200");
                ps.AppendLine("$src = '" + escStaged + "'");
                ps.AppendLine("$dst = '" + escTarget + "'");
                ps.AppendLine("$ok = $false");
                ps.AppendLine("for ($r = 0; $r -lt 20; $r++) {");
                ps.AppendLine("    try {");
                ps.AppendLine("        Copy-Item -LiteralPath $src -Destination $dst -Force -ErrorAction Stop");
                ps.AppendLine("        $ok = $true");
                ps.AppendLine("        break");
                ps.AppendLine("    } catch {");
                ps.AppendLine("        Start-Sleep -Milliseconds 250");
                ps.AppendLine("    }");
                ps.AppendLine("}");
                ps.AppendLine("if ($ok) {");
                ps.AppendLine("    Remove-Item -LiteralPath $src -Force -ErrorAction SilentlyContinue");
                ps.AppendLine("    Start-Process -FilePath $dst -ArgumentList '--relaunch'");
                ps.AppendLine("} else {");
                ps.AppendLine("    Start-Process -FilePath $dst -ArgumentList '--relaunch'");
                ps.AppendLine("}");
                ps.AppendLine("Remove-Item -LiteralPath '" + escScript + "' -Force -ErrorAction SilentlyContinue");

                // Windows PowerShell 5.1 needs the BOM to read non-ASCII paths as UTF-8.
                File.WriteAllText(scriptPath, ps.ToString(), new UTF8Encoding(true));

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = "启动更新器失败：" + ex.Message;
                return false;
            }
        }
    }
}
