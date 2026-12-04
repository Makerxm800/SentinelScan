using System;
using System.Diagnostics;
using System.IO;

namespace SentinelScan.Services
{
    public static class PlatformShellHelper
    {
        public static void OpenPathOrUrl(string pathOrUrl)
        {
            if (string.IsNullOrWhiteSpace(pathOrUrl))
            {
                return;
            }

            try
            {
                if (OperatingSystem.IsMacOS())
                {
                    var psi = new ProcessStartInfo("open")
                    {
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add(pathOrUrl);
                    Process.Start(psi);
                }
                else
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = pathOrUrl,
                        UseShellExecute = true
                    });
                }
            }
            catch
            {
                // Ignore shell launch error
            }
        }

        public static void RevealFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }

            try
            {
                if (OperatingSystem.IsMacOS())
                {
                    var psi = new ProcessStartInfo("open")
                    {
                        UseShellExecute = false
                    };
                    if (File.Exists(filePath))
                    {
                        psi.ArgumentList.Add("-R");
                        psi.ArgumentList.Add(filePath);
                    }
                    else
                    {
                        string? dir = Path.GetDirectoryName(filePath);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            psi.ArgumentList.Add(dir);
                        }
                    }
                    Process.Start(psi);
                }
                else if (OperatingSystem.IsWindows())
                {
                    string? dir = Path.GetDirectoryName(filePath);
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = File.Exists(filePath)
                            ? $"/select,\"{filePath}\""
                            : $"\"{dir}\"",
                        UseShellExecute = true
                    });
                }
            }
            catch
            {
                // Ignore shell launch error
            }
        }

        public static void OpenSystemFirewallSettings()
        {
            try
            {
                if (OperatingSystem.IsMacOS())
                {
                    OpenPathOrUrl("x-apple.systempreferences:com.apple.Network-Settings.extension");
                }
                else if (OperatingSystem.IsWindows())
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "control.exe",
                        Arguments = "firewall.cpl",
                        UseShellExecute = true
                    });
                }
            }
            catch
            {
                // Ignore launch failure
            }
        }
    }
}
