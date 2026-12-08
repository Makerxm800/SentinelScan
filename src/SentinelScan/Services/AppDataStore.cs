using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class AppDataStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public string BaseDirectory { get; }
        public string QuarantineDirectory { get; }
        public string ReportsDirectory { get; }
        public string BackupsDirectory { get; }

        private readonly string _settingsPath;
        private readonly string _historyPath;
        private readonly string _definitionsPath;
        private readonly object _syncLock = new object();

        public AppSettings Settings { get; private set; }

        public AppDataStore()
        {
            string appDataRoot = OperatingSystem.IsMacOS()
                ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrWhiteSpace(appDataRoot))
            {
                appDataRoot = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }

            BaseDirectory = Path.Combine(appDataRoot, "SentinelScan");
            QuarantineDirectory = Path.Combine(BaseDirectory, "Quarantine");
            ReportsDirectory = Path.Combine(BaseDirectory, "Reports");
            BackupsDirectory = Path.Combine(BaseDirectory, "Backups");

            Directory.CreateDirectory(BaseDirectory);
            Directory.CreateDirectory(QuarantineDirectory);
            Directory.CreateDirectory(ReportsDirectory);
            Directory.CreateDirectory(BackupsDirectory);

            _settingsPath = Path.Combine(BaseDirectory, "settings.json");
            _historyPath = Path.Combine(BaseDirectory, "history.json");
            _definitionsPath = Path.Combine(BaseDirectory, "definitions.json");

            Settings = LoadSettings();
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
