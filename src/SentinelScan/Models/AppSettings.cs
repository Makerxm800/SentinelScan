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

        // Core Antivirus & Web Shield Toggles
        public bool AutoStartRealtimeShield { get; set; } = true;
        public bool EnableWebProtection { get; set; } = true;
        public bool AutoQuarantineCriticalRealtime { get; set; } = false;
        public bool InspectExecutableHeaders { get; set; } = true;
        public bool DetectExtensionSpoofing { get; set; } = true;
        public bool DetectHighEntropyBinaries { get; set; } = true;
        public bool FilterHarmlessCacheNoise { get; set; } = true;
        public bool ScanHiddenFiles { get; set; } = true;
        public bool CheckUpdatesOnStartup { get; set; } = true;

        // Malwarebytes-style Advanced Protections
        public bool ProtectionBruteForce { get; set; } = true;
        public bool ProtectionTamper { get; set; } = true;
        public bool ProtectionMalwareAndPup { get; set; } = true;
        public bool ProtectionAdvancedScriptAndFileless { get; set; } = true;
        public bool ProtectionRansomware { get; set; } = true;
        public bool ProtectionExploit { get; set; } = true;
        public bool ProtectionBlockMaliciousEmailAttachments { get; set; } = true;
        public bool ProtectionConfigureProtectedApplications { get; set; } = true;
        public bool ProtectionAdvancedSettings { get; set; } = true;
        public bool ProtectionPlayMode { get; set; } = false;
        public bool ProtectionWebcamMonitoring { get; set; } = false;

        // Real Notifications
        public bool EnableRealNotifications { get; set; } = true;
        public bool NotificationVirusThreatEvents { get; set; } = true;
        public bool NotificationScanEvents { get; set; } = true;
        public bool NotificationUpdateEvents { get; set; } = true;

        public DateTime? LastUpdateCheckUtc { get; set; }
        public List<string> ExcludedDirectories { get; set; } = new List<string>();
        public List<string> RealtimeWatchedFolders { get; set; } = new List<string>();
        public List<BlockedWebTarget> BlockedWebTargets { get; set; } = new List<BlockedWebTarget>();
        public List<string> TrustedWebTargets { get; set; } = new List<string>();
        public List<string> ProtectedApplications { get; set; } = new List<string>();

        public long TotalFilesScannedLifetime { get; set; } = 0;
        public int LastScanFilesScanned { get; set; } = 0;
        public int LastScanFindings { get; set; } = 0;
        public int LastScanCritical { get; set; } = 0;
    }
}
