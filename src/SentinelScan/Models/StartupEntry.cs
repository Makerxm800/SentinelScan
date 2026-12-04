using System;

namespace SentinelScan.Models
{
    public sealed class StartupEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Command { get; set; } = string.Empty;
        public string ResolvedPath { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public bool IsRegistryCurrentUser { get; set; }
        public bool IsEnabled { get; set; } = true;
        public string RiskScore { get; set; } = "Low";
        public string RiskReason { get; set; } = "Standard startup entry";
    }

    public sealed class NetworkConnectionEntry
    {
        public string Protocol { get; set; } = "TCP";
        public string LocalEndpoint { get; set; } = string.Empty;
        public string RemoteEndpoint { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string Scope { get; set; } = string.Empty;
    }

    public sealed class FirewallProfileStatus
    {
        public string ProfileName { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public string DefaultInboundAction { get; set; } = "Block";
        public string DefaultOutboundAction { get; set; } = "Allow";
    }
}
