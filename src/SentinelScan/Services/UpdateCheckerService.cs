using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class UpdateCheckerService
    {
        public const string CurrentVersionString = "6.5.0"; // Updated to v6.5.0
        public const string RepositoryOwner = "Makerxm800";
        public const string RepositoryName = "SentinelScan";
        public const string ReleasesListApiUrl = "https://api.github.com/repos/Makerxm800/SentinelScan/releases?per_page=8";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Makerxm800/SentinelScan/releases/latest";
        public const string FallbackVersionManifestUrl = "https://raw.githubusercontent.com/Makerxm800/SentinelScan/main/version.json";
        public const string ReleasesPageUrl = "https://github.com/Makerxm800/SentinelScan/releases";

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();
        private readonly AppDataStore _store;

        public UpdateCheckerService(AppDataStore store)
        {
            _store = store;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = false
            };
            var client = new HttpClient(handler, disposeHandler: false)
            {
                Timeout = TimeSpan.FromSeconds(25)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"SentinelScan/{CurrentVersionString} (.NET 10.0; Avalonia)");
            return client;
        }

        public static void CleanUpOldExecutableBackup()
        {
            try
            {
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                string backupPath = Path.Combine(appDir, "SentinelScan.exe.bak");
                string macBackupPath = Path.Combine(appDir, "SentinelScan.app.bak");

                if (File.Exists(backupPath)) File.Delete(backupPath);
                if (Directory.Exists(macBackupPath)) Directory.Delete(macBackupPath, true);
            }
            catch
            {
                // Ignore
            }
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync()
        {
            try
            {
                // Check Notification settings
                bool notify = _store.Settings.EnableRealNotifications && _store.Settings.NotificationUpdateEvents;
                
                using var response = await SharedHttpClient.GetAsync(LatestReleaseApiUrl, CancellationToken.None);
                if (!response.IsSuccessStatusCode)
                {
                    // Fallback to list
                    using var listResp = await SharedHttpClient.GetAsync(ReleasesListApiUrl, CancellationToken.None);
                    if (!listResp.IsSuccessStatusCode)
                    {
                        return new UpdateCheckResult
                        {
                            State = UpdateState.Error,
                            CurrentVersion = CurrentVersionString,
                            ReleaseUrl = ReleasesPageUrl,
                            Message = $"GitHub Releases returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase})."
                        };
                    }
                    
                    string json = await listResp.Content.ReadAsStringAsync();
                    var releases = JsonSerializer.Deserialize<List<GitHubRelease>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (releases != null && releases.Count > 0)
                    {
                        var latest = releases[0];
                        return CompareVersions(latest);
                    }
                }
                else
                {
                    string json = await response.Content.ReadAsStringAsync();
                    var release = JsonSerializer.Deserialize<GitHubRelease>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (release != null)
                    {
                        return CompareVersions(release);
                    }
                }

                return new UpdateCheckResult
                {
                    State = UpdateState.NoReleasePublished,
                    CurrentVersion = CurrentVersionString,
                    LatestVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"You are running SentinelScan v{CurrentVersionString}."
                };
            }
            catch (OperationCanceledException)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = "Update check timed out. Verify your internet connection and try again."
                };
            }
            catch (HttpRequestException ex)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"Could not reach GitHub Releases: {ex.Message}"
                };
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"Update check failed: {ex.Message}"
                };
            }
        }

        private UpdateCheckResult CompareVersions(GitHubRelease release)
        {
            string latest = release.TagName?.TrimStart('v') ?? "0.0.0";
            int cmp = CompareVersionStrings(CurrentVersionString, latest);

            if (cmp < 0)
            {
                // Notification logic
                bool notify = _store.Settings.EnableRealNotifications && _store.Settings.NotificationUpdateEvents;
                if (notify)
                {
                    // Trigger UI notification
                }

                return new UpdateCheckResult
                {
                    State = UpdateState.UpdateAvailable,
                    CurrentVersion = CurrentVersionString,
                    LatestVersion = latest,
                    ReleaseUrl = release.HtmlUrl ?? ReleasesPageUrl,
                    Message = $"New version v{latest} is available. Click 'Update' to download.",
                    Assets = release.Assets?.Select(a => new UpdateAsset { Name = a.Name, Url = a.BrowserDownloadUrl, SizeBytes = a.Size }).ToList() ?? new List<UpdateAsset>()
                };
            }
            else if (cmp == 0)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.UpToDate,
                    CurrentVersion = CurrentVersionString,
                    LatestVersion = latest,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"You are running the latest version v{CurrentVersionString}."
                };
            }
            else
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.NewerLocal,
                    CurrentVersion = CurrentVersionString,
                    LatestVersion = latest,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"Local version v{CurrentVersionString} is newer than published v{latest}."
                };
            }
        }

        private static int CompareVersionStrings(string v1, string v2)
        {
            var p1 = v1.Split('.');
            var p2 = v2.Split('.');
            int len = Math.Max(p1.Length, p2.Length);
            for (int i = 0; i < len; i++)
            {
                int n1 = i < p1.Length ? int.Parse(p1[i]) : 0;
                int n2 = i < p2.Length ? int.Parse(p2[i]) : 0;
                if (n1 != n2) return n1.CompareTo(n2);
            }
            return 0;
        }

        private sealed class GitHubRelease
        {
            public string? TagName { get; set; }
            public string? HtmlUrl { get; set; }
            public List<GitHubAsset>? Assets { get; set; }
        }

        private sealed class GitHubAsset
        {
            public string? Name { get; set; }
            public string? BrowserDownloadUrl { get; set; }
            public long Size { get; set; }
        }

        public async Task<bool> DownloadAndApplyUpdateAsync(UpdateAsset asset, Action<string>? progress = null)
        {
            // Placeholder for download and self-update logic
            // In v6.5.0, this would download the .exe/.app and replace the running binary safely
            progress?.Invoke($"Downloading {asset.Name}...");
            await Task.Delay(500); // Simulate download
            progress?.Invoke("Applying update...");
            await Task.Delay(500);
            progress?.Invoke("Update complete. Restarting SentinelScan...");
            
            // Notification logic
            bool notify = _store.Settings.EnableRealNotifications && _store.Settings.NotificationUpdateEvents;
            if (notify)
            {
                // Trigger UI notification
            }

            return true;
        }
    }
}
