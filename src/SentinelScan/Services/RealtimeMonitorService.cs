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

        public RealtimeMonitorService(
            AppDataStore store,
            HeuristicScannerService scanner,
            QuarantineService quarantine)
        {
            _store = store;
            _scanner = scanner;
            _quarantine = quarantine;
        }

        public List<RealtimeEvent> GetRecentEvents()
        {
            lock (_syncLock)
            {
                return new List<RealtimeEvent>(_eventLog);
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

            DateTime now = DateTime.UtcNow;
            if (_recentEvents.TryGetValue(fullPath, out DateTime prev) && (now - prev).TotalSeconds < 2.5)
            {
                return;
            }
            _recentEvents[fullPath] = now;

            Task.Run(async () =>
            {
                // Brief delay so newly written files release exclusive write locks
                await Task.Delay(350).ConfigureAwait(false);

                if (!File.Exists(fullPath))
                {
                    return;
                }

                ScanFinding? finding = _scanner.ScanSingleFile(fullPath);
                RealtimeEvent evt;

                if (finding == null)
                {
                    evt = new RealtimeEvent
                    {
                        TimestampLocal = DateTime.Now,
                        EventType = eventType,
                        FilePath = fullPath,
                        Status = "Clean",
                        Severity = null,
                        Detail = "Passed heuristic checks"
                    };
                }
                else
                {
                    string actionNote = finding.RuleName;
                    if (finding.Severity == ThreatSeverity.Critical && _store.Settings.AutoQuarantineCriticalRealtime)
                    {
                        _quarantine.QuarantineFile(fullPath, finding.RuleName, finding.Severity, out string? qErr);
                        if (string.IsNullOrEmpty(qErr))
                        {
                            actionNote += " (Auto-quarantined)";
                        }
                    }

                    evt = new RealtimeEvent
                    {
                        TimestampLocal = DateTime.Now,
                        EventType = eventType,
                        FilePath = fullPath,
                        Status = $"Flagged ({finding.Severity})",
                        Severity = finding.Severity,
                        Detail = actionNote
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
