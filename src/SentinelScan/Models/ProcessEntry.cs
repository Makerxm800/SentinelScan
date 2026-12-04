using System;

namespace SentinelScan.Models
{
    public sealed class ProcessEntry
    {
        public int Pid { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        public double MemoryMb { get; set; }
        public int ThreadCount { get; set; }
        public string ExecutablePath { get; set; } = string.Empty;
        public string RiskLevel { get; set; } = "Normal";
        public string RiskNote { get; set; } = "Standard user/system location";
    }
}
