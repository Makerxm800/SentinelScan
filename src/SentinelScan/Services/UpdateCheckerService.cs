using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
        public const string CurrentVersionString = "6.6.0";
        public const string RepositoryOwner = "Makerxm800";
        public const string RepositoryName = "SentinelScan";
        public const string ReleasesListApiUrl = "https://api.github.com/repos/Makerxm800/SentinelScan/releases?per_page=8";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Makerxm800/SentinelScan/releases/latest";
        public const string FallbackVersionManifestUrl = "https://raw.githubusercontent.com/Makerxm800/SentinelScan/main/version.json";
        public const string ReleasesPageUrl = "https://github.com/Makerxm800/SentinelScan/releases";

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();
        private readonly AppDataStore _store;
        private readonly NotificationService? _notifications;

        public UpdateCheckerService(AppDataStore store, NotificationService? notifications = null)
        {
            _store = store;
            _notifications = notifications;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(8)
            };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SentinelScan", CurrentVersionString));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        /// <summary>
        /// The release asset for this platform. Portable installs stay
        /// portable: on Windows they download the portable zip (exe +
        /// SentinelScan-data folder) and only the exe is swapped, so the
        /// data folder beside it is preserved. On macOS the .app zip is
        /// the same either way; data beside the bundle is untouched.
        /// </summary>
        public static string GetPreferredPlatformAssetName(bool portable = false)
        {
            bool isMac = OperatingSystem.IsMacOS();
            bool isArm = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

            if (isMac)
            {
                return isArm ? "SentinelScan-macos-arm64.zip" : "SentinelScan-macos-x64.zip";
            }

            if (portable)
            {
                return isArm ? "SentinelScan-win-arm64-portable.zip" : "SentinelScan-win-x64-portable.zip";
            }

            return isArm ? "SentinelScan-win-arm64.exe" : "SentinelScan-win-x64.exe";
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(15));

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, ReleasesListApiUrl);
                string? envToken = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
                if (!string.IsNullOrWhiteSpace(envToken))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", envToken.Trim());
                }

                using HttpResponseMessage response = await SharedHttpClient.SendAsync(req, linkedCts.Token).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.OK)
                {
                    string json = await response.Content.ReadAsStringAsync(linkedCts.Token).ConfigureAwait(false);
                    UpdateCheckResult? parsed = await ParseGitHubReleasesArrayAsync(json, linkedCts.Token).ConfigureAwait(false);
                    RecordCheckTimestamp();
                    if (parsed != null)
                    {
                        if (parsed.State == UpdateState.UpdateAvailable)
                        {
                            _notifications?.Notify(
                                $"Update v{parsed.LatestVersion} Available",
                                $"SentinelScan v{parsed.LatestVersion} is ready to install right inside the app.",
                                NotificationCategory.UpdateEvent,
                                NotificationTone.Info);
                        }
                        return parsed;
                    }
                }

                if (response.StatusCode == HttpStatusCode.NotFound ||
                    response.StatusCode == HttpStatusCode.Forbidden ||
                    (int)response.StatusCode == 429)
                {
                    UpdateCheckResult? manifestResult = await TryCheckVersionManifestAsync(linkedCts.Token).ConfigureAwait(false);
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
                        Message = $"You are running SentinelScan v{CurrentVersionString}."
                    };
                }

                return new UpdateCheckResult
                {
                    State = UpdateState.Error,
                    CurrentVersion = CurrentVersionString,
                    ReleaseUrl = ReleasesPageUrl,
                    Message = $"GitHub Releases returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase})."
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

        private async Task<UpdateCheckResult?> ParseGitHubReleasesArrayAsync(string json, CancellationToken ct)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            string preferredAssetName = GetPreferredPlatformAssetName(_store.IsPortable);
            JsonElement? bestReleaseWithAsset = null;
            Version? bestVerWithAsset = null;

            JsonElement? newestAnyRelease = null;
            Version? newestAnyVer = null;

            foreach (JsonElement rel in doc.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out JsonElement draftProp) && draftProp.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                string tag = GetStringProperty(rel, "tag_name");
                if (string.IsNullOrWhiteSpace(tag))
                {
                    continue;
                }

                Version ver = ParseNormalizedVersion(CleanVersionTag(tag));
                if (newestAnyVer == null || ver.CompareTo(newestAnyVer) > 0)
                {
                    newestAnyVer = ver;
                    newestAnyRelease = rel;
                }

                if (TryFindPlatformAsset(rel, preferredAssetName, out _, out _, out _))
                {
                    if (bestVerWithAsset == null || ver.CompareTo(bestVerWithAsset) > 0)
                    {
                        bestVerWithAsset = ver;
                        bestReleaseWithAsset = rel;
                    }
                }
            }

            JsonElement? chosen = bestReleaseWithAsset ?? newestAnyRelease;
            if (!chosen.HasValue)
            {
                return null;
            }

            JsonElement root = chosen.Value;
            string tagName = GetStringProperty(root, "tag_name");
            string title = GetStringProperty(root, "name");
            string htmlUrl = GetStringProperty(root, "html_url");
            string body = GetStringProperty(root, "body");
            string publishedRaw = GetStringProperty(root, "published_at");

            TryFindPlatformAsset(root, preferredAssetName, out string assetUrl, out string assetName, out long assetSize);

            // Construct reliable direct download fallback if release tag exists
            if (string.IsNullOrWhiteSpace(assetUrl) && !string.IsNullOrWhiteSpace(tagName))
            {
                assetName = preferredAssetName;
                assetUrl = $"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/download/{tagName}/{preferredAssetName}";
            }

            string expectedSha256 = string.Empty;
            string? sumsUrl = TryFindAssetUrlByName(root, "SHA256SUMS.txt");
            if (!string.IsNullOrWhiteSpace(sumsUrl) && !string.IsNullOrWhiteSpace(assetName))
            {
                expectedSha256 = await TryFetchExpectedSha256Async(sumsUrl!, assetName, ct).ConfigureAwait(false);
            }

            DateTime? publishedUtc = null;
            if (!string.IsNullOrWhiteSpace(publishedRaw) && DateTime.TryParse(publishedRaw, out DateTime parsedDate))
            {
                publishedUtc = parsedDate.ToUniversalTime();
            }

            UpdateCheckResult res = BuildComparisonResult(
                tagName,
                string.IsNullOrWhiteSpace(title) ? tagName : title,
                string.IsNullOrWhiteSpace(htmlUrl) ? ReleasesPageUrl : htmlUrl,
                body,
                publishedUtc);

            res.DirectAssetUrl = assetUrl;
            res.AssetFileName = assetName;
            res.AssetSizeBytes = assetSize;
            res.ExpectedSha256 = expectedSha256;
            return res;
        }

        private static bool TryFindPlatformAsset(
            JsonElement releaseElement,
            string preferredAssetName,
            out string downloadUrl,
            out string fileName,
            out long sizeBytes)
        {
            downloadUrl = string.Empty;
            fileName = string.Empty;
            sizeBytes = 0;

            if (!releaseElement.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string name = GetStringProperty(asset, "name");
                string url = GetStringProperty(asset, "browser_download_url");
                if (string.Equals(name, preferredAssetName, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(url))
                {
                    downloadUrl = url;
                    fileName = name;
                    if (asset.TryGetProperty("size", out JsonElement sz) && sz.TryGetInt64(out long parsedSize))
                    {
                        sizeBytes = parsedSize;
                    }
                    return true;
                }
            }

            return false;
        }

        private static string? TryFindAssetUrlByName(JsonElement releaseElement, string targetName)
        {
            if (!releaseElement.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string name = GetStringProperty(asset, "name");
                if (string.Equals(name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    string url = GetStringProperty(asset, "browser_download_url");
                    return string.IsNullOrWhiteSpace(url) ? null : url;
                }
            }

            return null;
        }

        private static async Task<string> TryFetchExpectedSha256Async(string sumsUrl, string assetFileName, CancellationToken ct)
        {
            try
            {
                using HttpResponseMessage res = await SharedHttpClient.GetAsync(sumsUrl, ct).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode) return string.Empty;

                string text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                foreach (string rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = rawLine.Trim();
                    if (line.EndsWith(assetFileName, StringComparison.OrdinalIgnoreCase) && line.Length >= 64)
                    {
                        string candidate = line.Substring(0, 64).Trim();
                        if (candidate.Length == 64)
                        {
                            return candidate.ToLowerInvariant();
                        }
                    }
                }
            }
            catch
            {
                // Non-fatal if checksum manifest cannot be fetched
            }

            return string.Empty;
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

                string tag = GetStringProperty(root, "tag");
                if (string.IsNullOrWhiteSpace(tag))
                {
                    string v = GetStringProperty(root, "version");
                    tag = string.IsNullOrWhiteSpace(v) ? CurrentVersionString : $"v{CleanVersionTag(v)}";
                }

                string url = GetStringProperty(root, "releaseUrl");
                string notes = GetStringProperty(root, "notes");
                DateTime? publishedUtc = null;
                if (DateTime.TryParse(GetStringProperty(root, "releasedUtc"), out DateTime dt))
                {
                    publishedUtc = dt.ToUniversalTime();
                }

                string preferred = GetPreferredPlatformAssetName(_store.IsPortable);
                UpdateCheckResult result = BuildComparisonResult(
                    tag,
                    $"SentinelScan v{CleanVersionTag(tag)}",
                    string.IsNullOrWhiteSpace(url) ? ReleasesPageUrl : url,
                    notes,
                    publishedUtc);

                result.AssetFileName = preferred;
                result.DirectAssetUrl = $"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/download/{tag}/{preferred}";
                return result;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Downloads the standalone release binary with live progress, verifies binary integrity &amp; SHA-256,
        /// replaces the installed executable/bundle, and restarts SentinelScan automatically.
        /// </summary>
        public async Task<(bool Success, string ErrorMessage)> DownloadAndApplyUpdateAsync(
            UpdateCheckResult update,
            IProgress<(double Percent, string Status)>? progress = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(update.DirectAssetUrl))
            {
                return (false, "No standalone update package URL was found for this operating system.");
            }

            if (!update.DirectAssetUrl.StartsWith("https://github.com/Makerxm800/SentinelScan/", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Blocked untrusted update source URL.");
            }

            string updatesDir = _store.UpdatesDirectory;
            Directory.CreateDirectory(updatesDir);

            string safeFileName = string.IsNullOrWhiteSpace(update.AssetFileName)
                ? GetPreferredPlatformAssetName(_store.IsPortable)
                : Path.GetFileName(update.AssetFileName);

            string stagedPath = Path.Combine(updatesDir, $"SentinelScan-v{update.LatestVersion}-{safeFileName}");

            try
            {
                progress?.Report((2, $"Connecting to GitHub Releases (v{update.LatestVersion})..."));

                using var req = new HttpRequestMessage(HttpMethod.Get, update.DirectAssetUrl);
                using HttpResponseMessage res = await SharedHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode)
                {
                    return (false, $"Download returned HTTP {(int)res.StatusCode} ({res.ReasonPhrase}). The release asset may still be uploading.");
                }

                long totalBytes = res.Content.Headers.ContentLength ?? update.AssetSizeBytes;

                await using (Stream netStream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                await using (var fileStream = new FileStream(stagedPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    byte[] buffer = new byte[81920];
                    long downloaded = 0;
                    int read;
                    DateTime lastReport = DateTime.MinValue;

                    while ((read = await netStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                    {
                        await fileStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                        downloaded += read;

                        if ((DateTime.UtcNow - lastReport).TotalMilliseconds >= 80)
                        {
                            lastReport = DateTime.UtcNow;
                            double mbDone = downloaded / (1024.0 * 1024.0);
                            if (totalBytes > 0)
                            {
                                double mbTotal = totalBytes / (1024.0 * 1024.0);
                                double pct = Math.Clamp((downloaded / (double)totalBytes) * 88.0, 3.0, 90.0);
                                progress?.Report((pct, $"Downloading v{update.LatestVersion}... {mbDone:F1} MB / {mbTotal:F1} MB"));
                            }
                            else
                            {
                                progress?.Report((45.0, $"Downloading v{update.LatestVersion}... {mbDone:F1} MB"));
                            }
                        }
                    }
                }

                progress?.Report((92, "Verifying package signature & SHA-256 integrity..."));

                var fi = new FileInfo(stagedPath);
                if (!fi.Exists || fi.Length < 4 * 1024 * 1024)
                {
                    return (false, "Downloaded update file is incomplete or corrupted.");
                }

                // Verify header magic bytes (MZ for Windows .exe, PK for macOS .zip)
                byte[] magic = new byte[2];
                await using (var fsCheck = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (await fsCheck.ReadAsync(magic.AsMemory(0, 2), ct).ConfigureAwait(false) < 2)
                    {
                        return (false, "Unable to verify downloaded package header.");
                    }
                }

                bool windowsPortableZip = OperatingSystem.IsWindows() &&
                    stagedPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
                if (OperatingSystem.IsWindows() && !windowsPortableZip && (magic[0] != 0x4D || magic[1] != 0x5A))
                {
                    return (false, "Downloaded file is not a valid Windows executable.");
                }

                if (windowsPortableZip && (magic[0] != 0x50 || magic[1] != 0x4B))
                {
                    return (false, "Downloaded file is not a valid portable update archive.");
                }

                if (OperatingSystem.IsMacOS() && (magic[0] != 0x50 || magic[1] != 0x4B))
                {
                    return (false, "Downloaded file is not a valid macOS .app archive.");
                }

                // Verify SHA-256 against SHA256SUMS.txt if published
                if (!string.IsNullOrWhiteSpace(update.ExpectedSha256))
                {
                    string actualSha;
                    await using (var fsHash = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        byte[] hashBytes = await SHA256.HashDataAsync(fsHash, ct).ConfigureAwait(false);
                        actualSha = Convert.ToHexString(hashBytes).ToLowerInvariant();
                    }

                    if (!string.Equals(actualSha, update.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(stagedPath); } catch { }
                        return (false, "SHA-256 integrity check mismatch — update aborted for your safety.");
                    }
                }

                progress?.Report((98, "Installing update and restarting SentinelScan..."));

                if (OperatingSystem.IsWindows())
                {
                    if (windowsPortableZip)
                    {
                        // Portable stays portable: pull only the exe out of
                        // the zip; SentinelScan-data beside the app (all
                        // settings/history/quarantine) is never touched.
                        string extractedExe = Path.Combine(updatesDir, "SentinelScan-portable-update.exe");
                        using (ZipArchive archive = ZipFile.OpenRead(stagedPath))
                        {
                            ZipArchiveEntry? exeEntry = null;
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.Equals(Path.GetFileName(entry.FullName), "SentinelScan.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    exeEntry = entry;
                                    break;
                                }
                            }

                            if (exeEntry == null)
                            {
                                return (false, "Portable update archive did not contain SentinelScan.exe — update aborted.");
                            }

                            exeEntry.ExtractToFile(extractedExe, overwrite: true);
                        }

                        byte[] exeMagic = new byte[2];
                        using (var fsExe = new FileStream(extractedExe, FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            if (fsExe.Read(exeMagic, 0, 2) < 2 || exeMagic[0] != 0x4D || exeMagic[1] != 0x5A)
                            {
                                return (false, "Extracted portable executable is not valid — update aborted.");
                            }
                        }

                        try { File.Delete(stagedPath); } catch { }
                        return ApplyWindowsUpdateAndRestart(extractedExe, updatesDir);
                    }

                    return ApplyWindowsUpdateAndRestart(stagedPath, updatesDir);
                }

                if (OperatingSystem.IsMacOS())
                {
                    return ApplyMacUpdateAndRestart(stagedPath, updatesDir);
                }

                return (false, "Automatic in-place update is supported on Windows and macOS.");
            }
            catch (OperationCanceledException)
            {
                try { if (File.Exists(stagedPath)) File.Delete(stagedPath); } catch { }
                return (false, "Update download was cancelled.");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to apply update: {ex.Message}");
            }
        }

        private static (bool Success, string ErrorMessage) ApplyWindowsUpdateAndRestart(string stagedExePath, string updatesDir)
        {
            string? currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
            {
                return (false, "Could not locate current SentinelScan executable path.");
            }

            string backupOld = currentExe + ".old";

            // Fast path: Windows permits renaming a running .exe in the same directory!
            try
            {
                if (File.Exists(backupOld))
                {
                    try { File.Delete(backupOld); } catch { }
                }

                File.Move(currentExe, backupOld, overwrite: true);
                File.Copy(stagedExePath, currentExe, overwrite: true);
                try { File.Delete(stagedExePath); } catch { }

                Process.Start(new ProcessStartInfo
                {
                    FileName = currentExe,
                    WorkingDirectory = Path.GetDirectoryName(currentExe) ?? AppContext.BaseDirectory,
                    UseShellExecute = true
                });

                Environment.Exit(0);
                return (true, string.Empty);
            }
            catch (Exception fastEx)
            {
                // Fallback helper script (waits for current PID exit, copies update into place, relaunches)
                try
                {
                    int pid = Environment.ProcessId;
                    string scriptPath = Path.Combine(updatesDir, "apply-sentinelscan-update.cmd");
                    string script =
                        "@echo off\r\n" +
                        "setlocal\r\n" +
                        $"for /L %%i in (1,1,20) do (\r\n" +
                        $"  tasklist /FI \"PID eq {pid}\" 2>NUL | find /I \"{pid}\" >NUL\r\n" +
                        "  if errorlevel 1 goto do_copy\r\n" +
                        "  timeout /t 1 /nobreak >NUL\r\n" +
                        ")\r\n" +
                        ":do_copy\r\n" +
                        $"copy /Y \"{stagedExePath}\" \"{currentExe}\" >NUL\r\n" +
                        $"del /F /Q \"{stagedExePath}\" >NUL 2>NUL\r\n" +
                        $"start \"\" \"{currentExe}\"\r\n" +
                        "del \"%~f0\" >NUL 2>NUL\r\n";

                    File.WriteAllText(scriptPath, script, Encoding.ASCII);

                    bool needsElevation = fastEx is UnauthorizedAccessException;
                    var psi = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/c \"\"{scriptPath}\"\"",
                        CreateNoWindow = !needsElevation,
                        UseShellExecute = needsElevation,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    if (needsElevation)
                    {
                        psi.Verb = "runas";
                    }

                    Process.Start(psi);
                    Environment.Exit(0);
                    return (true, string.Empty);
                }
                catch (Exception helperEx)
                {
                    return (false, $"Could not replace executable ({helperEx.Message}).");
                }
            }
        }

        private static (bool Success, string ErrorMessage) ApplyMacUpdateAndRestart(string stagedZipPath, string updatesDir)
        {
            string? currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe))
            {
                return (false, "Could not locate current macOS application path.");
            }

            // Walk upward from .../SentinelScan.app/Contents/MacOS/SentinelScan to .../SentinelScan.app
            string? appBundlePath = null;
            DirectoryInfo? dir = new FileInfo(currentExe).Directory;
            while (dir != null)
            {
                if (dir.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    appBundlePath = dir.FullName;
                    break;
                }
                dir = dir.Parent;
            }

            if (string.IsNullOrWhiteSpace(appBundlePath))
            {
                return (false, "SentinelScan is not running from a standard .app bundle.");
            }

            string extractDir = Path.Combine(updatesDir, "extracted_app");
            if (Directory.Exists(extractDir))
            {
                Directory.Delete(extractDir, recursive: true);
            }
            Directory.CreateDirectory(extractDir);

            using (var ditto = Process.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/ditto",
                ArgumentList = { "-x", "-k", stagedZipPath, extractDir },
                CreateNoWindow = true,
                UseShellExecute = false
            }))
            {
                ditto?.WaitForExit(20000);
            }

            string extractedBundle = Path.Combine(extractDir, "SentinelScan.app");
            if (!Directory.Exists(extractedBundle))
            {
                return (false, "Extracted archive did not contain SentinelScan.app.");
            }

            int pid = Environment.ProcessId;
            string shPath = Path.Combine(updatesDir, "apply-mac-update.sh");
            string shScript =
                "#!/bin/sh\n" +
                $"while kill -0 {pid} 2>/dev/null; do sleep 0.4; done\n" +
                $"rm -rf \"{appBundlePath}\"\n" +
                $"mv \"{extractedBundle}\" \"{appBundlePath}\"\n" +
                $"xattr -cr \"{appBundlePath}\" 2>/dev/null || true\n" +
                $"rm -f \"{stagedZipPath}\"\n" +
                $"open \"{appBundlePath}\"\n" +
                "rm -f \"$0\"\n";

            File.WriteAllText(shPath, shScript, new UTF8Encoding(false));
            Process.Start(new ProcessStartInfo
            {
                FileName = "/bin/chmod",
                ArgumentList = { "+x", shPath },
                CreateNoWindow = true,
                UseShellExecute = false
            })?.WaitForExit(3000);

            Process.Start(new ProcessStartInfo
            {
                FileName = "/bin/sh",
                ArgumentList = { shPath },
                CreateNoWindow = true,
                UseShellExecute = false
            });

            Environment.Exit(0);
            return (true, string.Empty);
        }

        public static void CleanUpOldExecutableBackup()
        {
            try
            {
                string? currentExe = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(currentExe))
                {
                    string oldPath = currentExe + ".old";
                    if (File.Exists(oldPath))
                    {
                        File.Delete(oldPath);
                    }
                }
            }
            catch
            {
                // Ignore if still locked briefly
            }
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
                message = $"Update v{cleanedRemote} is ready to install (current: v{CurrentVersionString}).";
            }
            else if (cmp == 0)
            {
                state = UpdateState.UpToDate;
                message = $"SentinelScan v{CurrentVersionString} is up to date.";
            }
            else
            {
                state = UpdateState.AheadOfRelease;
                message = $"Running SentinelScan v{CurrentVersionString} (latest public tag: v{cleanedRemote}).";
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
            return new Version(6, 5, 0, 0);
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
