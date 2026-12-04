using System;

namespace SentinelScan.Models
{
    public sealed class RealtimeEvent
    {
        public DateTime TimestampLocal { get; set; } = DateTime.Now;
        public string EventType { get; set; } = "Created";
        public string FilePath { get; set; } = string.Empty;
        public string Status { get; set; } = "Clean";
        public ThreatSeverity? Severity { get; set; }
        public string Detail { get; set; } = string.Empty;
    }
}
