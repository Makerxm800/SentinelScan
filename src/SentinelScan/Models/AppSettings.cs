using System;
using System.Collections.Generic;

namespace SentinelScan.Models
{
    public enum LayoutMode
    {
        Sidebar,
        Compact,
        Topbar
    }

    public sealed class AppSettings
    {
        public string ThemeName { get; set; } = "Midnight";
        public LayoutMode Layout { get; set; } = LayoutMode.Sidebar;
        public int MaxScanFileSizeMb { get; set; } = 64;
        public double HighEntropyThreshold { get; set; } = 7.25;
        public bool ScanHiddenFiles { get; set; } = true;
        public bool AutoQuarantineCriticalRealtime { get; set; } = false;
        public bool CheckUpdatesOnStartup { get; set; } = false;
        public DateTime? LastUpdateCheckUtc { get; set; }
        public List<string> ExcludedDirectories { get; set; } = new List<string>();
        public List<string> RealtimeWatchedFolders { get; set; } = new List<string>();
        public long TotalFilesScannedLifetime { get; set; } = 0;
        public int LastScanFilesScanned { get; set; } = 0;
        public int LastScanFindings { get; set; } = 0;
        public int LastScanCritical { get; set; } = 0;
    }
}
