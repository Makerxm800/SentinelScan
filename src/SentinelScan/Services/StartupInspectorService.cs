using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class StartupInspectorService
    {
        private const string HkcuRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string HkcuRunOncePath = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        private const string HklmRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string DisabledBackupSubKey = @"Software\SentinelScan\DisabledStartup";

        private readonly AppDataStore _store;

        public StartupInspectorService(AppDataStore store)
        {
            _store = store;
        }

        public List<StartupEntry> GetStartupEntries()
        {
            var entries = new List<StartupEntry>();

            ReadRegistryStartupKey(Registry.CurrentUser, HkcuRunPath, "HKCU\\...\\Run", isCurrentUser: true, isEnabled: true, entries);
            ReadRegistryStartupKey(Registry.CurrentUser, HkcuRunOncePath, "HKCU\\...\\RunOnce", isCurrentUser: true, isEnabled: true, entries);
            ReadRegistryStartupKey(Registry.CurrentUser, DisabledBackupSubKey, "HKCU (Disabled by SentinelScan)", isCurrentUser: true, isEnabled: false, entries);
            ReadRegistryStartupKey(Registry.LocalMachine, HklmRunPath, "HKLM\\...\\Run", isCurrentUser: false, isEnabled: true, entries);

            ReadStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "User Startup Folder", entries);
            ReadStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Common Startup Folder", entries);

            return entries;
        }

        private static void ReadRegistryStartupKey(
            RegistryKey root,
            string subKeyPath,
            string label,
            bool isCurrentUser,
            bool isEnabled,
            List<StartupEntry> output)
        {
            try
            {
                using RegistryKey? key = root.OpenSubKey(subKeyPath, writable: false);
                if (key == null)
                {
                    return;
                }

                foreach (string valueName in key.GetValueNames())
                {
                    string rawVal = Convert.ToString(key.GetValue(valueName)) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(rawVal))
                    {
                        continue;
                    }

                    string resolved = ExtractExecutablePath(rawVal);
                    (string risk, string reason) = ScoreStartupEntry(rawVal, resolved);

                    output.Add(new StartupEntry
                    {
                        Name = string.IsNullOrWhiteSpace(valueName) ? "(Default)" : valueName,
                        Command = rawVal,
                        ResolvedPath = resolved,
                        Source = label,
                        IsRegistryCurrentUser = isCurrentUser,
                        IsEnabled = isEnabled,
                        RiskScore = risk,
                        RiskReason = reason
                    });
                }
            }
            catch
            {
                // Registry branch unavailable or access denied
            }
        }

        private static void ReadStartupFolder(string? folderPath, string label, List<StartupEntry> output)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return;
            }

            try
            {
                foreach (string file in Directory.GetFiles(folderPath))
                {
                    string fileName = Path.GetFileName(file);
                    if (string.Equals(fileName, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    (string risk, string reason) = ScoreStartupEntry(file, file);
                    output.Add(new StartupEntry
                    {
                        Name = fileName,
                        Command = file,
                        ResolvedPath = file,
                        Source = label,
                        IsRegistryCurrentUser = false,
                        IsEnabled = true,
                        RiskScore = risk,
                        RiskReason = reason
                    });
                }
            }
            catch
            {
                // Ignore folder access errors
            }
        }

        public static string ExtractExecutablePath(string command)
        {
            string trimmed = Environment.ExpandEnvironmentVariables(command.Trim());
            if (trimmed.StartsWith("\"", StringComparison.Ordinal))
            {
                int closing = trimmed.IndexOf('"', 1);
                if (closing > 1)
                {
                    return trimmed.Substring(1, closing - 1);
                }
            }

            int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
            {
                return trimmed.Substring(0, exeIdx + 4);
            }

            int spaceIdx = trimmed.IndexOf(' ');
            return spaceIdx > 0 ? trimmed.Substring(0, spaceIdx) : trimmed;
        }

        private static (string Risk, string Reason) ScoreStartupEntry(string rawCommand, string resolvedPath)
        {
            string tempDir = Path.GetTempPath();
            if (!string.IsNullOrWhiteSpace(resolvedPath) &&
                resolvedPath.StartsWith(tempDir, StringComparison.OrdinalIgnoreCase))
            {
                return ("High", "Startup command launches from temporary directory");
            }

            string lowerCmd = rawCommand.ToLowerInvariant();
            if (lowerCmd.Contains("wscript", StringComparison.Ordinal) ||
                lowerCmd.Contains("cscript", StringComparison.Ordinal) ||
                lowerCmd.Contains("mshta", StringComparison.Ordinal))
            {
                return ("High", "Uses Windows script host / HTA launcher at logon");
            }

            if (!string.IsNullOrWhiteSpace(resolvedPath) &&
                Path.IsPathRooted(resolvedPath) &&
                !File.Exists(resolvedPath))
            {
                return ("Medium", "Target executable file is missing on disk");
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrWhiteSpace(appData) &&
                resolvedPath.StartsWith(appData, StringComparison.OrdinalIgnoreCase))
            {
                return ("Medium", "Runs from Roaming AppData directory");
            }

            return ("Low", "Standard startup location");
        }

        public string BackupStartupEntriesToFile()
        {
            List<StartupEntry> entries = GetStartupEntries();
            string filePath = Path.Combine(
                _store.BackupsDirectory,
                $"startup_backup_{DateTime.Now:yyyyMMdd_HHmmss}.json");

            string json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
            return filePath;
        }

        public bool ToggleCurrentUserStartupEntry(StartupEntry entry, out string? errorMessage)
        {
            errorMessage = null;
            if (!entry.IsRegistryCurrentUser)
            {
                errorMessage = "Only Current User (HKCU) registry Run entries can be toggled without administrator elevation.";
                return false;
            }

            try
            {
                BackupStartupEntriesToFile();

                if (entry.IsEnabled)
                {
                    using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(HkcuRunPath, writable: true);
                    if (runKey == null || runKey.GetValue(entry.Name) == null)
                    {
                        errorMessage = "Could not locate entry in HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run.";
                        return false;
                    }

                    using RegistryKey backupKey = Registry.CurrentUser.CreateSubKey(DisabledBackupSubKey, writable: true);
                    backupKey.SetValue(entry.Name, entry.Command, RegistryValueKind.String);
                    runKey.DeleteValue(entry.Name, throwOnMissingValue: false);
                }
                else
                {
                    using RegistryKey? backupKey = Registry.CurrentUser.OpenSubKey(DisabledBackupSubKey, writable: true);
                    if (backupKey == null || backupKey.GetValue(entry.Name) == null)
                    {
                        errorMessage = "Disabled backup entry was not found.";
                        return false;
                    }

                    using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(HkcuRunPath, writable: true);
                    runKey.SetValue(entry.Name, entry.Command, RegistryValueKind.String);
                    backupKey.DeleteValue(entry.Name, throwOnMissingValue: false);
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
