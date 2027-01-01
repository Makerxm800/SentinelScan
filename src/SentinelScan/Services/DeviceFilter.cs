using System;
using System.Collections.Generic;
using System.Linq;

namespace SentinelScan.Services
{
    /// <summary>One enumerated volume, reduced to what filtering needs.</summary>
    public sealed record DeviceCandidate(string Root, bool IsReady, long TotalSize, string DriveType);

    /// <summary>
    /// "Your devices" must show real drives only — never duplicate mounts or
    /// pseudo/system filesystems (/tmp twice, /sys, /dev, /dev/shm...).
    /// Pure and unit-tested; DashboardView feeds it DriveInfo data.
    /// </summary>
    public static class DeviceFilter
    {
        public static IReadOnlyList<DeviceCandidate> Filter(
            IEnumerable<DeviceCandidate> candidates, bool isWindows, bool isMacOS)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<DeviceCandidate>();

            foreach (DeviceCandidate c in candidates)
            {
                if (!c.IsReady || c.TotalSize <= 0 || string.IsNullOrWhiteSpace(c.Root))
                {
                    continue;
                }

                string root = c.Root.Trim();
                string key = NormalizeKey(root, isWindows);
                if (!seen.Add(key))
                {
                    continue; // duplicate mount of the same volume
                }

                if (!IsRealDrive(root, isWindows, isMacOS))
                {
                    continue;
                }

                result.Add(c with { Root = root });
            }

            // System drive first, then the rest by root name.
            return result
                .OrderByDescending(c => IsSystemRoot(c.Root, isWindows, isMacOS))
                .ThenBy(c => c.Root, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string NormalizeKey(string root, bool isWindows)
        {
            string r = root.Replace('\\', '/');
            if (r.Length > 1)
            {
                r = r.TrimEnd('/');
            }
            return isWindows ? r.ToUpperInvariant() : r;
        }

        private static bool IsSystemRoot(string root, bool isWindows, bool isMacOS)
        {
            if (isWindows)
            {
                return root.StartsWith("C:", StringComparison.OrdinalIgnoreCase);
            }
            return root == "/";
        }

        private static bool IsRealDrive(string root, bool isWindows, bool isMacOS)
        {
            if (isWindows)
            {
                // Real Windows drives are drive-letter roots: C:\, D:\ ...
                return root.Length >= 2
                    && char.IsLetter(root[0])
                    && root[1] == ':'
                    && (root.Length == 2 || root[2] == '\\' || root[2] == '/');
            }

            string r = root.Replace('\\', '/');
            if (r.Length > 1)
            {
                r = r.TrimEnd('/');
            }

            if (isMacOS)
            {
                // Startup disk + mounted volumes only; APFS system mounts
                // (/System/Volumes/*, /dev, /private) are not user drives.
                return r == "/" || r.StartsWith("/Volumes/", StringComparison.Ordinal);
            }

            // Linux/other Unix (proof runs): root disk + user-mounted media.
            // Everything else DriveInfo reports is a pseudo/system mount:
            // /proc, /sys, /dev, /dev/shm, /run, /tmp, /snap, cgroup, etc.
            if (r == "/")
            {
                return true;
            }
            return r.StartsWith("/media/", StringComparison.Ordinal)
                || r.StartsWith("/mnt/", StringComparison.Ordinal)
                || r.StartsWith("/run/media/", StringComparison.Ordinal);
        }
    }
}
