using System;
using System.Collections.Generic;

namespace SentinelScan.Models
{
    public enum ScanModeType
    {
        Quick,
        Deep,
        Custom,
        SingleFile
    }

    public sealed class ScanProgress
    {
        public int FilesScanned { get; set; }
        public int CleanCount { get; set; }
        public int FindingsCount { get; set; }
        public int CriticalCount { get; set; }
        public int TrustedOrQuarantinedCount { get; set; }
        public string CurrentFile { get; set; } = string.Empty;
        public double ElapsedSeconds { get; set; }
        public ScanFinding? LatestFinding { get; set; }
        public List<InspectedFileRecord>? RecentBatch { get; set; }
    }

    public sealed class ScanSummary
    {
        public ScanModeType Mode { get; set; }
        public string TargetDescription { get; set; } = string.Empty;
        public int FilesScanned { get; set; }
        public int CleanFilesCount { get; set; }
        public int TrustedFilesCount { get; set; }
        public int SkippedFiles { get; set; }
        public List<ScanFinding> Findings { get; set; } = new List<ScanFinding>();
        public List<InspectedFileRecord> InspectedFiles { get; set; } = new List<InspectedFileRecord>();
        public TimeSpan Duration { get; set; }
        public bool WasCancelled { get; set; }
        public DateTime StartedAtLocal { get; set; }
        public DateTime CompletedAtLocal { get; set; }

        public int CriticalCount
        {
            get
            {
                int count = 0;
                foreach (ScanFinding f in Findings)
                {
                    if (f.Severity == ThreatSeverity.Critical)
                    {
                        count++;
                    }
                }
                return count;
            }
        }
    }
}
