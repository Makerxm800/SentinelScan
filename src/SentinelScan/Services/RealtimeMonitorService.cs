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
        private readonly NotificationService? _notifications;
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly ConcurrentDictionary<string, DateTime> _recentEvents = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly List<RealtimeEvent> _eventLog = new List<RealtimeEvent>();
        private readonly object _syncLock = new object();

        public bool IsRunning { get; private set; }
        public int WatchedFolderCount => _watchers.Count;

        public event EventHandler<RealtimeEvent>? EventLogged;
        public event EventHandler? StatusChanged;

        public RealtimeMonitorService(
            AppDataStore store,
            HeuristicScannerService scanner,
            QuarantineService quarantine,
            NotificationService? notifications = null)
        {
            _store = store;
            _scanner = scanner;
            _quarantine = quarantine;
            _notifications = notifications;
        }

        public List<RealtimeEvent> GetRecentEvents()
        {
            lock (_syncLock)
            {
                return new List<RealtimeEvent>(_eventLog);
            }
        }

        public void ClearLog()
        {
            lock (_syncLock)
            {
                _eventLog.Clear();
            }
        }

        public void Start()
        {
            Stop();

            foreach (string folder in _store.Settings.RealtimeWatchedFolders)
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    continue;
                }

                try
                {
                    var watcher = new FileSystemWatcher(folder)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime
                    };

                    watcher.Created += OnFileChanged;
                    watcher.Changed += OnFileChanged;
                    watcher.Renamed += OnFileRenamed;
                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch
                {
                    // Skip inaccessible folders
                }
            }

            IsRunning = _watchers.Count > 0;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Stop()
        {
            foreach (FileSystemWatcher watcher in _watchers)
            {
                try
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Dispose();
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

        private void QueueInspection(string fullPath, string eventType)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return;
            }

            if (fullPath.StartsWith(_store.BaseDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (IsHarmlessCacheChurn(fullPath))
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (_recentEvents.TryGetValue(fullPath, out DateTime prev) && (now - prev).TotalSeconds < 3.0)
            {
                return;
            }
            _recentEvents[fullPath] = now;

            Task.Run(async () =>
            {
                await Task.Delay(380).ConfigureAwait(false);

                if (!File.Exists(fullPath))
                {
                    return;
                }

                InspectedFileRecord? rec = _scanner.InspectSingleFileDetailed(fullPath);
                if (rec == null)
                {
                    return;
                }

                RealtimeEvent evt;

                if (rec.LinkedFinding == null)
                {
                    evt = new RealtimeEvent
                    {
                        TimestampLocal = DateTime.Now,
                        EventType = eventType,
                        FilePath = rec.FilePath,
                        FileName = rec.FileName,
                        FileCategory = rec.FileCategory,
                        BinaryFormat = rec.BinaryFormat,
                        FileSizeBytes = rec.FileSizeBytes,
                        Status = rec.Outcome == InspectedFileOutcome.TrustedAllowlist ? "Trusted" : "Clean",
                        Severity = null,
                        RiskScore = 0,
                        Entropy = rec.Entropy,
                        Sha256 = rec.Sha256,
                        RuleName = rec.RuleName,
                        Detail = rec.Reason,
                        ActionTaken = rec.ActionTaken,
                        Quarantined = false
                    };
                }
                else
                {
                    ScanFinding finding = rec.LinkedFinding;
                    bool wasQuarantined = false;
                    string actionNote = "Alert raised · File left untouched awaiting user review";

                    bool autoIsolate =
                        (finding.Severity == ThreatSeverity.Critical && _store.Settings.AutoQuarantineCriticalRealtime) ||
                        (finding.RuleId.StartsWith("HEUR.Ransom", StringComparison.OrdinalIgnoreCase) && _store.Settings.ProtectionRansomware && _store.Settings.AutoQuarantineCriticalRealtime);

                    if (autoIsolate)
                    {
                        _quarantine.QuarantineFile(fullPath, finding.RuleName, finding.Severity, out string? qErr);
                        if (string.IsNullOrEmpty(qErr))
                        {
                            wasQuarantined = true;
                            actionNote = "Auto-quarantined immediately into encrypted .qvault container";
                        }
                    }

                    _notifications?.Notify(
                        wasQuarantined ? "Critical Threat Quarantined" : $"Real-Time Threat Detected ({finding.Severity})",
                        $"{rec.FileName} — {finding.RuleName}",
                        NotificationCategory.VirusThreat,
                        finding.Severity >= ThreatSeverity.High ? NotificationTone.Danger : NotificationTone.Warning);

                    evt = new RealtimeEvent
                    {
                        TimestampLocal = DateTime.Now,
                        EventType = eventType,
                        FilePath = rec.FilePath,
                        FileName = rec.FileName,
                        FileCategory = rec.FileCategory,
                        BinaryFormat = rec.BinaryFormat,
                        FileSizeBytes = rec.FileSizeBytes,
                        Status = wasQuarantined ? "Quarantined" : $"Risk ({finding.Severity})",
                        Severity = finding.Severity,
                        RiskScore = finding.RiskScore,
                        Entropy = finding.Entropy,
                        Sha256 = finding.Sha256,
                        RuleName = finding.RuleName,
                        Detail = finding.Reason,
                        ActionTaken = actionNote,
                        Quarantined = wasQuarantined
                    };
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
            });
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
