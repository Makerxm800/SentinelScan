using System;

namespace SentinelScan.Models
{
    public sealed class QuarantineItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string OriginalPath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string VaultFileName { get; set; } = string.Empty;
        public string ThreatName { get; set; } = string.Empty;
        public ThreatSeverity Severity { get; set; } = ThreatSeverity.High;
        public long FileSizeBytes { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public DateTime QuarantinedAtLocal { get; set; } = DateTime.Now;
    }
}
