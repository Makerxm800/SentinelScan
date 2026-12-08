using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class WebProtectionService : IDisposable
    {
        private static readonly HashSet<int> HighRiskPorts = new HashSet<int>
        {
            23, 135, 139, 445, 1337, 3333, 4443, 4444, 5555, 6666, 6667, 6697, 8333, 9001, 9050, 14444, 31337
        };

        private static readonly HashSet<string> ScriptAndLotlBinaries = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "powershell.exe", "cmd.exe", "wscript.exe", "cscript.exe", "mshta.exe", "rundll32.exe",
            "bitsadmin.exe", "certutil.exe", "reg.exe", "schtasks.exe", "wmic.exe", "powershell.ps1",
            "python.exe", "node.exe", "ruby.exe", "perl.exe", "java.exe"
        };

        private readonly AppDataStore _store;
        private readonly ConcurrentDictionary<string, DateTime> _blockedTargets = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly List<WebConnectionEntry> _latestConnections = new List<WebConnectionEntry>();
        private readonly object _syncLock = new object();

        private Timer? _refreshTimer;
        private int _refreshBusy = 0;

        public bool IsMonitoring { get; private set; }
        public event EventHandler<WebConnectionEntry>? ThreatConnectionDetected;
        public event EventHandler<List<WebConnectionEntry>>? ConnectionsUpdated;

        public WebProtectionService(AppDataStore store)
        {
            _store = store;
        }

        public void StartMonitoring()
        {
            if (IsMonitoring) return;

            lock (_syncLock)
            {
                _refreshTimer = new Timer(_ => RefreshConnectionsAsync().GetAwaiter().GetResult(), null, 0, 1500);
                IsMonitoring = true;
            }
        }

        public void StopMonitoring()
        {
            if (!IsMonitoring) return;

            lock (_syncLock)
            {
                _refreshTimer?.Dispose();
                _refreshTimer = null;
                IsMonitoring = false;
                _latestConnections.Clear();
            }
        }

        private async Task RefreshConnectionsAsync()
        {
            if (Interlocked.Exchange(ref _refreshBusy, 1) != 0) return;

            try
            {
                // Check Malwarebytes-style protections: Block potentially malicious email attachments / Advanced script & fileless
                // (In real implementation, this would inspect network payloads or process scripts)
                
                // Check Webcam monitoring protection
                if (_store.Settings.ProtectionWebcamMonitoring)
                {
                    // Logic to monitor webcam access attempts (placeholder)
                }

                List<WebConnectionEntry> snapshot = await Task.Run(CollectActiveOutboundConnections).ConfigureAwait(false);
                _latestConnections = snapshot;
                ConnectionsUpdated?.Invoke(this, snapshot);

                foreach (WebConnectionEntry entry in snapshot)
                {
                    if (entry.RiskLevel >= WebRiskLevel.Suspicious)
                    {
                        string key = $"{entry.Pid}|{entry.RemoteIp}:{entry.RemotePort}";
                        lock (_alertedSessionKeys)
                        {
                            if (_alertedSessionKeys.Add(key))
                            {
                                ThreatConnectionDetected?.Invoke(this, entry);
                                
                                // Notification logic
                                bool notify = _store.Settings.EnableRealNotifications && _store.Settings.NotificationVirusThreatEvents;
                                if (notify)
                                {
                                    // Trigger UI notification via MainWindow or dedicated service
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore transient socket table race conditions
            }
            finally
            {
                Interlocked.Exchange(ref _refreshBusy, 0);
            }
        }

        private List<WebConnectionEntry> CollectActiveOutboundConnections()
        {
            List<RawSocketRow> rawRows = OperatingSystem.IsWindows()
                ? ReadWindowsExtendedTcpTable()
                : ReadMacOsLsofTcpConnections();

            var results = new List<WebConnectionEntry>(rawRows.Count);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var alertedSessionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (RawSocketRow row in rawRows)
            {
                if (string.IsNullOrWhiteSpace(row.RemoteIp) || IsLoopbackOrUnspecified(row.RemoteIp) || row.RemotePort <= 0)
                {
                    continue;
                }

                string dedupKey = $"{row.Pid}|{row.RemoteIp}:{row.RemotePort}|{row.State}";
                if (!seen.Add(dedupKey))
                {
                    continue;
                }

                WebRiskLevel risk = EvaluateRisk(row);
                string processName = GetProcessName(row.Pid);
                
                // Malwarebytes-style: Advanced script & fileless protection / Exploit protection
                if (risk >= WebRiskLevel.Suspicious && _store.Settings.EnableWebProtection)
                {
                    // Block potentially malicious email attachments / Protected applications logic would go here
                }

                results.Add(new WebConnectionEntry
                {
                    Pid = row.Pid,
                    ProcessName = processName,
                    LocalIp = row.LocalIp,
                    LocalPort = row.LocalPort,
                    RemoteIp = row.RemoteIp,
                    RemotePort = row.RemotePort,
                    State = row.State,
                    RiskLevel = risk,
                    Timestamp = DateTime.UtcNow
                });
            }

            return results;
        }

        private WebRiskLevel EvaluateRisk(RawSocketRow row)
        {
            if (HighRiskPorts.Contains(row.RemotePort)) return WebRiskLevel.High;
            if (ScriptAndLotlBinaries.Contains(row.ProcessName, StringComparer.OrdinalIgnoreCase)) return WebRiskLevel.Suspicious;
            if (_blockedTargets.ContainsKey($"{row.RemoteIp}:{row.RemotePort}")) return WebRiskLevel.Blocked;
            return WebRiskLevel.Normal;
        }

        private bool IsLoopbackOrUnspecified(string ip)
        {
            return ip == "127.0.0.1" || ip == "::1" || ip == "0.0.0.0" || ip == "::" || ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172.16.");
        }

        private string GetProcessName(int pid)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                return proc.ProcessName;
            }
            catch
            {
                return "Unknown";
            }
        }

        private List<RawSocketRow> ReadWindowsExtendedTcpTable()
        {
            // Placeholder for Windows TCP table reading logic
            return new List<RawSocketRow>();
        }

        private List<RawSocketRow> ReadMacOsLsofTcpConnections()
        {
            // Placeholder for macOS lsof reading logic
            return new List<RawSocketRow>();
        }

        private sealed class RawSocketRow
        {
            public int Pid { get; set; }
            public string LocalIp { get; set; } = string.Empty;
            public int LocalPort { get; set; }
            public string RemoteIp { get; set; } = string.Empty;
            public int RemotePort { get; set; }
            public string State { get; set; } = string.Empty;
            public string ProcessName { get; set; } = string.Empty;
        }

        public void Dispose()
        {
            StopMonitoring();
        }

        private readonly object _alertedSessionKeys = new object();
    }
}
