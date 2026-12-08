using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class ProcessInspectorService
    {
        private readonly AppDataStore? _store;

        public ProcessInspectorService(AppDataStore? store = null)
        {
            _store = store;
        }

        public List<ProcessEntry> GetRunningProcesses()
        {
            var results = new List<ProcessEntry>();
            Process[] processes;

            try
            {
                processes = Process.GetProcesses();
            }
            catch
            {
                return results;
            }

            string tempDir = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string downloadsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");

            foreach (Process proc in processes)
            {
                try
                {
                    int pid = proc.Id;
                    string name = proc.ProcessName;
                    double memMb = 0.0;
                    int threads = 0;
                    string exePath = string.Empty;

                    try
                    {
                        memMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1);
                    }
                    catch
                    {
                        // Protected process
                    }

                    try
                    {
                        threads = proc.Threads.Count;
                    }
                    catch
                    {
                        // Protected process
                    }

                    try
                    {
                        exePath = proc.MainModule?.FileName ?? string.Empty;
                    }
                    catch
                    {
                        // Protected system or elevated process
                    }

                    (string risk, string note) = EvaluateProcessRisk(exePath, tempDir, downloadsDir, pid);

                    results.Add(new ProcessEntry
                    {
                        Pid = pid,
                        ProcessName = name,
                        MemoryMb = memMb,
                        ThreadCount = threads,
                        ExecutablePath = string.IsNullOrEmpty(exePath) ? "(Protected System Process)" : exePath,
                        RiskLevel = risk,
                        RiskNote = note
                    });
                }
                catch
                {
                    // Process exited during enumeration
                }
                finally
                {
                    proc.Dispose();
                }
            }

            results.Sort((a, b) => string.Compare(a.ProcessName, b.ProcessName, StringComparison.OrdinalIgnoreCase));
            return results;
        }

        private static (string Risk, string Note) EvaluateProcessRisk(string exePath, string tempDir, string downloadsDir, int pid)
        {
            if (pid <= 4 || string.IsNullOrEmpty(exePath))
            {
                return ("System", "Kernel or protected OS process");
            }

            if (exePath.StartsWith(tempDir, StringComparison.OrdinalIgnoreCase))
            {
                return ("Elevated", "Executing from temporary directory");
            }

            if (!string.IsNullOrEmpty(downloadsDir) &&
                exePath.StartsWith(downloadsDir, StringComparison.OrdinalIgnoreCase))
            {
                return ("Review", "Executing directly from Downloads folder");
            }

            if (OperatingSystem.IsMacOS())
            {
                if (exePath.StartsWith("/System/", StringComparison.Ordinal) ||
                    exePath.StartsWith("/usr/", StringComparison.Ordinal) ||
                    exePath.StartsWith("/Applications/", StringComparison.Ordinal) ||
                    exePath.StartsWith("/sbin/", StringComparison.Ordinal) ||
                    exePath.StartsWith("/bin/", StringComparison.Ordinal))
                {
                    return ("Normal", "Standard macOS application/system path");
                }
                return ("Normal", "User-space process path");
            }

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            if ((!string.IsNullOrEmpty(winDir) && exePath.StartsWith(winDir, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(progFiles) && exePath.StartsWith(progFiles, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(progFilesX86) && exePath.StartsWith(progFilesX86, StringComparison.OrdinalIgnoreCase)))
            {
                return ("Normal", "Standard installed binary path");
            }

            return ("Normal", "User-space application path");
        }

        public bool TryTerminateProcess(int pid, out string? errorMessage)
        {
            errorMessage = null;
            if (pid == Environment.ProcessId && (_store == null || _store.Settings.ProtectionTamper))
            {
                errorMessage = "Tamper Protection blocked terminating the active SentinelScan security process.";
                return false;
            }
            try
            {
                using Process proc = Process.GetProcessById(pid);
                proc.Kill();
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
