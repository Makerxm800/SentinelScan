using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class ScanView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly HeuristicScannerService _scanner;
        private readonly QuarantineService _quarantine;
        private readonly DefinitionsService _definitions;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly ModernButton _quickBtn;
        private readonly ModernButton _deepBtn;
        private readonly ModernButton _folderBtn;
        private readonly ModernButton _fileBtn;
        private readonly ModernButton _stopBtn;

        private readonly Panel _statusCard;
        private readonly Label _scanStateLabel;
        private readonly Label _currentFileLabel;
        private readonly ProgressBar _progressBar;

        private readonly DataGridView _findingsGrid;

        private readonly ModernButton _quarantineBtn;
        private readonly ModernButton _allowlistBtn;
        private readonly ModernButton _openFolderBtn;
        private readonly ModernButton _exportBtn;

        private readonly List<ScanFinding> _currentFindings = new List<ScanFinding>();
        private CancellationTokenSource? _cts;
        private bool _isScanning;

        public event EventHandler<string>? StatusMessageChanged;
        public event EventHandler<(int Scanned, int Findings, int Critical)>? LiveStatsUpdated;

        public ScanView(
            AppDataStore store,
            HeuristicScannerService scanner,
            QuarantineService quarantine,
            DefinitionsService definitions)
        {
            _store = store;
            _scanner = scanner;
            _quarantine = quarantine;
            _definitions = definitions;

            _titleLabel = new Label
            {
                Text = "Heuristic Scanner",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Inspect files offline using PE header verification, Shannon byte entropy, filename spoofing checks, and SHA-256 signatures.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _quickBtn = new ModernButton
            {
                Text = "Quick Scan",
                Icon = UiIcon.Lightning,
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 96),
                Size = new Size(146, 38)
            };
            _quickBtn.Click += (_, _) => StartModeScan(ScanModeType.Quick);

            _deepBtn = new ModernButton
            {
                Text = "Deep Scan",
                Icon = UiIcon.Microscope,
                Variant = ButtonVariant.SecondaryPurple,
                Location = new Point(184, 96),
                Size = new Size(146, 38)
            };
            _deepBtn.Click += (_, _) => StartModeScan(ScanModeType.Deep);

            _folderBtn = new ModernButton
            {
                Text = "Scan Folder...",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(340, 96),
                Size = new Size(146, 38)
            };
            _folderBtn.Click += (_, _) => PromptScanFolder();

            _fileBtn = new ModernButton
            {
                Text = "Scan File...",
                Icon = UiIcon.Scan,
                Variant = ButtonVariant.Surface,
                Location = new Point(496, 96),
                Size = new Size(134, 38)
            };
            _fileBtn.Click += (_, _) => PromptScanSingleFile();

            _stopBtn = new ModernButton
            {
                Text = "Stop Scan",
                Variant = ButtonVariant.Danger,
                Location = new Point(640, 96),
                Size = new Size(120, 38),
                Enabled = false
            };
            _stopBtn.Click += (_, _) => _cts?.Cancel();

            _statusCard = new Panel
            {
                Location = new Point(28, 148),
                Size = new Size(940, 88),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(16, 12, 16, 12)
            };

            _scanStateLabel = new Label
            {
                Text = "Idle — Choose a scan mode above to begin inspection.",
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 12)
            };

            _currentFileLabel = new Label
            {
                Text = "No active target.",
                Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
                AutoEllipsis = true,
                Location = new Point(16, 36),
                Size = new Size(900, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(16, 60),
                Size = new Size(908, 14),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Style = ProgressBarStyle.Blocks
            };

            _statusCard.Controls.Add(_scanStateLabel);
            _statusCard.Controls.Add(_currentFileLabel);
            _statusCard.Controls.Add(_progressBar);

            _findingsGrid = StyledGridHelper.CreateThemedGrid();
            _findingsGrid.Location = new Point(28, 250);
            _findingsGrid.Size = new Size(940, 340);
            _findingsGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _findingsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Severity", FillWeight = 11 });
            _findingsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Detection Rule", FillWeight = 22 });
            _findingsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "File Path", FillWeight = 38 });
            _findingsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Entropy", FillWeight = 9 });
            _findingsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Reason", FillWeight = 28 });

            _quarantineBtn = new ModernButton
            {
                Text = "Quarantine Selected",
                Icon = UiIcon.Quarantine,
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 604),
                Size = new Size(182, 38),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _quarantineBtn.Click += (_, _) => QuarantineSelectedFinding();

            _allowlistBtn = new ModernButton
            {
                Text = "Trust SHA-256",
                Variant = ButtonVariant.Surface,
                Location = new Point(220, 604),
                Size = new Size(140, 38),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _allowlistBtn.Click += (_, _) => TrustSelectedFinding();

            _openFolderBtn = new ModernButton
            {
                Text = "Reveal in Explorer",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(370, 604),
                Size = new Size(156, 38),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _openFolderBtn.Click += (_, _) => RevealSelectedFinding();

            _exportBtn = new ModernButton
            {
                Text = "Export Report",
                Variant = ButtonVariant.Surface,
                Location = new Point(536, 604),
                Size = new Size(140, 38),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _exportBtn.Click += (_, _) => ExportReport();

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_quickBtn);
            Controls.Add(_deepBtn);
            Controls.Add(_folderBtn);
            Controls.Add(_fileBtn);
            Controls.Add(_stopBtn);
            Controls.Add(_statusCard);
            Controls.Add(_findingsGrid);
            Controls.Add(_quarantineBtn);
            Controls.Add(_allowlistBtn);
            Controls.Add(_openFolderBtn);
            Controls.Add(_exportBtn);

            ApplyTheme(ThemeManager.Current);
        }

        public void StartModeScan(ScanModeType mode)
        {
            if (_isScanning)
            {
                return;
            }

            List<string> targets = mode == ScanModeType.Deep
                ? _scanner.GetDeepScanTargets()
                : _scanner.GetQuickScanTargets();

            ExecuteScan(mode, targets);
        }

        public void StartCustomScan(string targetPath)
        {
            if (_isScanning || string.IsNullOrWhiteSpace(targetPath))
            {
                return;
            }

            ScanModeType mode = File.Exists(targetPath) ? ScanModeType.SingleFile : ScanModeType.Custom;
            ExecuteScan(mode, new[] { targetPath });
        }

        private void PromptScanFolder()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Choose a folder or drive to scan",
                UseDescriptionForTitle = true
            };
            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
            {
                StartCustomScan(dlg.SelectedPath);
            }
        }

        private void PromptScanSingleFile()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select a file to inspect heuristically",
                Filter = "All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.FileName))
            {
                StartCustomScan(dlg.FileName);
            }
        }

        private async void ExecuteScan(ScanModeType mode, IEnumerable<string> targets)
        {
            if (_isScanning)
            {
                return;
            }

            _isScanning = true;
            _cts = new CancellationTokenSource();
            _currentFindings.Clear();
            _findingsGrid.Rows.Clear();

            SetControlsScanningState(true);
            _progressBar.Style = ProgressBarStyle.Marquee;
            _progressBar.MarqueeAnimationSpeed = 25;

            StatusMessageChanged?.Invoke(this, $"Scanning ({mode})...");

            var progress = new Progress<ScanProgress>(p =>
            {
                _scanStateLabel.Text = $"Scanning...  {p.FilesScanned:N0} files inspected  ·  {p.FindingsCount} finding(s)  ·  {p.ElapsedSeconds:F1}s";
                _currentFileLabel.Text = p.CurrentFile;

                if (p.LatestFinding != null)
                {
                    _currentFindings.Add(p.LatestFinding);
                    AddFindingRow(p.LatestFinding);
                }

                LiveStatsUpdated?.Invoke(this, (p.FilesScanned, p.FindingsCount, p.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"Scanning: {p.FilesScanned:N0} files ({p.FindingsCount} findings)");
            });

            try
            {
                ScanSummary summary = await _scanner.RunScanAsync(mode, targets, progress, _cts.Token);

                // Ensure any findings not yet rendered are displayed
                if (_findingsGrid.Rows.Count < summary.Findings.Count)
                {
                    _currentFindings.Clear();
                    _findingsGrid.Rows.Clear();
                    foreach (ScanFinding f in summary.Findings)
                    {
                        _currentFindings.Add(f);
                        AddFindingRow(f);
                    }
                }

                string statePrefix = summary.WasCancelled ? "Scan stopped" : "Scan complete";
                _scanStateLabel.Text = $"{statePrefix} — {summary.FilesScanned:N0} files scanned in {summary.Duration.TotalSeconds:F1}s · {summary.Findings.Count} finding(s) ({summary.CriticalCount} critical).";
                _currentFileLabel.Text = summary.Findings.Count == 0
                    ? "Clean — no heuristic anomalies or blocklisted hashes detected."
                    : "Review flagged items below to quarantine or verify.";

                LiveStatsUpdated?.Invoke(this, (summary.FilesScanned, summary.Findings.Count, summary.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"{statePrefix}: {summary.FilesScanned:N0} files, {summary.Findings.Count} finding(s).");
            }
            catch (OperationCanceledException)
            {
                _scanStateLabel.Text = "Scan cancelled by user.";
                StatusMessageChanged?.Invoke(this, "Scan cancelled.");
            }
            catch (Exception ex)
            {
                _scanStateLabel.Text = $"Scan encountered an error: {ex.Message}";
                StatusMessageChanged?.Invoke(this, "Ready.");
            }
            finally
            {
                _progressBar.Style = ProgressBarStyle.Blocks;
                _progressBar.Value = 100;
                SetControlsScanningState(false);
                _cts?.Dispose();
                _cts = null;
                _isScanning = false;
            }
        }

        private void SetControlsScanningState(bool scanning)
        {
            _quickBtn.Enabled = !scanning;
            _deepBtn.Enabled = !scanning;
            _folderBtn.Enabled = !scanning;
            _fileBtn.Enabled = !scanning;
            _stopBtn.Enabled = scanning;
        }

        private void AddFindingRow(ScanFinding f)
        {
            int idx = _findingsGrid.Rows.Add(
                f.Severity.ToString().ToUpperInvariant(),
                f.RuleName,
                f.FilePath,
                f.Entropy > 0 ? f.Entropy.ToString("F2") : "—",
                f.Reason);

            DataGridViewRow row = _findingsGrid.Rows[idx];
            row.Tag = f;
            Color sevColor = f.Severity switch
            {
                ThreatSeverity.Critical => ThemeManager.Current.Danger,
                ThreatSeverity.High => Color.FromArgb(255, 112, 82),
                ThreatSeverity.Medium => ThemeManager.Current.Warning,
                _ => ThemeManager.Current.TextSecondary
            };
            row.Cells[0].Style.ForeColor = sevColor;
            row.Cells[0].Style.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
        }

        private ScanFinding? GetSelectedFinding()
        {
            if (_findingsGrid.SelectedRows.Count == 0)
            {
                return null;
            }
            return _findingsGrid.SelectedRows[0].Tag as ScanFinding;
        }

        private void QuarantineSelectedFinding()
        {
            ScanFinding? finding = GetSelectedFinding();
            if (finding == null)
            {
                MessageBox.Show(this, "Select a finding in the table first.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (finding.Quarantined)
            {
                MessageBox.Show(this, "This file has already been moved to Quarantine.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _quarantine.QuarantineFile(finding.FilePath, finding.RuleName, finding.Severity, out string? error);
            if (!string.IsNullOrEmpty(error))
            {
                MessageBox.Show(this, $"Unable to quarantine file:\n{error}", "Quarantine Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            finding.Quarantined = true;
            _findingsGrid.SelectedRows[0].Cells[1].Value = finding.RuleName + " [Quarantined]";
            StatusMessageChanged?.Invoke(this, $"Quarantined '{finding.FileName}'.");
        }

        private void TrustSelectedFinding()
        {
            ScanFinding? finding = GetSelectedFinding();
            if (finding == null || string.IsNullOrEmpty(finding.Sha256))
            {
                MessageBox.Show(this, "Select a finding with a computed SHA-256 hash.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_definitions.AddAllowlistHash(finding.Sha256))
            {
                _findingsGrid.Rows.Remove(_findingsGrid.SelectedRows[0]);
                _currentFindings.Remove(finding);
                StatusMessageChanged?.Invoke(this, $"Added SHA-256 {finding.Sha256.Substring(0, 12)}... to local allowlist.");
            }
        }

        private void RevealSelectedFinding()
        {
            ScanFinding? finding = GetSelectedFinding();
            if (finding == null)
            {
                return;
            }

            string? dir = Path.GetDirectoryName(finding.FilePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = File.Exists(finding.FilePath) ? $"/select,\"{finding.FilePath}\"" : $"\"{dir}\"",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // Ignore explorer launch failure
                }
            }
        }

        private void ExportReport()
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Export Scan Report",
                InitialDirectory = _store.ReportsDirectory,
                Filter = "JSON Report (*.json)|*.json|Text Summary (*.txt)|*.txt",
                FileName = $"SentinelScan_Report_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                if (sfd.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("SentinelScan v6.1.0 — Heuristic Scan Report");
                    sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"Total Findings: {_currentFindings.Count}");
                    sb.AppendLine(new string('-', 72));
                    foreach (ScanFinding f in _currentFindings)
                    {
                        sb.AppendLine($"[{f.Severity}] {f.RuleName}");
                        sb.AppendLine($"  Path:    {f.FilePath}");
                        sb.AppendLine($"  SHA-256: {f.Sha256}");
                        sb.AppendLine($"  Reason:  {f.Reason}");
                        sb.AppendLine();
                    }
                    File.WriteAllText(sfd.FileName, sb.ToString());
                }
                else
                {
                    string json = JsonSerializer.Serialize(_currentFindings, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(sfd.FileName, json);
                }

                StatusMessageChanged?.Invoke(this, $"Exported report to {Path.GetFileName(sfd.FileName)}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to export report: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;

            _statusCard.BackColor = palette.Surface;
            _scanStateLabel.ForeColor = palette.TextPrimary;
            _currentFileLabel.ForeColor = palette.TextMuted;

            StyledGridHelper.ApplyTheme(_findingsGrid, palette);
            Invalidate(true);
        }
    }
}
