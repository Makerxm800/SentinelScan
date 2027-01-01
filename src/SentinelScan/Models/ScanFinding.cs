using System;

namespace SentinelScan.Models
{
    public enum InspectedFileOutcome
    {
        VerifiedClean,
        RiskDetected,
        Quarantined,
        TrustedAllowlist
    }

    public sealed class ScanFinding
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string DirectoryPath { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public string FileCategory { get; set; } = "File";
        public string BinaryFormat { get; set; } = "Standard File";
        public string RuleId { get; set; } = string.Empty;
        public string RuleName { get; set; } = string.Empty;
        public string ThreatCategory { get; set; } = "Malware";
        public string Reason { get; set; } = string.Empty;
        public string ActionTaken { get; set; } = "Flagged for review · File untouched until you choose an action";
        public ThreatSeverity Severity { get; set; } = ThreatSeverity.Medium;
        public int RiskScore { get; set; } = 60;
        public long FileSizeBytes { get; set; }
        public double Entropy { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public DateTime LastModifiedLocal { get; set; } = DateTime.Now;
        public DateTime DetectedAtLocal { get; set; } = DateTime.Now;
        public bool Quarantined { get; set; }
        public bool TrustedByUser { get; set; }
    }

    public sealed class InspectedFileRecord
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string DirectoryPath { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public string FileCategory { get; set; } = "File";
        public string BinaryFormat { get; set; } = "Standard File";
        public long FileSizeBytes { get; set; }
        public DateTime LastModifiedLocal { get; set; } = DateTime.Now;
        public DateTime InspectedAtLocal { get; set; } = DateTime.Now;
        public InspectedFileOutcome Outcome { get; set; } = InspectedFileOutcome.VerifiedClean;
        public ThreatSeverity? Severity { get; set; }
        public int RiskScore { get; set; }
        public string RuleId { get; set; } = string.Empty;
        public string RuleName { get; set; } = "Clean";
        public string ThreatCategory { get; set; } = string.Empty;
        public string Reason { get; set; } = "No heuristic anomalies, disguised executable headers, or blocklisted SHA-256 signatures detected.";
        public string ActionTaken { get; set; } = "Read-only inspection · Original file left untouched";
        public double Entropy { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public ScanFinding? LinkedFinding { get; set; }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return $"{kb:F1} KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return $"{mb:F2} MB";
            return $"{(mb / 1024.0):F2} GB";
        }
    }
}
