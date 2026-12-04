using System;

namespace SentinelScan.Models
{
    public sealed class ScanFinding
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string RuleId { get; set; } = string.Empty;
        public string RuleName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public ThreatSeverity Severity { get; set; } = ThreatSeverity.Medium;
        public long FileSizeBytes { get; set; }
        public double Entropy { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public DateTime DetectedAtLocal { get; set; } = DateTime.Now;
        public bool Quarantined { get; set; }
    }
}
