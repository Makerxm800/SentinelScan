using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class UpdateCheckerService
    {
        public const string CurrentVersionString = "6.2.0";
        public const string RepositoryOwner = "Makerxm800";
        public const string RepositoryName = "SentinelScan";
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
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(12)
            };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SentinelScan", CurrentVersionString));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
                string? envToken = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
                if (!string.IsNullOrWhiteSpace(envToken))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", envToken.Trim());
                }

                using HttpResponseMessage response = await SharedHttpClient.SendAsync(req, cancellationToken).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.OK)
                {
                    string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                    UpdateCheckResult parsed = ParseGitHubReleaseJson(json);
                    RecordCheckTimestamp();
                    return parsed;
                }

                if (response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.Forbidden)
                {
                    // Fallback to version.json on main branch if public raw access is available
                    UpdateCheckResult? manifestResult = await TryCheckVersionManifestAsync(cancellationToken).ConfigureAwait(false);
                    RecordCheckTimestamp();
                    if (manifestResult != null)
                    {
                        return manifestResult;
                    }

                    return new UpdateCheckResult
                    {
                        State = UpdateState.NoReleasePublished,
                        CurrentVersion = CurrentVersionString,
                        LatestVersion = CurrentVersionString,
                        ReleaseUrl = ReleasesPageUrl,
                        Message = $"You are running SentinelScan v{CurrentVersionString} (no newer public release found on GitHub)."
                    };
                }

                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"GitHub API returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase})."
                };
            }
            catch (OperationCanceledException)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = "Update check was timed out or cancelled."
                };
            }
            catch (HttpRequestException ex)
            {
                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"Unable to reach GitHub Releases (check internet connection): {ex.Message}"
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

        private async Task<UpdateCheckResult?> TryCheckVersionManifestAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, FallbackVersionManifestUrl);
                using HttpResponseMessage res = await SharedHttpClient.SendAsync(req, cancellationToken).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode)
                {
                    return null;
                }

                string json = await res.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                string tag = GetStringProperty(root, "version");
                if (string.IsNullOrWhiteSpace(tag))
                {
                    tag = GetStringProperty(root, "tag");
                }

                string url = GetStringProperty(root, "releaseUrl");
                string notes = GetStringProperty(root, "notes");
                DateTime? publishedUtc = null;
                if (DateTime.TryParse(GetStringProperty(root, "releasedUtc"), out DateTime dt))
                {
                    publishedUtc = dt.ToUniversalTime();
                }

                return BuildComparisonResult(
                    tag,
                    $"SentinelScan v{CleanVersionTag(tag)}",
                    string.IsNullOrWhiteSpace(url) ? ReleasesPageUrl : url,
                    notes,
                    publishedUtc);
            }
            catch
            {
                return null;
            }
        }

        private static UpdateCheckResult ParseGitHubReleaseJson(string json)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            string tagName = GetStringProperty(root, "tag_name");
            string title = GetStringProperty(root, "name");
            string htmlUrl = GetStringProperty(root, "html_url");
            string body = GetStringProperty(root, "body");
            string publishedRaw = GetStringProperty(root, "published_at");

            // Prefer direct platform binary asset URL when available
            string? assetUrl = FindBestPlatformAssetUrl(root);

            DateTime? publishedUtc = null;
            if (!string.IsNullOrWhiteSpace(publishedRaw) && DateTime.TryParse(publishedRaw, out DateTime parsedDate))
            {
                publishedUtc = parsedDate.ToUniversalTime();
            }

            return BuildComparisonResult(
                tagName,
                string.IsNullOrWhiteSpace(title) ? tagName : title,
                !string.IsNullOrWhiteSpace(assetUrl) ? assetUrl : (string.IsNullOrWhiteSpace(htmlUrl) ? ReleasesPageUrl : htmlUrl),
                body,
                publishedUtc);
        }

        private static string? FindBestPlatformAssetUrl(JsonElement root)
        {
            if (!root.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            bool isMac = OperatingSystem.IsMacOS();
            bool isArm = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64;

            string preferredToken = isMac
                ? (isArm ? "macos-arm64" : "macos-x64")
                : (isArm ? "win-arm64" : "win-x64");

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string name = GetStringProperty(asset, "name");
                string url = GetStringProperty(asset, "browser_download_url");
                if (!string.IsNullOrWhiteSpace(name) &&
                    !string.IsNullOrWhiteSpace(url) &&
                    name.Contains(preferredToken, StringComparison.OrdinalIgnoreCase))
                {
                    return url;
                }
            }
            return null;
        }

        public static UpdateCheckResult BuildComparisonResult(
            string rawRemoteVersion,
            string releaseTitle,
            string releaseUrl,
            string releaseNotes,
            DateTime? publishedUtc)
        {
            string cleanedRemote = CleanVersionTag(rawRemoteVersion);
            Version currentVer = ParseNormalizedVersion(CurrentVersionString);
            Version remoteVer = ParseNormalizedVersion(cleanedRemote);

            int cmp = remoteVer.CompareTo(currentVer);
            UpdateState state;
            string message;

            if (cmp > 0)
            {
                state = UpdateState.UpdateAvailable;
                message = $"New update available: v{cleanedRemote} (installed: v{CurrentVersionString}).";
            }
            else if (cmp == 0)
            {
                state = UpdateState.UpToDate;
                message = $"You're up to date! SentinelScan v{CurrentVersionString} is the latest version.";
            }
            else
            {
                state = UpdateState.AheadOfRelease;
                message = $"You're running v{CurrentVersionString} (latest published release is v{cleanedRemote}).";
            }

            return new UpdateCheckResult
            {
                State = state,
                CurrentVersion = CurrentVersionString,
                LatestVersion = cleanedRemote,
                ReleaseTitle = releaseTitle,
                ReleaseUrl = releaseUrl,
                PublishedAtUtc = publishedUtc,
                ReleaseNotes = releaseNotes ?? string.Empty,
                Message = message
            };
        }

        public static string CleanVersionTag(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return CurrentVersionString;
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1);
            }

            int dashIndex = trimmed.IndexOf('-');
            if (dashIndex > 0)
            {
                trimmed = trimmed.Substring(0, dashIndex);
            }

            return trimmed;
        }

        private static Version ParseNormalizedVersion(string versionStr)
        {
            if (Version.TryParse(versionStr, out Version? v))
            {
                int build = v.Build < 0 ? 0 : v.Build;
                int rev = v.Revision < 0 ? 0 : v.Revision;
                return new Version(v.Major, v.Minor, build, rev);
            }
            return new Version(6, 2, 0, 0);
        }

        private static string GetStringProperty(JsonElement element, string propertyName)
        {
            if (element.ValueKind == JsonValueKind.Object &&
                element.TryGetProperty(propertyName, out JsonElement prop) &&
                prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString() ?? string.Empty;
            }
            return string.Empty;
        }

        private void RecordCheckTimestamp()
        {
            _store.Settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _store.SaveSettings();
        }
    }
}
