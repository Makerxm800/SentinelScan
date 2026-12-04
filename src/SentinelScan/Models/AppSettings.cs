using System;
using System.Collections.Generic;

namespace SentinelScan.Models
{
    public enum LayoutMode
    {
        Sidebar,
        Compact,
        Topbar,
        BottomDock
    }

    public sealed class AppSettings
    {
        public string ThemeName { get; set; } = "Midnight";
        public LayoutMode Layout { get; set; } = LayoutMode.Sidebar;
        public int MaxScanFileSizeMb { get; set; } = 128;
        public double HighEntropyThreshold { get; set; } = 7.25;

        // Core Antivirus & Protection Toggles (each tied directly to engine behavior)
        public bool AutoStartRealtimeShield { get; set; } = true;
        public bool AutoQuarantineCriticalRealtime { get; set; } = false;
        public bool InspectExecutableHeaders { get; set; } = true;
        public bool DetectExtensionSpoofing { get; set; } = true;
        public bool DetectHighEntropyBinaries { get; set; } = true;
        public bool FilterHarmlessCacheNoise { get; set; } = true;
        public bool ScanHiddenFiles { get; set; } = true;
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
