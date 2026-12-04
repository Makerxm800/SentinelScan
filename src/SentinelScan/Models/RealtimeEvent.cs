using System;

namespace SentinelScan.Models
{
    public sealed class RealtimeEvent
    {
        public DateTime TimestampLocal { get; set; } = DateTime.Now;
        public string EventType { get; set; } = "Created";
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string FileCategory { get; set; } = "File";
        public string BinaryFormat { get; set; } = "Standard File";
        public long FileSizeBytes { get; set; }
        public string Status { get; set; } = "Clean";
        public ThreatSeverity? Severity { get; set; }
        public int RiskScore { get; set; }
        public double Entropy { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public string RuleName { get; set; } = "Verified Safe";
        public string Detail { get; set; } = string.Empty;
        public string ActionTaken { get; set; } = "Read-only live scan · File left untouched";
        public bool Quarantined { get; set; }
    }
}
