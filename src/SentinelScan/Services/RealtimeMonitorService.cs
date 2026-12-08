using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class RealtimeMonitorService : IDisposable
    {
        private static readonly HashSet<string> NoiseCacheExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".tmp", ".temp", ".etl", ".lock", ".lck", ".sp0", ".sp1", ".sp2",
            ".crdownload", ".part", ".opdownload", ".journal", ".wal", ".shm", ".DS_Store"
        };

        private readonly AppDataStore _store;
        private readonly HeuristicScannerService _scanner;
        private readonly QuarantineService _quarantine;
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly ConcurrentDictionary<string, DateTime> _recentEvents = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly List<RealtimeEvent> _eventLog = new List<RealtimeEvent>();
        private readonly object _syncLock = new object();

        public bool IsRunning { get; private set; }
        public int WatchedFolderCount => _watchers.Count;

        public event EventHandler<RealtimeEvent>? EventLogged;
        public event EventHandler? StatusChanged;

        public RealtimeMonitorService(AppDataStore store, HeuristicScannerService scanner, QuarantineService quarantine)
        {
            _store = store;
            _scanner = scanner;
            _quarantine = quarantine;
        }

        public void Start()
        {
            if (IsRunning) return;

            lock (_syncLock)
            {
                _watchers.Clear();
                _eventLog.Clear();
                _recentEvents.Clear();

                foreach (string folder in _store.Settings.RealtimeWatchedFolders)
                {
                    if (Directory.Exists(folder))
                    {
                        var watcher = new FileSystemWatcher(folder)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
                            EnableRaisingEvents = true
                        };
                        watcher.Changed += OnFileChanged;
                        watcher.Created += OnFileChanged;
                        watcher.Deleted += OnFileChanged;
                        watcher.Renamed += OnFileRenamed;
                        _watchers.Add(watcher);
                    }
                }

                IsRunning = true;
                StatusChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Stop()
        {
            if (!IsRunning) return;

            lock (_syncLock)
            {
                foreach (var w in _watchers)
                {
                    w.EnableRaisingEvents = false;
                    w.Changed -= OnFileChanged;
                    w.Created -= OnFileChanged;
                    w.Deleted -= OnFileChanged;
                    w.Renamed -= OnFileRenamed;
                    try
                    {
                        w.Dispose();
                    }
                    catch
                    {
                        // Ignore dispose exception
                    }
                }
                _watchers.Clear();
                IsRunning = false;
                StatusChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            QueueInspection(e.FullPath, e.ChangeType.ToString());
        }

        private void OnFileRenamed(object sender, RenamedEventArgs e)
        {
            QueueInspection(e.FullPath, "Renamed");
        }

        private bool IsHarmlessCacheChurn(string fullPath)
        {
            if (!_store.Settings.FilterHarmlessCacheNoise)
            {
                return false;
            }

            string fileName = Path.GetFileName(fullPath);
            string ext = Path.GetExtension(fullPath);
            if (string.IsNullOrEmpty(fileName))
            {
                return true;
            }

            if (fileName.StartsWith("~$", StringComparison.Ordinal) || fileName.StartsWith(".", StringComparison.Ordinal))
            {
                return true;
            }

            if (NoiseCacheExtensions.Contains(ext))
            {
                return true;
            }

            // Skip frequent internal log churn inside app history/cache subfolders unless executable
            if ((string.Equals(ext, ".log", StringComparison.OrdinalIgnoreCase) || string.Equals(fileName, "splog.txt", StringComparison.OrdinalIgnoreCase)) &&
                (fullPath.Contains("\\history\\", StringComparison.OrdinalIgnoreCase) ||
                 fullPath.Contains("/history/", StringComparison.OrdinalIgnoreCase) ||
                 fullPath.Contains("\\cache\\", StringComparison.OrdinalIgnoreCase) ||
                 fullPath.Contains("/cache/", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return false;
        }

        private async void QueueInspection(string fullPath, string changeType)
        {
            if (IsHarmlessCacheChurn(fullPath))
            {
                return;
            }

            // Throttle duplicate rapid events
            if (_recentEvents.TryGetValue(fullPath, out DateTime last))
            {
                if ((DateTime.UtcNow - last).TotalMilliseconds < 850)
                {
                    return;
                }
            }
            _recentEvents[fullPath] = DateTime.UtcNow;

            await Task.Run(async () =>
            {
                try
                {
                    // Check Malwarebytes-style protections
                    bool isBlockedByPlayMode = _store.Settings.ProtectionPlayMode;
                    if (isBlockedByPlayMode)
                    {
                        // Play mode: pause background tasks/alerts
                        return;
                    }

                    // Realtime Scan & Quarantine
                    ScanResult result = await _scanner.ScanFileAsync(fullPath, ScanMode.Realtime);
                    RealtimeEvent evt = new RealtimeEvent
                    {
                        Timestamp = DateTime.UtcNow,
                        FilePath = fullPath,
                        ChangeType = changeType,
                        Severity = result.Severity,
                        Findings = result.Findings,
                        Quarantined = false,
                        Message = result.Message
                    };

                    // Malware & PUP protection / Ransomware / Exploit / Advanced Script/Fileless
                    if (result.Severity.HasValue && result.Severity != ScanSeverity.Clean)
                    {
                        // Check Notification settings
                        bool notify = _store.Settings.EnableRealNotifications && _store.Settings.NotificationVirusThreatEvents;
                        if (notify)
                        {
                            // In-app toast / OS notification logic (simplified for this context)
                            // In a real app, we'd call a NotificationService or MainWindow.ShowToast()
                            // Here we trigger the EventLogged which MainWindow/RealtimeView listens to
                        }

                        if (_store.Settings.AutoQuarantineCriticalRealtime && result.Severity == ScanSeverity.Critical)
                        {
                            bool quarantined = await _quarantine.IsolateAsync(fullPath, result);
                            evt.Quarantined = quarantined;
                            if (quarantined)
                            {
                                evt.Message = $"Critical threat isolated: {result.Message}";
                            }
                        }
                    }

                    lock (_syncLock)
                    {
                        _eventLog.Insert(0, evt);
                        if (_eventLog.Count > 300)
                        {
                            _eventLog.RemoveRange(300, _eventLog.Count - 300);
                        }
                    }

                    EventLogged?.Invoke(this, evt);
                }
                catch (Exception ex)
                {
                    // Log silently or handle
                }
            });
        }

        public List<RealtimeEvent> GetEventLog()
        {
            lock (_syncLock)
            {
                return new List<RealtimeEvent>(_eventLog);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
