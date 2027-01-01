using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class DefinitionsService
    {
        // Standard SHA-256 hex digest of the 68-byte industry anti-malware test file.
        // Stored solely as an inert SHA-256 hash digest so no raw test string exists in source or binaries.
        public const string StandardTestFileSha256 = "275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f";

        private readonly AppDataStore _store;
        public DefinitionsDatabase Database { get; private set; }

        public DefinitionsService(AppDataStore store)
        {
            _store = store;
            Database = LoadOrCreateDefault();
        }

        private DefinitionsDatabase LoadOrCreateDefault()
        {
            DefinitionsDatabase? existing = _store.LoadDefinitions();
            List<DetectionRule> defaultRules = CreateDefaultRules();

            if (existing != null && existing.BuiltInRules != null && existing.BuiltInRules.Count > 0)
            {
                // Ensure any new default rules are merged cleanly
                var existingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DetectionRule r in existing.BuiltInRules)
                {
                    existingIds.Add(r.Id);
                }

                foreach (DetectionRule def in defaultRules)
                {
                    if (!existingIds.Contains(def.Id))
                    {
                        existing.BuiltInRules.Add(def);
                    }
                }

                if (existing.BlocklistHashes == null)
                {
                    existing.BlocklistHashes = new List<CustomHashRule>();
                }
                if (existing.AllowlistHashes == null)
                {
                    existing.AllowlistHashes = new List<string>();
                }

                return existing;
            }

            var created = new DefinitionsDatabase
            {
                Version = "2026.12.04-r1",
                UpdatedUtc = DateTime.UtcNow,
                BuiltInRules = defaultRules,
                BlocklistHashes = new List<CustomHashRule>(),
                AllowlistHashes = new List<string>()
            };

            _store.SaveDefinitions(created);
            return created;
        }

        private static List<DetectionRule> CreateDefaultRules()
        {
            return new List<DetectionRule>
            {
                new DetectionRule
                {
                    Id = "SIG.KnownTestHash",
                    Name = "Standard Anti-Malware Test Hash",
                    Category = "Signature (SHA-256)",
                    Severity = ThreatSeverity.Critical,
                    Description = "Matches known industry-standard AV verification test file SHA-256 digest.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "SIG.CustomBlocklist",
                    Name = "Custom SHA-256 Blocklist Match",
                    Category = "Signature (SHA-256)",
                    Severity = ThreatSeverity.Critical,
                    Description = "Matches a user-supplied SHA-256 hash in the local blocklist database.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.RTLOFilename",
                    Name = "Unicode Right-to-Left Override Spoof",
                    Category = "Filename Heuristics",
                    Severity = ThreatSeverity.High,
                    Description = "Detects U+202E directional override characters used to disguise executable extensions.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.DoubleExtension",
                    Name = "Masquerading Double Extension",
                    Category = "Filename Heuristics",
                    Severity = ThreatSeverity.High,
                    Description = "Detects executable/script files disguised with bait document or media extensions (e.g., .pdf.exe, .jpg.scr).",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.DisguisedPE",
                    Name = "Disguised Executable Binary (PE / Mach-O)",
                    Category = "Header Inspection",
                    Severity = ThreatSeverity.High,
                    Description = "Detects valid Windows MZ/PE or macOS Mach-O binaries renamed with document or image extensions.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.RansomNotePattern",
                    Name = "Ransomware Extortion Note Naming",
                    Category = "Behavioral Artifact",
                    Severity = ThreatSeverity.Critical,
                    Description = "Flags typical ransom note filenames dropped during encryption incidents.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.AutorunInf",
                    Name = "Removable Media Autorun Directive",
                    Category = "Persistence",
                    Severity = ThreatSeverity.Medium,
                    Description = "Flags autorun.inf files that launch external binaries automatically on drive mount.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.TempExecutable",
                    Name = "Unsigned/Loose Temp Directory Executable",
                    Category = "Location Heuristics",
                    Severity = ThreatSeverity.Medium,
                    Description = "Combined with packing analysis: packed-looking native binaries staged in root Temp. A normal Temp executable alone is not flagged.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.HighEntropyPacked",
                    Name = "Packed Binary in Temp (combined)",
                    Category = "Entropy Analysis",
                    Severity = ThreatSeverity.Medium,
                    Description = "Entropy alone never flags a file. Only a packed-looking native binary also staged in root Temp is flagged for review.",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.ScriptFileless",
                    Name = "Advanced Script & Fileless Payload",
                    Category = "Script & Fileless",
                    Severity = ThreatSeverity.High,
                    Description = "Detects obfuscated PowerShell/VBScript/WSH/Bash fileless stagers (-EncodedCommand, IEX DownloadString, mshta, ProcessHollowing).",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.RansomwareShadowWipe",
                    Name = "Ransomware Shadow Copy / Backup Wipe",
                    Category = "Ransomware Shield",
                    Severity = ThreatSeverity.Critical,
                    Description = "Detects scripts or commands attempting to delete Volume Shadow Copies (vssadmin, wbadmin, bcdedit recoveryenabled no).",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.MaliciousEmailAttachment",
                    Name = "Malicious Email Attachment (.eml / .msg)",
                    Category = "Email Shield",
                    Severity = ThreatSeverity.High,
                    Description = "Scans downloaded .eml and .msg email files for embedded executable/script attachments (.exe, .scr, .hta, .vbs, .js).",
                    Enabled = true
                },
                new DetectionRule
                {
                    Id = "HEUR.MalwarePupArtifact",
                    Name = "PUP, Adware & Bundler Signature",
                    Category = "Malware & PUP",
                    Severity = ThreatSeverity.Medium,
                    Description = "Flags known potentially unwanted program (PUP), browser hijacker, coin-miner, and adware installer artifacts.",
                    Enabled = true
                }
            };
        }

        public bool IsRuleEnabled(string ruleId)
        {
            foreach (DetectionRule rule in Database.BuiltInRules)
            {
                if (string.Equals(rule.Id, ruleId, StringComparison.OrdinalIgnoreCase))
                {
                    return rule.Enabled;
                }
            }
            return true;
        }

        public void SetRuleEnabled(string ruleId, bool enabled)
        {
            foreach (DetectionRule rule in Database.BuiltInRules)
            {
                if (string.Equals(rule.Id, ruleId, StringComparison.OrdinalIgnoreCase))
                {
                    rule.Enabled = enabled;
                    break;
                }
            }
            Database.UpdatedUtc = DateTime.UtcNow;
            _store.SaveDefinitions(Database);
        }

        public bool IsAllowlisted(string sha256)
        {
            if (string.IsNullOrWhiteSpace(sha256))
            {
                return false;
            }

            foreach (string h in Database.AllowlistHashes)
            {
                if (string.Equals(h, sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public CustomHashRule? FindBlocklistMatch(string sha256)
        {
            if (string.IsNullOrWhiteSpace(sha256))
            {
                return null;
            }

            foreach (CustomHashRule item in Database.BlocklistHashes)
            {
                if (string.Equals(item.Sha256, sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }
            return null;
        }

        public bool AddBlocklistHash(string sha256, string label, ThreatSeverity severity)
        {
            string normalized = NormalizeSha256(sha256);
            if (normalized.Length != 64)
            {
                return false;
            }

            if (FindBlocklistMatch(normalized) != null)
            {
                return false;
            }

            Database.BlocklistHashes.Add(new CustomHashRule
            {
                Sha256 = normalized,
                Label = string.IsNullOrWhiteSpace(label) ? "User.CustomHash" : label.Trim(),
                Severity = severity,
                AddedUtc = DateTime.UtcNow
            });

            Database.UpdatedUtc = DateTime.UtcNow;
            _store.SaveDefinitions(Database);
            return true;
        }

        public void RemoveBlocklistHash(string sha256)
        {
            string normalized = NormalizeSha256(sha256);
            Database.BlocklistHashes.RemoveAll(x => string.Equals(x.Sha256, normalized, StringComparison.OrdinalIgnoreCase));
            Database.UpdatedUtc = DateTime.UtcNow;
            _store.SaveDefinitions(Database);
        }

        public bool AddAllowlistHash(string sha256)
        {
            string normalized = NormalizeSha256(sha256);
            if (normalized.Length != 64 || IsAllowlisted(normalized))
            {
                return false;
            }

            Database.AllowlistHashes.Add(normalized);
            Database.UpdatedUtc = DateTime.UtcNow;
            _store.SaveDefinitions(Database);
            return true;
        }

        public void RemoveAllowlistHash(string sha256)
        {
            string normalized = NormalizeSha256(sha256);
            Database.AllowlistHashes.RemoveAll(x => string.Equals(x, normalized, StringComparison.OrdinalIgnoreCase));
            Database.UpdatedUtc = DateTime.UtcNow;
            _store.SaveDefinitions(Database);
        }

        public void ExportDatabase(string targetPath)
        {
            var opts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Converters = { new JsonStringEnumConverter() }
            };
            File.WriteAllText(targetPath, JsonSerializer.Serialize(Database, opts));
        }

        public bool ImportDatabase(string sourcePath)
        {
            var opts = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter() }
            };
            string json = File.ReadAllText(sourcePath);
            DefinitionsDatabase? imported = JsonSerializer.Deserialize<DefinitionsDatabase>(json, opts);
            if (imported == null || imported.BuiltInRules == null)
            {
                return false;
            }

            Database = imported;
            _store.SaveDefinitions(Database);
            return true;
        }

        public static string ComputeFileSha256(string filePath)
        {
            using FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public static string NormalizeSha256(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string trimmed = input.Trim().ToLowerInvariant();
            if (trimmed.Length != 64)
            {
                return string.Empty;
            }

            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
                if (!isHex)
                {
                    return string.Empty;
                }
            }
            return trimmed;
        }
    }
}
