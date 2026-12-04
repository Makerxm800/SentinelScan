using System;

namespace SentinelScan.Models
{
    public enum UpdateState
    {
        UpToDate,
        UpdateAvailable,
        AheadOfRelease,
        NoReleasePublished,
        Error
    }

    public sealed class UpdateCheckResult
    {
        public UpdateState State { get; set; } = UpdateState.Error;
        public string CurrentVersion { get; set; } = "6.1.0";
        public string LatestVersion { get; set; } = string.Empty;
        public string ReleaseTitle { get; set; } = string.Empty;
        public string ReleaseUrl { get; set; } = string.Empty;
        public DateTime? PublishedAtUtc { get; set; }
        public string ReleaseNotes { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
