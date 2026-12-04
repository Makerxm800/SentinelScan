using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class HeuristicScannerService
    {
        private static readonly HashSet<string> ExecutableExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".scr", ".com", ".bat", ".cmd", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".pif", ".msi", ".ps1",
            ".command", ".tool", ".pkg", ".sh", ".action", ".workflow"
        };

        private static readonly HashSet<string> BaitExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf",
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".svg",
            ".mp3", ".mp4", ".wav", ".avi", ".mkv", ".mov", ".zip", ".rar", ".7z", ".csv"
        };

        private static readonly HashSet<string> PeExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".dll", ".scr", ".sys", ".ocx", ".cpl", ".efi", ".dylib", ".so"
        };

        private static readonly string[] RansomNotePrefixes = new[]
        {
            "decrypt_instructions",
            "how_to_decrypt",
            "how_to_recover_files",
            "restore_my_files",
            "readme_to_decrypt",
            "recover_your_files"
        };

        private readonly AppDataStore _store;
        private readonly DefinitionsService _definitions;

        public HeuristicScannerService(AppDataStore store, DefinitionsService definitions)
        {
            _store = store;
            _definitions = definitions;
        }

        public List<string> GetQuickScanTargets()
        {
            var targets = new List<string>();
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            AddIfExists(targets, Path.Combine(userProfile, "Downloads"));
            AddIfExists(targets, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            if (OperatingSystem.IsMacOS())
            {
                AddIfExists(targets, Path.Combine(userProfile, "Library", "LaunchAgents"));
            }
            else
            {
                AddIfExists(targets, Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            }
            AddIfExists(targets, Path.GetTempPath());

            return targets;
        }

        public List<string> GetDeepScanTargets()
        {
            var targets = new List<string>();
            AddIfExists(targets, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (OperatingSystem.IsMacOS())
            {
                AddIfExists(targets, "/Users/Shared");
                AddIfExists(targets, "/Library/LaunchAgents");
            }
            else
            {
                AddIfExists(targets, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
                AddIfExists(targets, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
            }
            return targets;
        }

        private static void AddIfExists(List<string> list, string? path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                string full = Path.GetFullPath(path);
                foreach (string existing in list)
                {
                    if (string.Equals(existing, full, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                list.Add(full);
            }
        }

        public Task<ScanSummary> RunScanAsync(
            ScanModeType mode,
            IEnumerable<string> targetPaths,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken)
        {
            return Task.Run(() =>
            {
                var summary = new ScanSummary
                {
                    Mode = mode,
                    StartedAtLocal = DateTime.Now
                };

                var targets = new List<string>();
                foreach (string p in targetPaths)
                {
                    if (!string.IsNullOrWhiteSpace(p))
                    {
                        targets.Add(p);
                    }
                }

                summary.TargetDescription = targets.Count == 1 ? targets[0] : $"{targets.Count} locations";
                var stopwatch = Stopwatch.StartNew();
                long lastReportMs = 0;

                foreach (string target in targets)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        summary.WasCancelled = true;
                        break;
                    }

                    if (File.Exists(target))
                    {
                        InspectPathFile(target, summary, stopwatch, ref lastReportMs, progress, forceReport: true);
                    }
                    else if (Directory.Exists(target))
                    {
                        TraverseDirectory(target, summary, stopwatch, ref lastReportMs, progress, cancellationToken);
                    }
                }

                stopwatch.Stop();
                summary.Duration = stopwatch.Elapsed;
                summary.CompletedAtLocal = DateTime.Now;
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.WasCancelled = true;
                }

                progress?.Report(new ScanProgress
                {
                    FilesScanned = summary.FilesScanned,
                    FindingsCount = summary.Findings.Count,
                    CriticalCount = summary.CriticalCount,
                    CurrentFile = summary.WasCancelled ? "Scan cancelled." : "Scan complete.",
                    ElapsedSeconds = stopwatch.Elapsed.TotalSeconds
                });

                // Persist statistics & history
                _store.Settings.TotalFilesScannedLifetime += summary.FilesScanned;
                _store.Settings.LastScanFilesScanned = summary.FilesScanned;
                _store.Settings.LastScanFindings = summary.Findings.Count;
                _store.Settings.LastScanCritical = summary.CriticalCount;
                _store.SaveSettings();

                _store.AddHistoryEntry(new ScanHistoryEntry
                {
                    TimestampLocal = summary.CompletedAtLocal,
                    Mode = FormatModeLabel(mode),
                    Target = summary.TargetDescription,
                    FilesScanned = summary.FilesScanned,
                    FindingsCount = summary.Findings.Count,
                    CriticalCount = summary.CriticalCount,
                    DurationSeconds = Math.Round(summary.Duration.TotalSeconds, 2),
                    Status = summary.WasCancelled ? "Cancelled" : "Completed"
                });

                return summary;
            }, cancellationToken);
        }

        private static string FormatModeLabel(ScanModeType mode)
        {
            return mode switch
            {
                ScanModeType.Quick => "Quick Scan",
                ScanModeType.Deep => "Deep Scan",
                ScanModeType.SingleFile => "Single File",
                _ => "Custom Scan"
            };
        }

        private void TraverseDirectory(
            string rootDirectory,
            ScanSummary summary,
            Stopwatch stopwatch,
            ref long lastReportMs,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken)
        {
            var stack = new Stack<string>();
            stack.Push(rootDirectory);

            while (stack.Count > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.WasCancelled = true;
                    return;
                }

                string currentDir = stack.Pop();
                if (IsExcludedDirectory(currentDir))
                {
                    continue;
                }

                string[] files;
                try
                {
                    files = Directory.GetFiles(currentDir);
                }
                catch
                {
                    summary.SkippedFiles++;
                    continue;
                }

                for (int i = 0; i < files.Length; i++)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        summary.WasCancelled = true;
                        return;
                    }

                    InspectPathFile(files[i], summary, stopwatch, ref lastReportMs, progress, forceReport: false);
                }

                try
                {
                    string[] subDirs = Directory.GetDirectories(currentDir);
                    for (int i = subDirs.Length - 1; i >= 0; i--)
                    {
                        string sub = subDirs[i];
                        try
                        {
                            FileAttributes attrs = File.GetAttributes(sub);
                            if ((attrs & FileAttributes.ReparsePoint) != 0)
                            {
                                // Skip symlink / junction loops
                                continue;
                            }
                            if (!_store.Settings.ScanHiddenFiles && (attrs & FileAttributes.Hidden) != 0)
                            {
                                continue;
                            }
                        }
                        catch
                        {
                            continue;
                        }

                        stack.Push(sub);
                    }
                }
                catch
                {
                    // Ignore inaccessible directory enumeration
                }
            }
        }

        private bool IsExcludedDirectory(string directoryPath)
        {
            string full;
            try
            {
                full = Path.GetFullPath(directoryPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return false;
            }

            foreach (string excluded in _store.Settings.ExcludedDirectories)
            {
                if (string.IsNullOrWhiteSpace(excluded))
                {
                    continue;
                }

                string normEx = excluded.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (full.StartsWith(normEx, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private void InspectPathFile(
            string filePath,
            ScanSummary summary,
            Stopwatch stopwatch,
            ref long lastReportMs,
            IProgress<ScanProgress>? progress,
            bool forceReport)
        {
            ScanFinding? finding = null;
            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    return;
                }

                if (!_store.Settings.ScanHiddenFiles && (info.Attributes & FileAttributes.Hidden) != 0)
                {
                    return;
                }

                long maxBytes = Math.Max(1, _store.Settings.MaxScanFileSizeMb) * 1024L * 1024L;
                if (info.Length > maxBytes)
                {
                    summary.SkippedFiles++;
                    return;
                }

                summary.FilesScanned++;
                finding = AnalyzeFile(info);
                if (finding != null)
                {
                    summary.Findings.Add(finding);
                }
            }
            catch
            {
                summary.SkippedFiles++;
            }

            long nowMs = stopwatch.ElapsedMilliseconds;
            if (progress != null && (forceReport || finding != null || nowMs - lastReportMs >= 85))
            {
                lastReportMs = nowMs;
                progress.Report(new ScanProgress
                {
                    FilesScanned = summary.FilesScanned,
                    FindingsCount = summary.Findings.Count,
                    CriticalCount = summary.CriticalCount,
                    CurrentFile = filePath,
                    ElapsedSeconds = stopwatch.Elapsed.TotalSeconds,
                    LatestFinding = finding
                });
            }
        }

        public ScanFinding? ScanSingleFile(string filePath)
        {
            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    return null;
                }
                return AnalyzeFile(info);
            }
            catch
            {
                return null;
            }
        }

        private ScanFinding? AnalyzeFile(FileInfo info)
        {
            string fileName = info.Name;
            string extension = info.Extension;
            long length = info.Length;

            // Read sample header + compute entropy/hash only when needed or for small/relevant files
            string sha256 = string.Empty;

            // Always compute SHA-256 for files <= 16 MB or executable/script types, or if custom blocklist has entries
            bool shouldHashImmediately = length > 0 && (
                length <= 16 * 1024 * 1024 ||
                ExecutableExtensions.Contains(extension) ||
                PeExtensions.Contains(extension) ||
                _definitions.Database.BlocklistHashes.Count > 0);

            if (shouldHashImmediately)
            {
                sha256 = DefinitionsService.ComputeFileSha256(info.FullName);
                if (_definitions.IsAllowlisted(sha256))
                {
                    return null;
                }

                // 1. Standard AV Verification Test Hash (68-byte test file)
                if (length <= 128 &&
                    _definitions.IsRuleEnabled("SIG.KnownTestHash") &&
                    string.Equals(sha256, DefinitionsService.StandardTestFileSha256, StringComparison.OrdinalIgnoreCase))
                {
                    return CreateFinding(
                        info,
                        "SIG.KnownTestHash",
                        "Test.StandardVerificationFile",
                        "Matched standard anti-malware verification test file SHA-256 signature.",
                        ThreatSeverity.Critical,
                        0.0,
                        sha256);
                }

                // 2. Custom SHA-256 Blocklist
                if (_definitions.IsRuleEnabled("SIG.CustomBlocklist"))
                {
                    CustomHashRule? match = _definitions.FindBlocklistMatch(sha256);
                    if (match != null)
                    {
                        return CreateFinding(
                            info,
                            "SIG.CustomBlocklist",
                            match.Label,
                            "Matched custom SHA-256 blocklist rule.",
                            match.Severity,
                            0.0,
                            sha256);
                    }
                }
            }

            // 3. Right-to-Left Override Unicode Spoofing
            if (_definitions.IsRuleEnabled("HEUR.RTLOFilename") && fileName.IndexOf('\u202E') >= 0)
            {
                return CreateFinding(
                    info,
                    "HEUR.RTLOFilename",
                    "Heur.Spoof.RTLOFilename",
                    "Filename contains Unicode Right-to-Left Override (U+202E) used to disguise file extensions.",
                    ThreatSeverity.High,
                    0.0,
                    EnsureHash(info.FullName, sha256));
            }

            // 4. Double Extension Masquerading (e.g., invoice.pdf.exe)
            if (_definitions.IsRuleEnabled("HEUR.DoubleExtension") && ExecutableExtensions.Contains(extension))
            {
                string withoutOuterExt = Path.GetFileNameWithoutExtension(fileName);
                string innerExt = Path.GetExtension(withoutOuterExt);
                if (!string.IsNullOrEmpty(innerExt) && BaitExtensions.Contains(innerExt))
                {
                    return CreateFinding(
                        info,
                        "HEUR.DoubleExtension",
                        $"Heur.Masquerade.DoubleExt ({innerExt}{extension})",
                        $"Executable file uses double extension '{innerExt}{extension}' to mimic a harmless document or media file.",
                        ThreatSeverity.High,
                        0.0,
                        EnsureHash(info.FullName, sha256));
                }
            }

            // 5. Ransomware Note Naming Artifact
            if (_definitions.IsRuleEnabled("HEUR.RansomNotePattern") &&
                (string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(extension, ".hta", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(extension, ".html", StringComparison.OrdinalIgnoreCase)) &&
                length > 32 && length < 256 * 1024)
            {
                string lowerStem = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
                foreach (string prefix in RansomNotePrefixes)
                {
                    if (lowerStem.Contains(prefix, StringComparison.Ordinal))
                    {
                        return CreateFinding(
                            info,
                            "HEUR.RansomNotePattern",
                            "Heur.RansomNote.Artifact",
                            "Filename matches common ransomware extortion note pattern.",
                            ThreatSeverity.Critical,
                            0.0,
                            EnsureHash(info.FullName, sha256));
                    }
                }
            }

            // 6. Autorun.inf inspection
            if (_definitions.IsRuleEnabled("HEUR.AutorunInf") &&
                string.Equals(fileName, "autorun.inf", StringComparison.OrdinalIgnoreCase) &&
                length > 0 && length < 64 * 1024)
            {
                string content = ReadSampleText(info.FullName, 4096);
                if (content.Contains("[autorun]", StringComparison.OrdinalIgnoreCase) &&
                    (content.Contains("open=", StringComparison.OrdinalIgnoreCase) ||
                     content.Contains("shellexecute=", StringComparison.OrdinalIgnoreCase)))
                {
                    return CreateFinding(
                        info,
                        "HEUR.AutorunInf",
                        "Heur.Persistence.AutorunInf",
                        "Autorun directive configured to execute binary automatically upon volume access.",
                        ThreatSeverity.Medium,
                        0.0,
                        EnsureHash(info.FullName, sha256));
                }
            }

            // Binary header & entropy inspection for non-empty files
            if (length >= 64)
            {
                bool isValidPe = CheckIsWindowsPe(info.FullName);
                bool isValidMachO = !isValidPe && CheckIsMacMachO(info.FullName);
                bool isNativeBinary = isValidPe || isValidMachO;

                // 7. Disguised PE / Mach-O Binary (native header inside .jpg/.pdf/.txt/etc.)
                if (isNativeBinary && _definitions.IsRuleEnabled("HEUR.DisguisedPE") && BaitExtensions.Contains(extension))
                {
                    double ent = CalculateFileEntropy(info.FullName, maxSampleBytes: 2 * 1024 * 1024);
                    string binKind = isValidMachO ? "MachOBinary" : "PEBinary";
                    return CreateFinding(
                        info,
                        "HEUR.DisguisedPE",
                        $"Heur.Disguised.{binKind} ({extension})",
                        $"File carries non-executable extension '{extension}' but contains a compiled native executable header.",
                        ThreatSeverity.High,
                        ent,
                        EnsureHash(info.FullName, sha256));
                }

                // 8. Loose Executable Directly Inside Root Temp Folder
                if (_definitions.IsRuleEnabled("HEUR.TempExecutable") && ExecutableExtensions.Contains(extension))
                {
                    string tempRoot = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string? parentDir = info.DirectoryName?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (!string.IsNullOrEmpty(parentDir) && string.Equals(parentDir, tempRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        double ent = isNativeBinary ? CalculateFileEntropy(info.FullName, 1024 * 1024) : 0.0;
                        return CreateFinding(
                            info,
                            "HEUR.TempExecutable",
                            "Heur.Suspicious.RootTempExec",
                            "Standalone executable or script located directly inside the root temporary directory.",
                            ThreatSeverity.Medium,
                            ent,
                            EnsureHash(info.FullName, sha256));
                    }
                }

                // 9. High-Entropy Packed Native Binary
                if (isNativeBinary && _definitions.IsRuleEnabled("HEUR.HighEntropyPacked") && (PeExtensions.Contains(extension) || isValidMachO))
                {
                    double entropy = CalculateFileEntropy(info.FullName, maxSampleBytes: 2 * 1024 * 1024);
                    if (entropy >= _store.Settings.HighEntropyThreshold)
                    {
                        return CreateFinding(
                            info,
                            "HEUR.HighEntropyPacked",
                            "Heur.Packed.HighEntropyBinary",
                            $"Executable binary has high Shannon byte entropy ({entropy:F2} / 8.00), typical of packed or encrypted payloads.",
                            ThreatSeverity.Low,
                            entropy,
                            EnsureHash(info.FullName, sha256));
                    }
                }
            }

            return null;
        }

        private string EnsureHash(string filePath, string existingSha256)
        {
            if (!string.IsNullOrEmpty(existingSha256))
            {
                return existingSha256;
            }
            try
            {
                return DefinitionsService.ComputeFileSha256(filePath);
            }
            catch
            {
                return string.Empty;
            }
        }

        private ScanFinding? CreateFinding(
            FileInfo info,
            string ruleId,
            string ruleName,
            string reason,
            ThreatSeverity severity,
            double entropy,
            string sha256)
        {
            if (!string.IsNullOrEmpty(sha256) && _definitions.IsAllowlisted(sha256))
            {
                return null;
            }

            return new ScanFinding
            {
                FilePath = info.FullName,
                FileName = info.Name,
                RuleId = ruleId,
                RuleName = ruleName,
                Reason = reason,
                Severity = severity,
                FileSizeBytes = info.Length,
                Entropy = Math.Round(entropy, 2),
                Sha256 = sha256,
                DetectedAtLocal = DateTime.Now
            };
        }

        public static bool CheckIsWindowsPe(string filePath)
        {
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (fs.Length < 64)
                {
                    return false;
                }

                Span<byte> dosHeader = stackalloc byte[64];
                int read = fs.Read(dosHeader);
                if (read < 64 || dosHeader[0] != 0x4D || dosHeader[1] != 0x5A) // 'M', 'Z'
                {
                    return false;
                }

                int peOffset = BitConverter.ToInt32(dosHeader.Slice(0x3C, 4));
                if (peOffset < 64 || peOffset > fs.Length - 4 || peOffset > 1024 * 1024)
                {
                    return false;
                }

                fs.Seek(peOffset, SeekOrigin.Begin);
                Span<byte> peSig = stackalloc byte[4];
                if (fs.Read(peSig) < 4)
                {
                    return false;
                }

                return peSig[0] == 0x50 && peSig[1] == 0x45 && peSig[2] == 0x00 && peSig[3] == 0x00; // "PE\0\0"
            }
            catch
            {
                return false;
            }
        }

        public static bool CheckIsMacMachO(string filePath)
        {
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (fs.Length < 32)
                {
                    return false;
                }

                Span<byte> magic = stackalloc byte[4];
                if (fs.Read(magic) < 4)
                {
                    return false;
                }

                uint m = BitConverter.ToUInt32(magic);
                // MH_MAGIC (0xFEEDFACE), MH_CIGAM (0xCEFAEDFE), MH_MAGIC_64 (0xFEEDFACF), MH_CIGAM_64 (0xCFFAEDFE)
                return m == 0xFEEDFACEu || m == 0xCEFAEDFEu || m == 0xFEEDFACFu || m == 0xCFFAEDFEu;
            }
            catch
            {
                return false;
            }
        }

        public static double CalculateFileEntropy(string filePath, int maxSampleBytes = 2 * 1024 * 1024)
        {
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                long totalToRead = Math.Min(fs.Length, maxSampleBytes);
                if (totalToRead <= 0)
                {
                    return 0.0;
                }

                long[] counts = new long[256];
                byte[] buffer = new byte[65536];
                long remaining = totalToRead;
                long totalRead = 0;

                while (remaining > 0)
                {
                    int chunk = (int)Math.Min(buffer.Length, remaining);
                    int n = fs.Read(buffer, 0, chunk);
                    if (n <= 0)
                    {
                        break;
                    }

                    for (int i = 0; i < n; i++)
                    {
                        counts[buffer[i]]++;
                    }

                    totalRead += n;
                    remaining -= n;
                }

                if (totalRead == 0)
                {
                    return 0.0;
                }

                double entropy = 0.0;
                double invTotal = 1.0 / totalRead;
                for (int i = 0; i < 256; i++)
                {
                    if (counts[i] > 0)
                    {
                        double p = counts[i] * invTotal;
                        entropy -= p * Math.Log2(p);
                    }
                }
                return entropy;
            }
            catch
            {
                return 0.0;
            }
        }

        private static string ReadSampleText(string filePath, int maxBytes)
        {
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                int count = (int)Math.Min(fs.Length, maxBytes);
                byte[] buf = new byte[count];
                int n = fs.Read(buf, 0, count);
                return Encoding.UTF8.GetString(buf, 0, n);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
