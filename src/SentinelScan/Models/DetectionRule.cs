using System;
using System.Collections.Generic;

namespace SentinelScan.Models
{
    public enum ThreatSeverity
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    public sealed class DetectionRule
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public ThreatSeverity Severity { get; set; } = ThreatSeverity.Medium;
        public string Description { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
    }

    public sealed class CustomHashRule
    {
        public string Sha256 { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public ThreatSeverity Severity { get; set; } = ThreatSeverity.Critical;
        public DateTime AddedUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class DefinitionsDatabase
    {
        public string Version { get; set; } = "2026.12.04-r1";
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
        public List<DetectionRule> BuiltInRules { get; set; } = new List<DetectionRule>();
        public List<CustomHashRule> BlocklistHashes { get; set; } = new List<CustomHashRule>();
        public List<string> AllowlistHashes { get; set; } = new List<string>();
    }
}
