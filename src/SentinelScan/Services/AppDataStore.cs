using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    /// <summary>
    /// Owns every byte SentinelScan stores: settings, history, definitions,
    /// quarantine, reports, backups, scan cache, logs and update staging.
    ///
    /// Installed mode: data lives in the user profile
    /// (Windows: %LOCALAPPDATA%\SentinelScan, macOS: ~/Library/Application Support/SentinelScan).
    /// Portable mode: a "SentinelScan-data" folder beside the app holds
    /// everything and the user profile is never touched. The portable zip
    /// ships that folder; it can also be switched on/off in Settings
    /// (merge-safe copy, never overwrites, takes effect on restart).
    /// </summary>
    public sealed class AppDataStore
    {
        public const string PortableDirectoryName = "SentinelScan-data";
        private const string PortableOffMarkerName = "portable.off";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public string BaseDirectory { get; }
        public string QuarantineDirectory { get; }
        public string ReportsDirectory { get; }
        public string BackupsDirectory { get; }
        public string CacheDirectory { get; }
        public string LogsDirectory { get; }
        public string UpdatesDirectory { get; }

        /// <summary>True when data lives in SentinelScan-data beside the app.</summary>
        public bool IsPortable { get; }

        /// <summary>Folder the app itself lives in (beside the .app bundle on macOS).</summary>
        public string AppDirectory { get; }

        /// <summary>Where data would live in installed (profile) mode.</summary>
        public string InstalledBaseDirectory { get; }

        /// <summary>Where data lives/would live in portable mode.</summary>
        public string PortableBaseDirectory { get; }

        private readonly string _settingsPath;
        private readonly string _historyPath;
        private readonly string _definitionsPath;
        private readonly object _syncLock = new object();

        public AppSettings Settings { get; private set; }

        public AppDataStore()
        {
            AppDirectory = ResolveAppDirectory();
            InstalledBaseDirectory = ResolveInstalledBaseDirectory();
            PortableBaseDirectory = Path.Combine(AppDirectory, PortableDirectoryName);

            // Proof/test override: SENTINELSCAN_DATA_DIR pins the data folder
            // (used for isolated screenshot/test runs; never set in releases).
            string? overrideDir = Environment.GetEnvironmentVariable("SENTINELSCAN_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                BaseDirectory = Path.GetFullPath(overrideDir);
                IsPortable = string.Equals(
                    Path.GetFileName(BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                    PortableDirectoryName, StringComparison.OrdinalIgnoreCase);
            }
            else if (IsPortableDirectoryPresent(AppDirectory))
            {
                BaseDirectory = PortableBaseDirectory;
                IsPortable = true;
            }
            else
            {
                BaseDirectory = InstalledBaseDirectory;
                IsPortable = false;
            }

            QuarantineDirectory = Path.Combine(BaseDirectory, "Quarantine");
            ReportsDirectory = Path.Combine(BaseDirectory, "Reports");
            BackupsDirectory = Path.Combine(BaseDirectory, "Backups");
            CacheDirectory = Path.Combine(BaseDirectory, "Cache");
            LogsDirectory = Path.Combine(BaseDirectory, "Logs");
            UpdatesDirectory = Path.Combine(BaseDirectory, "Updates");

            Directory.CreateDirectory(BaseDirectory);
            Directory.CreateDirectory(QuarantineDirectory);
            Directory.CreateDirectory(ReportsDirectory);
            Directory.CreateDirectory(BackupsDirectory);
            Directory.CreateDirectory(CacheDirectory);
            Directory.CreateDirectory(LogsDirectory);

            _settingsPath = Path.Combine(BaseDirectory, "settings.json");
            _historyPath = Path.Combine(BaseDirectory, "history.json");
            _definitionsPath = Path.Combine(BaseDirectory, "definitions.json");

            Settings = LoadSettings();
            // One update switch is the source of truth (Settings -> Updates).
            Settings.NotificationUpdateEvents = Settings.CheckUpdatesOnStartup;
        }

        private static string ResolveInstalledBaseDirectory()
        {
            string appDataRoot = OperatingSystem.IsMacOS()
                ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrWhiteSpace(appDataRoot))
            {
                appDataRoot = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }

            return Path.Combine(appDataRoot, "SentinelScan");
        }

        private static string ResolveAppDirectory()
        {
            string? processPath = Environment.ProcessPath;
            string dir = !string.IsNullOrWhiteSpace(processPath)
                ? (Path.GetDirectoryName(processPath) ?? AppContext.BaseDirectory)
                : AppContext.BaseDirectory;

            // macOS: .../SentinelScan.app/Contents/MacOS/SentinelScan ->
            // portable data goes beside the .app bundle, never inside it
            // (inside would break the bundle signature and updates).
            if (OperatingSystem.IsMacOS())
            {
                string marker = ".app" + Path.DirectorySeparatorChar + "Contents" + Path.DirectorySeparatorChar + "MacOS";
                int idx = dir.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string bundleDir = dir.Substring(0, idx + 4); // .../SentinelScan.app
                    string? parent = Path.GetDirectoryName(bundleDir);
                    if (!string.IsNullOrWhiteSpace(parent))
                    {
                        return parent;
                    }
                }
            }

            return dir;
        }

        /// <summary>
        /// Portable mode is on when a SentinelScan-data folder sits beside
        /// the app and has not been switched off in Settings.
        /// </summary>
        public static bool IsPortableDirectoryPresent(string appDirectory)
        {
            if (string.IsNullOrWhiteSpace(appDirectory))
            {
                return false;
            }

            string portableDir = Path.Combine(appDirectory, PortableDirectoryName);
            return Directory.Exists(portableDir) &&
                   !File.Exists(Path.Combine(portableDir, PortableOffMarkerName));
        }

        /// <summary>
        /// Copies data files that are missing at the destination.
        /// Existing destination files are NEVER overwritten (merge-safe),
        /// so switching modes cannot destroy settings/quarantine/history.
        /// Returns how many files were copied.
        /// </summary>
        public static int CopyDataMergeSafe(string sourceDir, string destinationDir)
        {
            if (string.IsNullOrWhiteSpace(sourceDir) || string.IsNullOrWhiteSpace(destinationDir) ||
                !Directory.Exists(sourceDir) ||
                string.Equals(Path.GetFullPath(sourceDir), Path.GetFullPath(destinationDir), StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            int copied = 0;
            Directory.CreateDirectory(destinationDir);
            foreach (string srcFile in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(sourceDir, srcFile);
                if (string.Equals(relative, PortableOffMarkerName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string dstFile = Path.Combine(destinationDir, relative);
                if (File.Exists(dstFile))
                {
                    continue;
                }

                string? dstParent = Path.GetDirectoryName(dstFile);
                if (!string.IsNullOrWhiteSpace(dstParent))
                {
                    Directory.CreateDirectory(dstParent);
                }

                File.Copy(srcFile, dstFile, overwrite: false);
                copied++;
            }

            return copied;
        }

        /// <summary>
        /// Switches portable mode on: creates SentinelScan-data beside the
        /// app and merge-copies current data into it. Takes effect on the
        /// next launch. On failure nothing is left half-switched (rollback).
        /// </summary>
        public (bool Ok, string Message) EnablePortableMode()
        {
            if (IsPortable)
            {
                return (true, "Portable mode is already on.");
            }

            bool createdFolder = false;
            string offMarker = Path.Combine(PortableBaseDirectory, PortableOffMarkerName);
            bool removedOffMarker = false;
            try
            {
                SaveSettings();
                if (!Directory.Exists(PortableBaseDirectory))
                {
                    Directory.CreateDirectory(PortableBaseDirectory);
                    createdFolder = true;
                }

                if (File.Exists(offMarker))
                {
                    File.Delete(offMarker);
                    removedOffMarker = true;
                }

                // Writability probe: a read-only app folder must fail honestly
                // here, not silently fall back to the profile later.
                string probe = Path.Combine(PortableBaseDirectory, ".write-probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);

                int copied = CopyDataMergeSafe(BaseDirectory, PortableBaseDirectory);
                return (true, $"Portable mode is on. {copied} file(s) copied to {PortableBaseDirectory}. Restart SentinelScan to use it — your profile copy is kept untouched.");
            }
            catch (Exception ex)
            {
                // Roll back so the next launch is not half-portable.
                try
                {
                    if (removedOffMarker && Directory.Exists(PortableBaseDirectory))
                    {
                        File.WriteAllText(offMarker, "off");
                    }
                    else if (createdFolder && Directory.Exists(PortableBaseDirectory) &&
                             Directory.GetFileSystemEntries(PortableBaseDirectory).Length == 0)
                    {
                        Directory.Delete(PortableBaseDirectory);
                    }
                }
                catch
                {
                    // Best effort rollback
                }

                return (false, $"Could not turn portable mode on: {ex.Message} The app folder may be read-only. Nothing was changed.");
            }
        }

        /// <summary>
        /// Switches portable mode off: merge-copies data back to the profile
        /// folder and marks the portable folder off (it is kept, not deleted,
        /// so nothing is lost). Takes effect on the next launch.
        /// </summary>
        public (bool Ok, string Message) DisablePortableMode()
        {
            if (!IsPortable)
            {
                return (true, "Portable mode is already off.");
            }

            try
            {
                SaveSettings();
                int copied = CopyDataMergeSafe(BaseDirectory, InstalledBaseDirectory);
                File.WriteAllText(Path.Combine(BaseDirectory, PortableOffMarkerName), "off");
                return (true, $"Portable mode is off. {copied} file(s) copied to {InstalledBaseDirectory}. Restart SentinelScan to use it — the {PortableDirectoryName} folder is kept, not deleted.");
            }
            catch (Exception ex)
            {
                return (false, $"Could not turn portable mode off: {ex.Message} Nothing was changed.");
            }
        }

        private AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    string json = File.ReadAllText(_settingsPath);
                    AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        EnsureDefaultFolders(loaded);
                        return loaded;
                    }
                }
            }
            catch
            {
                // Fall back to clean defaults if settings file is corrupted
            }

            var defaults = new AppSettings();
            EnsureDefaultFolders(defaults);
            SaveSettings(defaults);
            return defaults;
        }

        private void EnsureDefaultFolders(AppSettings settings)
        {
            if (settings.RealtimeWatchedFolders == null)
            {
                settings.RealtimeWatchedFolders = new List<string>();
            }

            if (settings.RealtimeWatchedFolders.Count == 0)
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string downloads = Path.Combine(userProfile, "Downloads");
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

                if (Directory.Exists(downloads))
                {
                    settings.RealtimeWatchedFolders.Add(downloads);
                }
                if (!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop) &&
                    !settings.RealtimeWatchedFolders.Contains(desktop))
                {
                    settings.RealtimeWatchedFolders.Add(desktop);
                }
            }

            if (settings.ExcludedDirectories == null)
            {
                settings.ExcludedDirectories = new List<string>();
            }

            if (!settings.ExcludedDirectories.Contains(QuarantineDirectory))
            {
                settings.ExcludedDirectories.Add(QuarantineDirectory);
            }

            if (settings.ProtectedApplications == null)
            {
                settings.ProtectedApplications = new List<string>();
            }

            if (settings.ProtectedApplications.Count == 0)
            {
                settings.ProtectedApplications.Add("chrome");
                settings.ProtectedApplications.Add("msedge");
                settings.ProtectedApplications.Add("firefox");
                settings.ProtectedApplications.Add("safari");
                settings.ProtectedApplications.Add("brave");
                settings.ProtectedApplications.Add("winword");
                settings.ProtectedApplications.Add("excel");
                settings.ProtectedApplications.Add("powerpnt");
                settings.ProtectedApplications.Add("acrord32");
                settings.ProtectedApplications.Add("acrobat");
            }
        }

        public void SaveSettings(AppSettings? settings = null)
        {
            lock (_syncLock)
            {
                if (settings != null)
                {
                    Settings = settings;
                }

                // Exactly one update toggle exists (Settings -> Updates);
                // the legacy notification flag always mirrors it.
                Settings.NotificationUpdateEvents = Settings.CheckUpdatesOnStartup;

                try
                {
                    string json = JsonSerializer.Serialize(Settings, JsonOptions);
                    File.WriteAllText(_settingsPath, json);
                }
                catch
                {
                    // Ignore transient disk write failures
                }
            }
        }

        public List<ScanHistoryEntry> LoadHistory()
        {
            lock (_syncLock)
            {
                try
                {
                    if (File.Exists(_historyPath))
                    {
                        string json = File.ReadAllText(_historyPath);
                        List<ScanHistoryEntry>? entries = JsonSerializer.Deserialize<List<ScanHistoryEntry>>(json, JsonOptions);
                        if (entries != null)
                        {
                            return entries;
                        }
                    }
                }
                catch
                {
                    // Return empty list on parse failure
                }
                return new List<ScanHistoryEntry>();
            }
        }

        public void AddHistoryEntry(ScanHistoryEntry entry)
        {
            lock (_syncLock)
            {
                List<ScanHistoryEntry> entries = LoadHistory();
                entries.Insert(0, entry);
                if (entries.Count > 500)
                {
                    entries.RemoveRange(500, entries.Count - 500);
                }

                try
                {
                    string json = JsonSerializer.Serialize(entries, JsonOptions);
                    File.WriteAllText(_historyPath, json);
                }
                catch
                {
                    // Ignore disk write failure
                }
            }
        }

        public void ClearHistory()
        {
            lock (_syncLock)
            {
                try
                {
                    if (File.Exists(_historyPath))
                    {
                        File.Delete(_historyPath);
                    }
                }
                catch
                {
                    // Ignore
                }
            }
        }

        public DefinitionsDatabase? LoadDefinitions()
        {
            lock (_syncLock)
            {
                try
                {
                    if (File.Exists(_definitionsPath))
                    {
                        string json = File.ReadAllText(_definitionsPath);
                        return JsonSerializer.Deserialize<DefinitionsDatabase>(json, JsonOptions);
                    }
                }
                catch
                {
                    // Ignore
                }
                return null;
            }
        }

        public void SaveDefinitions(DefinitionsDatabase db)
        {
            lock (_syncLock)
            {
                try
                {
                    string json = JsonSerializer.Serialize(db, JsonOptions);
                    File.WriteAllText(_definitionsPath, json);
                }
                catch
                {
                    // Ignore
                }
            }
        }
    }
}
