using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace SentinelScan.Services
{
    public enum ShredPassMode
    {
        OnePassZero = 1,
        ThreePassStandard = 3,
        SevenPassThorough = 7
    }

    public sealed class ShredderService
    {
        public static bool IsSafeUserTarget(string filePath, out string reason)
        {
            reason = string.Empty;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                reason = "No file path specified.";
                return false;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(filePath);
            }
            catch
            {
                reason = "Invalid file path.";
                return false;
            }

            if (!File.Exists(fullPath))
            {
                reason = "File does not exist.";
                return false;
            }

            if (OperatingSystem.IsMacOS())
            {
                if (fullPath.StartsWith("/System/", StringComparison.Ordinal) ||
                    fullPath.StartsWith("/Library/", StringComparison.Ordinal) ||
                    fullPath.StartsWith("/Applications/", StringComparison.Ordinal) ||
                    fullPath.StartsWith("/usr/", StringComparison.Ordinal) ||
                    fullPath.StartsWith("/bin/", StringComparison.Ordinal) ||
                    fullPath.StartsWith("/sbin/", StringComparison.Ordinal))
                {
                    reason = "Shredding macOS system or /Applications binaries is blocked for OS safety.";
                    return false;
                }
                return true;
            }

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            if ((!string.IsNullOrEmpty(winDir) && fullPath.StartsWith(winDir, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(progFiles) && fullPath.StartsWith(progFiles, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(progFilesX86) && fullPath.StartsWith(progFilesX86, StringComparison.OrdinalIgnoreCase)))
            {
                reason = "Shredding system or Program Files binaries is blocked for OS safety.";
                return false;
            }

            return true;
        }

        public Task<(bool Success, string Message)> ShredFileAsync(
            string filePath,
            ShredPassMode mode,
            IProgress<int>? percentProgress,
            CancellationToken cancellationToken)
        {
            return Task.Run(() =>
            {
                if (!IsSafeUserTarget(filePath, out string blockReason))
                {
                    return (false, blockReason);
                }

                try
                {
                    var info = new FileInfo(filePath);
                    if ((info.Attributes & FileAttributes.ReadOnly) != 0)
                    {
                        info.Attributes &= ~FileAttributes.ReadOnly;
                    }

                    long length = info.Length;
                    int passes = (int)mode;
                    byte[] buffer = new byte[65536];

                    using (var fs = new FileStream(info.FullName, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        for (int pass = 0; pass < passes; pass++)
                        {
                            if (cancellationToken.IsCancellationRequested)
                            {
                                return (false, "Shredding cancelled.");
                            }

                            fs.Seek(0, SeekOrigin.Begin);
                            long written = 0;
                            bool useRandom = (passes > 1) && (pass % 2 == 0) && (pass != passes - 1);
                            byte fixedByte = (pass == passes - 1) ? (byte)0x00 : (byte)0xFF;

                            while (written < length)
                            {
                                if (cancellationToken.IsCancellationRequested)
                                {
                                    return (false, "Shredding cancelled.");
                                }

                                int chunk = (int)Math.Min(buffer.Length, length - written);
                                if (useRandom)
                                {
                                    RandomNumberGenerator.Fill(buffer.AsSpan(0, chunk));
                                }
                                else
                                {
                                    buffer.AsSpan(0, chunk).Fill(fixedByte);
                                }

                                fs.Write(buffer, 0, chunk);
                                written += chunk;

                                if (length > 0 && percentProgress != null)
                                {
                                    double totalDone = (pass * (double)length) + written;
                                    double totalWork = passes * (double)length;
                                    percentProgress.Report((int)Math.Clamp(Math.Round((totalDone / totalWork) * 100.0), 0, 99));
                                }
                            }

                            fs.Flush(true);
                        }

                        fs.SetLength(0);
                        fs.Flush(true);
                    }

                    // Obfuscate filename prior to final unlink
                    string dir = info.DirectoryName ?? Path.GetTempPath();
                    string randomName = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
                    File.Move(info.FullName, randomName);
                    File.Delete(randomName);

                    percentProgress?.Report(100);
                    return (true, $"Successfully shredded '{info.Name}' ({passes} pass{(passes == 1 ? "" : "es")}).");
                }
                catch (Exception ex)
                {
                    return (false, $"Shred failed: {ex.Message}");
                }
            }, cancellationToken);
        }
    }
}
