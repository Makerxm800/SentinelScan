using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public enum NotificationCategory
    {
        VirusThreat,
        ScanEvent,
        UpdateEvent,
        General
    }

    public enum NotificationTone
    {
        Info,
        Success,
        Warning,
        Danger
    }

    public sealed class NotificationPayload
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public NotificationCategory Category { get; set; }
        public NotificationTone Tone { get; set; } = NotificationTone.Info;
        public DateTime CreatedLocal { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Dispatches real in-app animated toast cards and native OS desktop notifications
    /// (macOS Notification Center via osascript / Windows PowerShell toast notification),
    /// respecting user notification preferences and Play Mode.
    /// </summary>
    public sealed class NotificationService
    {
        private readonly AppDataStore _store;
        private readonly ConcurrentDictionary<string, DateTime> _dedupCache = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public event EventHandler<NotificationPayload>? ToastDispatched;

        public NotificationService(AppDataStore store)
        {
            _store = store;
        }

        public void Notify(
            string title,
            string message,
            NotificationCategory category,
            NotificationTone tone = NotificationTone.Info,
            bool allowOsNotification = true)
        {
            AppSettings s = _store.Settings;

            if (!s.EnableRealNotifications)
            {
                return;
            }

            // Play Mode suppresses non-critical background popups during gaming/presentations
            if (s.ProtectionPlayMode && tone != NotificationTone.Danger)
            {
                return;
            }

            bool categoryAllowed = category switch
            {
                NotificationCategory.VirusThreat => s.NotificationVirusThreatEvents,
                NotificationCategory.ScanEvent => s.NotificationScanEvents,
                NotificationCategory.UpdateEvent => s.NotificationUpdateEvents,
                _ => true
            };

            if (!categoryAllowed)
            {
                return;
            }

            string dedupKey = $"{category}|{title}|{message}";
            DateTime now = DateTime.UtcNow;
            if (_dedupCache.TryGetValue(dedupKey, out DateTime prev) && (now - prev).TotalSeconds < 6.0)
            {
                return;
            }
            _dedupCache[dedupKey] = now;

            var payload = new NotificationPayload
            {
                Title = title,
                Message = message,
                Category = category,
                Tone = tone,
                CreatedLocal = DateTime.Now
            };

            ToastDispatched?.Invoke(this, payload);

            if (allowOsNotification && !s.ProtectionPlayMode)
            {
                _ = Task.Run(() => TryShowNativeOsNotification(title, message));
            }
        }

        private static void TryShowNativeOsNotification(string title, string message)
        {
            try
            {
                if (OperatingSystem.IsMacOS())
                {
                    string safeTitle = EscapeAppleScriptString(title);
                    string safeMsg = EscapeAppleScriptString(message);
                    var psi = new ProcessStartInfo("/usr/bin/osascript")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        RedirectStandardOutput = true
                    };
                    psi.ArgumentList.Add("-e");
                    psi.ArgumentList.Add($"display notification \"{safeMsg}\" with title \"SentinelScan — {safeTitle}\"");
                    using Process? p = Process.Start(psi);
                    p?.WaitForExit(3000);
                }
                else if (OperatingSystem.IsWindows())
                {
                    string xmlTitle = EscapeXml(title);
                    string xmlBody = EscapeXml(message);
                    string psScript =
                        "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null; " +
                        "[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] > $null; " +
                        "$xml = New-Object Windows.Data.Xml.Dom.XmlDocument; " +
                        $"$xml.LoadXml('<toast><visual><binding template=\"ToastGeneric\"><text>{EscapePowerShellSingleQuotes(xmlTitle)}</text><text>{EscapePowerShellSingleQuotes(xmlBody)}</text></binding></visual></toast>'); " +
                        "$toast = [Windows.UI.Notifications.ToastNotification]::new($xml); " +
                        "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('SentinelScan').Show($toast);";

                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript));
                    var psi = new ProcessStartInfo("powershell.exe")
                    {
                        Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {encoded}",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using Process? p = Process.Start(psi);
                    p?.WaitForExit(4500);
                }
            }
            catch
            {
                // Ignore if OS notifications are disabled or restricted on host
            }
        }

        private static string EscapeAppleScriptString(string input)
        {
            return (input ?? string.Empty)
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal)
                .Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal);
        }

        private static string EscapeXml(string input)
        {
            return (input ?? string.Empty)
                .Replace("&", "&amp;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal)
                .Replace("\"", "&quot;", StringComparison.Ordinal)
                .Replace("'", "&apos;", StringComparison.Ordinal)
                .Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal);
        }

        private static string EscapePowerShellSingleQuotes(string input)
        {
            return (input ?? string.Empty).Replace("'", "''", StringComparison.Ordinal);
        }
    }
}
