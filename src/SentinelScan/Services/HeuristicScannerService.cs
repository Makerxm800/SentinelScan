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
        public const int MaxStoredCleanRecordsPerScan = 1500;

        private static readonly HashSet<string> ExecutableExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".scr", ".com", ".bat", ".cmd", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".pif", ".msi", ".ps1",
            ".command", ".tool", ".pkg", ".sh", ".action", ".workflow"
        };

        private static readonly HashSet<string> ScriptExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".bat", ".cmd", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".ps1", ".sh", ".command", ".py", ".rb"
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

        private static readonly HashSet<string> ArchiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".dmg", ".cab", ".nupkg"
        };

        private static readonly HashSet<string> DocumentExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".rtf", ".csv"
        };

        private static readonly HashSet<string> MediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".ico", ".bmp", ".mp3", ".wav", ".flac", ".mp4", ".mkv", ".mov", ".avi"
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
        private readonly QuarantineService? _quarantine;

        public HeuristicScannerService(AppDataStore store, DefinitionsService definitions, QuarantineService? quarantine = null)
        {
            _store = store;
            _definitions = definitions;
            _quarantine = quarantine;
        }

        public static string ClassifyFileCategory(string extension, bool isPe, bool isMachO)
        {
            if (isPe || string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".msi", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".scr", StringComparison.OrdinalIgnoreCase))
                return "Executable";
            if (isMachO || string.Equals(extension, ".pkg", StringComparison.OrdinalIgnoreCase))
                return "macOS Binary";
            if (string.Equals(extension, ".dll", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".sys", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".dylib", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".so", StringComparison.OrdinalIgnoreCase))
                return "System Library";
            if (ScriptExtensions.Contains(extension))
                return "Script";
            if (ArchiveExtensions.Contains(extension))
                return "Archive";
            if (DocumentExtensions.Contains(extension))
                return "Document";
            if (MediaExtensions.Contains(extension))
                return "Media";
            return "Data / Config";
        }

        public static string ClassifyBinaryFormat(string extension, bool isPe, bool isMachO)
        {
            if (isPe) return "Windows PE Binary (MZ/PE)";
            if (isMachO) return "macOS Mach-O Binary";
            if (ScriptExtensions.Contains(extension)) return $"Script ({extension.ToLowerInvariant()})";
            if (ArchiveExtensions.Contains(extension)) return $"Compressed Archive ({extension.ToLowerInvariant()})";
            if (DocumentExtensions.Contains(extension)) return $"Document ({extension.ToLowerInvariant()})";
            if (MediaExtensions.Contains(extension)) return $"Media Asset ({extension.ToLowerInvariant()})";
            return string.IsNullOrWhiteSpace(extension) ? "Raw Data File" : $"{extension.TrimStart('.').ToUpperInvariant()} File";
        }

        public static int ComputeRiskScore(ThreatSeverity severity, double entropy)
        {
            int baseScore = severity switch
            {
                ThreatSeverity.Critical => 96,
                ThreatSeverity.High => 82,
                ThreatSeverity.Medium => 58,
                _ => 34
            };
            if (entropy >= 7.5) baseScore = Math.Min(99, baseScore + 3);
            return baseScore;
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
                var pendingBatch = new List<InspectedFileRecord>(32);

                foreach (string target in targets)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        summary.WasCancelled = true;
                        break;
                    }

                    if (File.Exists(target))
                    {
                        InspectPathFile(target, summary, pendingBatch, stopwatch, ref lastReportMs, progress, forceReport: true);
                    }
                    else if (Directory.Exists(target))
                    {
                        TraverseDirectory(target, summary, pendingBatch, stopwatch, ref lastReportMs, progress, cancellationToken);
                    }
                }

                stopwatch.Stop();
                summary.Duration = stopwatch.Elapsed;
                summary.CompletedAtLocal = DateTime.Now;
                if (cancellationToken.IsCancellationRequested)
                {
                    summary.WasCancelled = true;
                }

                List<InspectedFileRecord>? finalBatch = null;
                if (pendingBatch.Count > 0)
                {
                    finalBatch = new List<InspectedFileRecord>(pendingBatch);
                    pendingBatch.Clear();
                }

                progress?.Report(new ScanProgress
                {
                    FilesScanned = summary.FilesScanned,
                    CleanCount = summary.CleanFilesCount,
                    FindingsCount = summary.Findings.Count,
                    CriticalCount = summary.CriticalCount,
                    TrustedOrQuarantinedCount = summary.TrustedFilesCount,
                    CurrentFile = summary.WasCancelled ? "Scan stopped by user." : "Scan complete.",
                    ElapsedSeconds = stopwatch.Elapsed.TotalSeconds,
                    RecentBatch = finalBatch
                });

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
            List<InspectedFileRecord> pendingBatch,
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

                    InspectPathFile(files[i], summary, pendingBatch, stopwatch, ref lastReportMs, progress, forceReport: false);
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

            if (full.StartsWith(_store.BaseDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return true;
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
            List<InspectedFileRecord> pendingBatch,
            Stopwatch stopwatch,
            ref long lastReportMs,
            IProgress<ScanProgress>? progress,
            bool forceReport)
        {
            ScanFinding? finding = null;
            InspectedFileRecord? record = null;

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
                record = AnalyzeFileDetailed(info, computeCleanHashForSmallFiles: summary.FilesScanned <= 400);

                if (record.Outcome == InspectedFileOutcome.RiskDetected && record.LinkedFinding != null)
                {
                    finding = record.LinkedFinding;
                    if (finding.Severity == ThreatSeverity.Critical &&
                        _store.Settings.AutoQuarantineCriticalRealtime &&
                        _quarantine != null)
                    {
                        _quarantine.QuarantineFile(info.FullName, finding.RuleName, finding.Severity, out string? qErr);
                        if (string.IsNullOrEmpty(qErr))
                        {
                            finding.Quarantined = true;
                            finding.ActionTaken = "Auto-quarantined into encrypted .qvault container";
                            record.Outcome = InspectedFileOutcome.Quarantined;
                            record.ActionTaken = finding.ActionTaken;
                            summary.TrustedFilesCount++;
                        }
                    }

                    summary.Findings.Add(finding);
                    summary.InspectedFiles.Add(record);
                    pendingBatch.Add(record);
                }
                else if (record.Outcome == InspectedFileOutcome.TrustedAllowlist)
                {
                    summary.TrustedFilesCount++;
                    summary.InspectedFiles.Add(record);
                    pendingBatch.Add(record);
                }
                else
                {
                    summary.CleanFilesCount++;
                    if (summary.CleanFilesCount <= MaxStoredCleanRecordsPerScan)
                    {
                        summary.InspectedFiles.Add(record);
                        pendingBatch.Add(record);
                    }
                }
            }
            catch
            {
                summary.SkippedFiles++;
            }

            long nowMs = stopwatch.ElapsedMilliseconds;
            if (progress != null && (forceReport || finding != null || nowMs - lastReportMs >= 90))
            {
                lastReportMs = nowMs;
                List<InspectedFileRecord>? batchToSend = null;
                if (pendingBatch.Count > 0)
                {
                    batchToSend = new List<InspectedFileRecord>(pendingBatch);
                    pendingBatch.Clear();
                }

                progress.Report(new ScanProgress
                {
                    FilesScanned = summary.FilesScanned,
                    CleanCount = summary.CleanFilesCount,
                    FindingsCount = summary.Findings.Count,
                    CriticalCount = summary.CriticalCount,
                    TrustedOrQuarantinedCount = summary.TrustedFilesCount,
                    CurrentFile = filePath,
                    ElapsedSeconds = stopwatch.Elapsed.TotalSeconds,
                    LatestFinding = finding,
                    RecentBatch = batchToSend
                });
            }
        }

        public ScanFinding? ScanSingleFile(string filePath)
        {
            InspectedFileRecord? rec = InspectSingleFileDetailed(filePath);
            return rec?.LinkedFinding;
        }

        public InspectedFileRecord? InspectSingleFileDetailed(string filePath)
        {
            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    return null;
                }
                return AnalyzeFileDetailed(info, computeCleanHashForSmallFiles: true);
            }
            catch
            {
                return null;
            }
        }

        private InspectedFileRecord AnalyzeFileDetailed(FileInfo info, bool computeCleanHashForSmallFiles)
        {
            string fileName = info.Name;
            string extension = info.Extension;
            long length = info.Length;
            string dirPath = info.DirectoryName ?? string.Empty;

            bool isValidPe = length >= 64 && _store.Settings.InspectExecutableHeaders && CheckIsWindowsPe(info.FullName);
            bool isValidMachO = length >= 32 && !isValidPe && _store.Settings.InspectExecutableHeaders && CheckIsMacMachO(info.FullName);
            bool isNativeBinary = isValidPe || isValidMachO;

            string category = ClassifyFileCategory(extension, isValidPe, isValidMachO);
            string binFormat = ClassifyBinaryFormat(extension, isValidPe, isValidMachO);

            string sha256 = string.Empty;
            bool shouldHashImmediately = length > 0 && (
                (computeCleanHashForSmallFiles && length <= 4 * 1024 * 1024) ||
                length <= 512 * 1024 ||
                ExecutableExtensions.Contains(extension) ||
                PeExtensions.Contains(extension) ||
                _definitions.Database.BlocklistHashes.Count > 0 ||
                _definitions.Database.AllowlistHashes.Count > 0);

            if (shouldHashImmediately)
            {
                sha256 = DefinitionsService.ComputeFileSha256(info.FullName);
                if (!string.IsNullOrEmpty(sha256) && _definitions.IsAllowlisted(sha256))
                {
                    return new InspectedFileRecord
                    {
                        FilePath = info.FullName,
                        FileName = fileName,
                        DirectoryPath = dirPath,
                        Extension = extension,
                        FileCategory = category,
                        BinaryFormat = binFormat,
                        FileSizeBytes = length,
                        LastModifiedLocal = info.LastWriteTime,
                        InspectedAtLocal = DateTime.Now,
                        Outcome = InspectedFileOutcome.TrustedAllowlist,
                        Severity = null,
                        RiskScore = 0,
                        RuleId = "TRUST.Allowlist",
                        RuleName = "Trusted SHA-256 Signature",
                        Reason = "This file's cryptographic SHA-256 hash is registered in your local Trusted Allowlist.",
                        ActionTaken = "Allowed · Trusted SHA-256 signature (file untouched)",
                        Entropy = 0.0,
                        Sha256 = sha256
                    };
                }

                // 1. Standard AV Verification Test Hash
                if (length <= 128 &&
                    _definitions.IsRuleEnabled("SIG.KnownTestHash") &&
                    string.Equals(sha256, DefinitionsService.StandardTestFileSha256, StringComparison.OrdinalIgnoreCase))
                {
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "SIG.KnownTestHash",
                        "Test.StandardVerificationFile",
                        "Matched standard anti-malware verification test file SHA-256 signature.",
                        ThreatSeverity.Critical, 0.0, sha256);
                }

                // 2. Custom SHA-256 Blocklist
                if (_definitions.IsRuleEnabled("SIG.CustomBlocklist"))
                {
                    CustomHashRule? match = _definitions.FindBlocklistMatch(sha256);
                    if (match != null)
                    {
                        return BuildRiskRecord(
                            info, category, binFormat,
                            "SIG.CustomBlocklist",
                            match.Label,
                            "Matched custom SHA-256 blocklist signature in your local threat database.",
                            match.Severity, 0.0, sha256);
                    }
                }
            }

            // 3. Right-to-Left Override Unicode Spoofing
            if (_store.Settings.DetectExtensionSpoofing &&
                _definitions.IsRuleEnabled("HEUR.RTLOFilename") &&
                fileName.IndexOf('\u202E') >= 0)
            {
                return BuildRiskRecord(
                    info, category, binFormat,
                    "HEUR.RTLOFilename",
                    "Heur.Spoof.RTLOFilename",
                    "Filename contains hidden Unicode Right-to-Left Override (U+202E) character used to reverse and disguise dangerous file extensions.",
                    ThreatSeverity.High, 0.0, EnsureHash(info.FullName, sha256));
            }

            // 4. Double Extension Masquerading (e.g., invoice.pdf.exe)
            if (_store.Settings.DetectExtensionSpoofing &&
                _definitions.IsRuleEnabled("HEUR.DoubleExtension") &&
                ExecutableExtensions.Contains(extension))
            {
                string withoutOuterExt = Path.GetFileNameWithoutExtension(fileName);
                string innerExt = Path.GetExtension(withoutOuterExt);
                if (!string.IsNullOrEmpty(innerExt) && BaitExtensions.Contains(innerExt))
                {
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.DoubleExtension",
                        $"Heur.Masquerade.DoubleExt ({innerExt}{extension})",
                        $"Executable file uses deceptive double extension '{innerExt}{extension}' to impersonate a harmless {innerExt} document or media file.",
                        ThreatSeverity.High, 0.0, EnsureHash(info.FullName, sha256));
                }
            }

            // 5. Ransomware Note Naming Artifact
            if (_store.Settings.ProtectionRansomware &&
                _definitions.IsRuleEnabled("HEUR.RansomNotePattern") &&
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
                        return BuildRiskRecord(
                            info, category, binFormat,
                            "HEUR.RansomNotePattern",
                            "Heur.RansomNote.Artifact",
                            "Filename matches known ransomware extortion / recovery instruction note naming pattern.",
                            ThreatSeverity.Critical, 0.0, EnsureHash(info.FullName, sha256));
                    }
                }
            }

            // 5b. Ransomware Shadow Copy / Backup Wipe Script Detection
            if (_store.Settings.ProtectionRansomware &&
                _definitions.IsRuleEnabled("HEUR.RansomwareShadowWipe") &&
                ScriptExtensions.Contains(extension) &&
                length > 16 && length <= 512 * 1024)
            {
                string scriptText = ReadSampleText(info.FullName, 16384);
                if (scriptText.Contains("vssadmin", StringComparison.OrdinalIgnoreCase) && scriptText.Contains("delete shadows", StringComparison.OrdinalIgnoreCase) ||
                    scriptText.Contains("wmic shadowcopy delete", StringComparison.OrdinalIgnoreCase) ||
                    scriptText.Contains("wbadmin delete catalog", StringComparison.OrdinalIgnoreCase) ||
                    (scriptText.Contains("bcdedit", StringComparison.OrdinalIgnoreCase) && scriptText.Contains("recoveryenabled no", StringComparison.OrdinalIgnoreCase)))
                {
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.RansomwareShadowWipe",
                        "Heur.Ransomware.ShadowCopyWipe",
                        "Script contains ransomware recovery-inhibition commands attempting to wipe Volume Shadow Copies or disable OS boot recovery.",
                        ThreatSeverity.Critical, 0.0, EnsureHash(info.FullName, sha256));
                }
            }

            // 5c. Advanced Script & Fileless Stager Inspection
            if (_store.Settings.ProtectionAdvancedScriptAndFileless &&
                _definitions.IsRuleEnabled("HEUR.ScriptFileless") &&
                ScriptExtensions.Contains(extension) &&
                length > 20 && length <= 512 * 1024)
            {
                string scriptText = ReadSampleText(info.FullName, 16384);
                bool hasEncodedPs = scriptText.Contains("-EncodedCommand", StringComparison.OrdinalIgnoreCase) ||
                                    scriptText.Contains("FromBase64String", StringComparison.OrdinalIgnoreCase);
                bool hasDownloadCradle = (scriptText.Contains("DownloadString", StringComparison.OrdinalIgnoreCase) ||
                                           scriptText.Contains("DownloadData", StringComparison.OrdinalIgnoreCase) ||
                                           scriptText.Contains("Invoke-Expression", StringComparison.OrdinalIgnoreCase) ||
                                           scriptText.Contains("IEX(", StringComparison.OrdinalIgnoreCase)) &&
                                          (scriptText.Contains("Net.WebClient", StringComparison.OrdinalIgnoreCase) ||
                                           scriptText.Contains("http://", StringComparison.OrdinalIgnoreCase) ||
                                           scriptText.Contains("https://", StringComparison.OrdinalIgnoreCase));
                bool hasWshDropper = scriptText.Contains("WScript.Shell", StringComparison.OrdinalIgnoreCase) &&
                                     scriptText.Contains("ADODB.Stream", StringComparison.OrdinalIgnoreCase);

                if ((hasEncodedPs && hasDownloadCradle) || hasWshDropper)
                {
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.ScriptFileless",
                        "Heur.Fileless.ScriptStager",
                        "Script exhibits fileless in-memory execution stager patterns (encoded cradle / WSH stream dropper).",
                        ThreatSeverity.High, 0.0, EnsureHash(info.FullName, sha256));
                }
            }

            // 5d. Block Potentially Malicious Email Attachments (.eml / .msg)
            if (_store.Settings.ProtectionBlockMaliciousEmailAttachments &&
                _definitions.IsRuleEnabled("HEUR.MaliciousEmailAttachment") &&
                (string.Equals(extension, ".eml", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(extension, ".msg", StringComparison.OrdinalIgnoreCase)) &&
                length > 64 && length <= 16 * 1024 * 1024)
            {
                string mailSample = ReadSampleText(info.FullName, 65536);
                string[] riskyAttachmentPatterns =
                {
                    ".exe\"", ".scr\"", ".hta\"", ".vbs\"", ".vbe\"", ".js\"", ".jse\"", ".wsf\"", ".bat\"", ".cmd\"", ".ps1\"", ".iso\""
                };
                foreach (string pat in riskyAttachmentPatterns)
                {
                    if (mailSample.Contains("filename=", StringComparison.OrdinalIgnoreCase) &&
                        mailSample.Contains(pat, StringComparison.OrdinalIgnoreCase))
                    {
                        return BuildRiskRecord(
                            info, "Email Message", $"Email Container ({extension.ToLowerInvariant()})",
                            "HEUR.MaliciousEmailAttachment",
                            $"Heur.Email.ExecutableAttachment ({pat.Trim('\"')})",
                            $"Email message contains an embedded executable or script attachment ({pat.Trim('\"')}) commonly used in phishing campaigns.",
                            ThreatSeverity.High, 0.0, EnsureHash(info.FullName, sha256));
                    }
                }
            }

            // 5e. Malware & PUP / Adware / Miner Naming Heuristics
            if (_store.Settings.ProtectionMalwareAndPup &&
                _definitions.IsRuleEnabled("HEUR.MalwarePupArtifact") &&
                (ExecutableExtensions.Contains(extension) || PeExtensions.Contains(extension)))
            {
                string lowerName = fileName.ToLowerInvariant();
                if (lowerName.Contains("xmrig", StringComparison.Ordinal) ||
                    lowerName.Contains("cryptominer", StringComparison.Ordinal) ||
                    lowerName.Contains("kmspico", StringComparison.Ordinal) ||
                    lowerName.Contains("keygen_patch", StringComparison.Ordinal) ||
                    lowerName.Contains("adware_installer", StringComparison.Ordinal))
                {
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.MalwarePupArtifact",
                        "Heur.PUP.UnwantedProgram",
                        "Executable matches known Potentially Unwanted Program (PUP), unauthorized miner, or crack/bundler naming signature.",
                        ThreatSeverity.Medium, 0.0, EnsureHash(info.FullName, sha256));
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
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.AutorunInf",
                        "Heur.Persistence.AutorunInf",
                        "Autorun directive configured to launch an executable automatically when a removable drive is opened.",
                        ThreatSeverity.Medium, 0.0, EnsureHash(info.FullName, sha256));
                }
            }

            double computedEntropy = 0.0;

            if (length >= 64)
            {
                // 7. Disguised PE / Mach-O Binary (native header inside .jpg/.pdf/.txt/etc.)
                if (isNativeBinary &&
                    _store.Settings.InspectExecutableHeaders &&
                    _definitions.IsRuleEnabled("HEUR.DisguisedPE") &&
                    BaitExtensions.Contains(extension))
                {
                    computedEntropy = CalculateFileEntropy(info.FullName, maxSampleBytes: 2 * 1024 * 1024);
                    string binKind = isValidMachO ? "MachOBinary" : "PEBinary";
                    return BuildRiskRecord(
                        info, category, binFormat,
                        "HEUR.DisguisedPE",
                        $"Heur.Disguised.{binKind} ({extension})",
                        $"File claims to be '{extension}' by name, but raw header bytes reveal a compiled {binFormat} executable.",
                        ThreatSeverity.High, computedEntropy, EnsureHash(info.FullName, sha256));
                }

                // 8. Loose Executable Directly Inside Root Temp Folder
                if (_definitions.IsRuleEnabled("HEUR.TempExecutable") && ExecutableExtensions.Contains(extension))
                {
                    string tempRoot = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string? parentDir = dirPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (!string.IsNullOrEmpty(parentDir) && string.Equals(parentDir, tempRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        computedEntropy = isNativeBinary ? CalculateFileEntropy(info.FullName, 1024 * 1024) : 0.0;
                        return BuildRiskRecord(
                            info, category, binFormat,
                            "HEUR.TempExecutable",
                            "Heur.Suspicious.RootTempExec",
                            "Standalone executable or script placed directly inside the root OS Temp folder — a frequent staging path for droppers.",
                            ThreatSeverity.Medium, computedEntropy, EnsureHash(info.FullName, sha256));
                    }
                }

                // 9. High-Entropy Packed Native Binary
                if (isNativeBinary && (PeExtensions.Contains(extension) || isValidMachO))
                {
                    computedEntropy = Math.Round(CalculateFileEntropy(info.FullName, maxSampleBytes: 2 * 1024 * 1024), 2);
                    if (_store.Settings.DetectHighEntropyBinaries &&
                        _definitions.IsRuleEnabled("HEUR.HighEntropyPacked") &&
                        computedEntropy >= _store.Settings.HighEntropyThreshold)
                    {
                        return BuildRiskRecord(
                            info, category, binFormat,
                            "HEUR.HighEntropyPacked",
                            "Heur.Packed.HighEntropyBinary",
                            $"Executable binary has elevated Shannon byte entropy ({computedEntropy:F2} / 8.00 ≥ {_store.Settings.HighEntropyThreshold:F2}), characteristic of compressed packers, crypters, or obfuscated payloads.",
                            ThreatSeverity.Low, computedEntropy, EnsureHash(info.FullName, sha256));
                    }
                }
            }

            return new InspectedFileRecord
            {
                FilePath = info.FullName,
                FileName = fileName,
                DirectoryPath = dirPath,
                Extension = extension,
                FileCategory = category,
                BinaryFormat = binFormat,
                FileSizeBytes = length,
                LastModifiedLocal = info.LastWriteTime,
                InspectedAtLocal = DateTime.Now,
                Outcome = InspectedFileOutcome.VerifiedClean,
                Severity = null,
                RiskScore = 0,
                RuleId = string.Empty,
                RuleName = "Verified Clean",
                Reason = isNativeBinary
                    ? $"Verified {binFormat} header & entropy ({computedEntropy:F2} / 8.00) — no spoofing or blocklisted signatures detected."
                    : "Passed offline heuristic, extension masquerade, and signature checks with zero risk indicators.",
                ActionTaken = "Read-only inspection · Original file left untouched",
                Entropy = computedEntropy,
                Sha256 = sha256
            };
        }

        private static InspectedFileRecord BuildRiskRecord(
            FileInfo info,
            string category,
            string binFormat,
            string ruleId,
            string ruleName,
            string reason,
            ThreatSeverity severity,
            double entropy,
            string sha256)
        {
            int score = ComputeRiskScore(severity, entropy);
            double roundedEnt = Math.Round(entropy, 2);
            const string actionText = "Flagged for review · File untouched until you quarantine or trust it";

            var finding = new ScanFinding
            {
                FilePath = info.FullName,
                FileName = info.Name,
                DirectoryPath = info.DirectoryName ?? string.Empty,
                Extension = info.Extension,
                FileCategory = category,
                BinaryFormat = binFormat,
                RuleId = ruleId,
                RuleName = ruleName,
                Reason = reason,
                ActionTaken = actionText,
                Severity = severity,
                RiskScore = score,
                FileSizeBytes = info.Length,
                Entropy = roundedEnt,
                Sha256 = sha256,
                LastModifiedLocal = info.LastWriteTime,
                DetectedAtLocal = DateTime.Now
            };

            return new InspectedFileRecord
            {
                FilePath = info.FullName,
                FileName = info.Name,
                DirectoryPath = info.DirectoryName ?? string.Empty,
                Extension = info.Extension,
                FileCategory = category,
                BinaryFormat = binFormat,
                FileSizeBytes = info.Length,
                LastModifiedLocal = info.LastWriteTime,
                InspectedAtLocal = finding.DetectedAtLocal,
                Outcome = InspectedFileOutcome.RiskDetected,
                Severity = severity,
                RiskScore = score,
                RuleId = ruleId,
                RuleName = ruleName,
                Reason = reason,
                ActionTaken = actionText,
                Entropy = roundedEnt,
                Sha256 = sha256,
                LinkedFinding = finding
            };
        }

        private static string EnsureHash(string filePath, string existingSha256)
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
                if (read < 64 || dosHeader[0] != 0x4D || dosHeader[1] != 0x5A)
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

                return peSig[0] == 0x50 && peSig[1] == 0x45 && peSig[2] == 0x00 && peSig[3] == 0x00;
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
