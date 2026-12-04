using System;

namespace SentinelScan.Models
{
    public sealed class ScanHistoryEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime TimestampLocal { get; set; } = DateTime.Now;
        public string Mode { get; set; } = "Quick Scan";
        public string Target { get; set; } = string.Empty;
        public int FilesScanned { get; set; }
        public int FindingsCount { get; set; }
        public int CriticalCount { get; set; }
        public double DurationSeconds { get; set; }
        public string Status { get; set; } = "Completed";
    }
}
