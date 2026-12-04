using System;
using System.Collections.Generic;

namespace SentinelScan.Models
{
    public enum WebRiskLevel
    {
        Safe = 0,
        Caution = 1,
        Suspicious = 2,
        Blocked = 3
    }

    public sealed class WebConnectionEntry
    {
        public string Id { get; set; } = string.Empty;
        public int Pid { get; set; }
        public string ProcessName { get; set; } = "System";
        public string ProcessPath { get; set; } = string.Empty;
        public string Protocol { get; set; } = "HTTPS";
        public string LocalEndpoint { get; set; } = string.Empty;
        public string RemoteIp { get; set; } = string.Empty;
        public int RemotePort { get; set; }
        public string Domain { get; set; } = string.Empty;
        public string State { get; set; } = "ESTABLISHED";
        public WebRiskLevel RiskLevel { get; set; } = WebRiskLevel.Safe;
        public int RiskScore { get; set; }
        public string VerdictLabel { get; set; } = "Verified HTTPS";
        public string Reason { get; set; } = string.Empty;
        public DateTime FirstSeenLocal { get; set; } = DateTime.Now;
    }

    public sealed class SiteCheckReport
    {
        public string InputTarget { get; set; } = string.Empty;
        public string NormalizedHost { get; set; } = string.Empty;
        public string CheckedUrl { get; set; } = string.Empty;
        public List<string> ResolvedIps { get; set; } = new List<string>();
        public bool IsHttps { get; set; }
        public int HttpStatusCode { get; set; }
        public string RedirectTarget { get; set; } = string.Empty;
        public string CertificateSubject { get; set; } = string.Empty;
        public string CertificateIssuer { get; set; } = string.Empty;
        public DateTime? CertificateExpiresLocal { get; set; }
        public bool CertificateValid { get; set; }
        public WebRiskLevel RiskLevel { get; set; } = WebRiskLevel.Safe;
        public int RiskScore { get; set; }
        public string VerdictTitle { get; set; } = "Safe Website";
        public string Summary { get; set; } = string.Empty;
        public List<string> Flags { get; set; } = new List<string>();
    }

    public sealed class BlockedWebTarget
    {
        public string Target { get; set; } = string.Empty;
        public string TargetType { get; set; } = "Domain"; // "Domain" or "IP"
        public string Reason { get; set; } = "Blocked by user";
        public bool EnforcedInOs { get; set; }
        public DateTime AddedUtc { get; set; } = DateTime.UtcNow;
    }
}
