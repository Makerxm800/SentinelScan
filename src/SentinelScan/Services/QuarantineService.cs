using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SentinelScan.Models;

namespace SentinelScan.Services
{
    public sealed class QuarantineService
    {
        private static readonly byte[] VaultMagic = new byte[] { 0x53, 0x53, 0x51, 0x56, 0x01 }; // "SSQV\x01"
        private const byte VaultMaskKey = 0xA7;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly AppDataStore _store;
        private readonly string _manifestPath;
        private readonly List<QuarantineItem> _items;
        private readonly object _syncLock = new object();

        public event EventHandler? QuarantineChanged;

        public QuarantineService(AppDataStore store)
        {
            _store = store;
            _manifestPath = Path.Combine(_store.QuarantineDirectory, "manifest.json");
            _items = LoadManifest();
        }

        public int Count
        {
            get
            {
                lock (_syncLock)
                {
                    return _items.Count;
                }
            }
        }

        public List<QuarantineItem> GetItems()
        {
            lock (_syncLock)
            {
                return new List<QuarantineItem>(_items);
            }
        }

        private List<QuarantineItem> LoadManifest()
        {
            try
            {
                if (File.Exists(_manifestPath))
                {
                    string json = File.ReadAllText(_manifestPath);
                    List<QuarantineItem>? list = JsonSerializer.Deserialize<List<QuarantineItem>>(json, JsonOptions);
                    if (list != null)
                    {
                        return list;
                    }
                }
            }
            catch
            {
                // Ignore corrupted manifest
            }
            return new List<QuarantineItem>();
        }

        private void SaveManifest()
        {
            try
            {
                string json = JsonSerializer.Serialize(_items, JsonOptions);
                File.WriteAllText(_manifestPath, json);
            }
            catch
            {
                // Ignore transient write errors
            }
        }

        public QuarantineItem QuarantineFile(
            string filePath,
            string threatName,
            ThreatSeverity severity,
            out string? errorMessage)
        {
            errorMessage = null;
            var item = new QuarantineItem();

            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    errorMessage = "Source file no longer exists.";
                    return item;
                }

                string sha256 = DefinitionsService.ComputeFileSha256(info.FullName);
                string id = Guid.NewGuid().ToString("N");
                string vaultFileName = id + ".qvault";
                string vaultFullPath = Path.Combine(_store.QuarantineDirectory, vaultFileName);

                // Write reversible byte-armored container so isolated file cannot be accidentally executed
                using (var src = new FileStream(info.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var dst = new FileStream(vaultFullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    dst.Write(VaultMagic, 0, VaultMagic.Length);
                    byte[] buffer = new byte[65536];
                    int read;
                    long offset = 0;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        for (int i = 0; i < read; i++)
                        {
                            buffer[i] = (byte)(buffer[i] ^ VaultMaskKey ^ (byte)((offset + i) & 0xFF));
                        }
                        dst.Write(buffer, 0, read);
                        offset += read;
                    }
                    dst.Flush(true);
                }

                // Clear read-only attribute if present before removing original
                if ((info.Attributes & FileAttributes.ReadOnly) != 0)
                {
                    info.Attributes &= ~FileAttributes.ReadOnly;
                }
                File.Delete(info.FullName);

                item = new QuarantineItem
                {
                    Id = id,
                    OriginalPath = info.FullName,
                    FileName = info.Name,
                    VaultFileName = vaultFileName,
                    ThreatName = string.IsNullOrWhiteSpace(threatName) ? "Manual.Quarantine" : threatName,
                    Severity = severity,
                    FileSizeBytes = info.Length,
                    Sha256 = sha256,
                    QuarantinedAtLocal = DateTime.Now
                };

                lock (_syncLock)
                {
                    _items.Insert(0, item);
                    SaveManifest();
                }

                QuarantineChanged?.Invoke(this, EventArgs.Empty);
                return item;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return item;
            }
        }

        public bool RestoreItem(string id, string? customDestinationPath, out string? errorMessage)
        {
            errorMessage = null;
            QuarantineItem? target = null;

            lock (_syncLock)
            {
                foreach (QuarantineItem q in _items)
                {
                    if (string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        target = q;
                        break;
                    }
                }
            }

            if (target == null)
            {
                errorMessage = "Quarantine item not found.";
                return false;
            }

            string vaultPath = Path.Combine(_store.QuarantineDirectory, target.VaultFileName);
            if (!File.Exists(vaultPath))
            {
                errorMessage = "Vault container file is missing on disk.";
                return false;
            }

            string destination = string.IsNullOrWhiteSpace(customDestinationPath)
                ? target.OriginalPath
                : customDestinationPath;

            try
            {
                string? destDir = Path.GetDirectoryName(destination);
                if (!string.IsNullOrWhiteSpace(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                if (File.Exists(destination))
                {
                    string dir = destDir ?? _store.BaseDirectory;
                    string stem = Path.GetFileNameWithoutExtension(destination);
                    string ext = Path.GetExtension(destination);
                    destination = Path.Combine(dir, $"{stem}_restored_{DateTime.Now:yyyyMMdd_HHmmss}{ext}");
                }

                using (var src = new FileStream(vaultPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] header = new byte[VaultMagic.Length];
                    int hRead = src.Read(header, 0, header.Length);
                    bool hasHeader = hRead == VaultMagic.Length;
                    for (int i = 0; hasHeader && i < VaultMagic.Length; i++)
                    {
                        if (header[i] != VaultMagic[i])
                        {
                            hasHeader = false;
                        }
                    }

                    if (!hasHeader)
                    {
                        errorMessage = "Invalid quarantine vault header.";
                        return false;
                    }

                    using var dst = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    byte[] buffer = new byte[65536];
                    int read;
                    long offset = 0;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        for (int i = 0; i < read; i++)
                        {
                            buffer[i] = (byte)(buffer[i] ^ VaultMaskKey ^ (byte)((offset + i) & 0xFF));
                        }
                        dst.Write(buffer, 0, read);
                        offset += read;
                    }
                    dst.Flush(true);
                }

                // Verify SHA-256 matches original before removing vault copy
                string restoredSha = DefinitionsService.ComputeFileSha256(destination);
                if (!string.IsNullOrEmpty(target.Sha256) &&
                    !string.Equals(restoredSha, target.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(destination);
                    errorMessage = "SHA-256 verification failed during restore; vault copy preserved.";
                    return false;
                }

                File.Delete(vaultPath);

                lock (_syncLock)
                {
                    _items.RemoveAll(x => string.Equals(x.Id, target.Id, StringComparison.OrdinalIgnoreCase));
                    SaveManifest();
                }

                QuarantineChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public bool DeleteItemPermanently(string id, out string? errorMessage)
        {
            errorMessage = null;
            QuarantineItem? target = null;

            lock (_syncLock)
            {
                foreach (QuarantineItem q in _items)
                {
                    if (string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        target = q;
                        break;
                    }
                }
            }

            if (target == null)
            {
                errorMessage = "Quarantine record not found.";
                return false;
            }

            try
            {
                string vaultPath = Path.Combine(_store.QuarantineDirectory, target.VaultFileName);
                if (File.Exists(vaultPath))
                {
                    File.Delete(vaultPath);
                }

                lock (_syncLock)
                {
                    _items.RemoveAll(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                    SaveManifest();
                }

                QuarantineChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public (int ValidCount, int MissingCount) VerifyVaultIntegrity()
        {
            int valid = 0;
            int missing = 0;

            List<QuarantineItem> snapshot = GetItems();
            foreach (QuarantineItem item in snapshot)
            {
                string vaultPath = Path.Combine(_store.QuarantineDirectory, item.VaultFileName);
                if (File.Exists(vaultPath))
                {
                    valid++;
                }
                else
                {
                    missing++;
                }
            }

            return (valid, missing);
        }
    }
}
