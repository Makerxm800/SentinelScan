using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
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

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _quickBtn;
        private readonly ActionButton _deepBtn;
        private readonly ActionButton _folderBtn;
        private readonly ActionButton _fileBtn;
        private readonly ActionButton _stopBtn;

        private readonly Border _progressCard;
        private readonly TextBlock _scanStateText;
        private readonly TextBlock _currentFileText;
        private readonly ProgressBar _progressBar;

        private readonly ModernTableWidget _findingsTable;

        private readonly ActionButton _quarantineBtn;
        private readonly ActionButton _trustBtn;
        private readonly ActionButton _revealBtn;
        private readonly ActionButton _exportBtn;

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

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Heuristic Scanner",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Inspect files offline using PE & Mach-O header verification, Shannon byte entropy, filename spoofing checks, and SHA-256 hashes.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _quickBtn = new ActionButton("Quick Scan", SvgIcons.Startup, ActionButtonStyle.PrimaryBlue, 148, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _quickBtn.Clicked += (_, _) => StartModeScan(ScanModeType.Quick);

            _deepBtn = new ActionButton("Deep Scan", SvgIcons.Microscope, ActionButtonStyle.SecondaryPurple, 148, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _deepBtn.Clicked += (_, _) => StartModeScan(ScanModeType.Deep);

            _folderBtn = new ActionButton("Scan Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 152, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _folderBtn.Clicked += async (_, _) => await PromptFolderScanAsync();

            _fileBtn = new ActionButton("Scan File...", SvgIcons.Scan, ActionButtonStyle.Surface, 138, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _fileBtn.Clicked += async (_, _) => await PromptFileScanAsync();

            _stopBtn = new ActionButton("Stop Scan", null, ActionButtonStyle.Danger, 122, 38) { Margin = new Thickness(0, 0, 10, 8), IsActionEnabled = false };
            _stopBtn.Clicked += (_, _) => _cts?.Cancel();

            toolbar.Children.Add(_quickBtn);
            toolbar.Children.Add(_deepBtn);
            toolbar.Children.Add(_folderBtn);
            toolbar.Children.Add(_fileBtn);
            toolbar.Children.Add(_stopBtn);
            Grid.SetRow(toolbar, 1);

            var progressStack = new StackPanel { Spacing = 7 };
            _scanStateText = new TextBlock
            {
                Text = "Idle — Choose a scan mode above to begin inspection.",
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold
            };
            _currentFileText = new TextBlock
            {
                Text = "No active target.",
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _progressBar = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                CornerRadius = new CornerRadius(4)
            };
            progressStack.Children.Add(_scanStateText);
            progressStack.Children.Add(_currentFileText);
            progressStack.Children.Add(_progressBar);

            _progressCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 14),
                Margin = new Thickness(0, 0, 0, 14),
                Child = progressStack
            };
            Grid.SetRow(_progressCard, 2);

            _findingsTable = new ModernTableWidget(
                new TableColumnSpec("Severity", new GridLength(110)),
                new TableColumnSpec("Detection Rule", new GridLength(1.4, GridUnitType.Star)),
                new TableColumnSpec("File Path", new GridLength(2.4, GridUnitType.Star)),
                new TableColumnSpec("Entropy", new GridLength(82)),
                new TableColumnSpec("Reason", new GridLength(1.8, GridUnitType.Star)));
            _findingsTable.Margin = new Thickness(0, 0, 0, 14);
            Grid.SetRow(_findingsTable, 3);

            var bottomActions = new WrapPanel { Orientation = Orientation.Horizontal };
            _quarantineBtn = new ActionButton("Quarantine Selected", SvgIcons.Quarantine, ActionButtonStyle.PrimaryBlue, 188, 38) { Margin = new Thickness(0, 0, 10, 6) };
            _quarantineBtn.Clicked += async (_, _) => await QuarantineSelectedAsync();

            _trustBtn = new ActionButton("Trust SHA-256", null, ActionButtonStyle.Surface, 142, 38) { Margin = new Thickness(0, 0, 10, 6) };
            _trustBtn.Clicked += async (_, _) => await TrustSelectedAsync();

            _revealBtn = new ActionButton("Reveal File", SvgIcons.Folder, ActionButtonStyle.Surface, 138, 38) { Margin = new Thickness(0, 0, 10, 6) };
            _revealBtn.Clicked += (_, _) => RevealSelected();

            _exportBtn = new ActionButton("Export Report", null, ActionButtonStyle.Surface, 142, 38) { Margin = new Thickness(0, 0, 10, 6) };
            _exportBtn.Clicked += async (_, _) => await ExportReportAsync();

            bottomActions.Children.Add(_quarantineBtn);
            bottomActions.Children.Add(_trustBtn);
            bottomActions.Children.Add(_revealBtn);
            bottomActions.Children.Add(_exportBtn);
            Grid.SetRow(bottomActions, 4);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_progressCard);
            rootGrid.Children.Add(_findingsTable);
            rootGrid.Children.Add(bottomActions);

            Content = rootGrid;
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

        private async System.Threading.Tasks.Task PromptFolderScanAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFolder> folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select folder or drive to scan",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                string? path = folders[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    StartCustomScan(path);
                }
            }
        }

        private async System.Threading.Tasks.Task PromptFileScanAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select file to inspect heuristically",
                AllowMultiple = false
            });

            if (files.Count > 0)
            {
                string? path = files[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    StartCustomScan(path);
                }
            }
        }

        private async void ExecuteScan(ScanModeType mode, IEnumerable<string> targets)
        {
            if (_isScanning) return;

            _isScanning = true;
            _cts = new CancellationTokenSource();
            _currentFindings.Clear();
            _findingsTable.ClearRows();

            SetScanningButtons(true);
            _progressBar.IsIndeterminate = true;
            StatusMessageChanged?.Invoke(this, $"Scanning ({mode})...");

            var progress = new Progress<ScanProgress>(p =>
            {
                _scanStateText.Text = $"Scanning...  {p.FilesScanned:N0} files inspected  ·  {p.FindingsCount} finding(s)  ·  {p.ElapsedSeconds:F1}s";
                _currentFileText.Text = p.CurrentFile;

                if (p.LatestFinding != null)
                {
                    _currentFindings.Add(p.LatestFinding);
                    AddFindingToTable(p.LatestFinding);
                }

                LiveStatsUpdated?.Invoke(this, (p.FilesScanned, p.FindingsCount, p.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"Scanning: {p.FilesScanned:N0} files ({p.FindingsCount} findings)");
            });

            try
            {
                ScanSummary summary = await _scanner.RunScanAsync(mode, targets, progress, _cts.Token);

                if (_currentFindings.Count < summary.Findings.Count)
                {
                    _currentFindings.Clear();
                    _findingsTable.ClearRows();
                    foreach (ScanFinding f in summary.Findings)
                    {
                        _currentFindings.Add(f);
                        AddFindingToTable(f);
                    }
                }

                string label = summary.WasCancelled ? "Scan stopped" : "Scan complete";
                _scanStateText.Text = $"{label} — {summary.FilesScanned:N0} files scanned in {summary.Duration.TotalSeconds:F1}s · {summary.Findings.Count} finding(s) ({summary.CriticalCount} critical).";
                _currentFileText.Text = summary.Findings.Count == 0
                    ? "Clean — no heuristic anomalies or blocklisted hashes detected."
                    : "Select a flagged finding below to quarantine or verify.";

                LiveStatsUpdated?.Invoke(this, (summary.FilesScanned, summary.Findings.Count, summary.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"{label}: {summary.FilesScanned:N0} files, {summary.Findings.Count} finding(s).");
            }
            catch (OperationCanceledException)
            {
                _scanStateText.Text = "Scan cancelled by user.";
                StatusMessageChanged?.Invoke(this, "Scan cancelled.");
            }
            catch (Exception ex)
            {
                _scanStateText.Text = $"Scan error: {ex.Message}";
                StatusMessageChanged?.Invoke(this, "Ready.");
            }
            finally
            {
                _progressBar.IsIndeterminate = false;
                _progressBar.Value = 100;
                SetScanningButtons(false);
                _cts?.Dispose();
                _cts = null;
                _isScanning = false;
            }
        }

        private void SetScanningButtons(bool scanning)
        {
            _quickBtn.IsActionEnabled = !scanning;
            _deepBtn.IsActionEnabled = !scanning;
            _folderBtn.IsActionEnabled = !scanning;
            _fileBtn.IsActionEnabled = !scanning;
            _stopBtn.IsActionEnabled = scanning;
        }

        private void AddFindingToTable(ScanFinding f)
        {
            ThemePalette p = ThemeManager.Current;
            Color badgeColor = f.Severity switch
            {
                ThreatSeverity.Critical => p.Danger,
                ThreatSeverity.High => Color.FromRgb(255, 114, 76),
                ThreatSeverity.Medium => p.Warning,
                _ => p.Accent
            };

            _findingsTable.AddRow(
                f,
                new[]
                {
                    f.Severity.ToString().ToUpperInvariant(),
                    f.Quarantined ? f.RuleName + " [Quarantined]" : f.RuleName,
                    f.FilePath,
                    f.Entropy > 0 ? f.Entropy.ToString("F2") : "—",
                    f.Reason
                },
                badgeColor);
        }

        private void RebuildFindingsTable()
        {
            _findingsTable.ClearRows();
            foreach (ScanFinding f in _currentFindings)
            {
                AddFindingToTable(f);
            }
        }

        private async System.Threading.Tasks.Task QuarantineSelectedAsync()
        {
            if (_findingsTable.SelectedTag is not ScanFinding f)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a finding in the table first.");
                return;
            }

            if (f.Quarantined)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "This file is already isolated in Quarantine.");
                return;
            }

            _quarantine.QuarantineFile(f.FilePath, f.RuleName, f.Severity, out string? err);
            if (!string.IsNullOrEmpty(err))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Quarantine Failed", err);
                return;
            }

            f.Quarantined = true;
            RebuildFindingsTable();
            StatusMessageChanged?.Invoke(this, $"Quarantined '{f.FileName}'.");
        }

        private async System.Threading.Tasks.Task TrustSelectedAsync()
        {
            if (_findingsTable.SelectedTag is not ScanFinding f || string.IsNullOrEmpty(f.Sha256))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a finding with a computed SHA-256 hash.");
                return;
            }

            if (_definitions.AddAllowlistHash(f.Sha256))
            {
                _currentFindings.Remove(f);
                RebuildFindingsTable();
                StatusMessageChanged?.Invoke(this, $"Added SHA-256 {f.Sha256.Substring(0, 12)}... to local allowlist.");
            }
        }

        private void RevealSelected()
        {
            if (_findingsTable.SelectedTag is ScanFinding f)
            {
                PlatformShellHelper.RevealFile(f.FilePath);
            }
        }

        private async System.Threading.Tasks.Task ExportReportAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IStorageFile? saveFile = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export Scan Report",
                SuggestedFileName = $"SentinelScan_Report_{DateTime.Now:yyyyMMdd_HHmmss}.json",
                DefaultExtension = "json",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("JSON Report") { Patterns = new[] { "*.json" } },
                    new FilePickerFileType("Text Report") { Patterns = new[] { "*.txt" } }
                }
            });

            string? outPath = saveFile?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(outPath)) return;

            try
            {
                if (outPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"SentinelScan v{UpdateCheckerService.CurrentVersionString} — Heuristic Scan Report");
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
                    await File.WriteAllTextAsync(outPath, sb.ToString());
                }
                else
                {
                    string json = JsonSerializer.Serialize(_currentFindings, new JsonSerializerOptions { WriteIndented = true });
                    await File.WriteAllTextAsync(outPath, json);
                }

                StatusMessageChanged?.Invoke(this, $"Exported report to {Path.GetFileName(outPath)}.");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Export Error", ex.Message);
            }
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;

            _progressCard.Background = p.SurfaceBrush;
            _progressCard.BorderBrush = p.BorderBrush;
            _scanStateText.Foreground = p.TextPrimaryBrush;
            _currentFileText.Foreground = p.TextMutedBrush;
            _progressBar.Foreground = p.AccentBrush;

            _quickBtn.RefreshColors();
            _deepBtn.RefreshColors();
            _folderBtn.RefreshColors();
            _fileBtn.RefreshColors();
            _stopBtn.RefreshColors();

            _findingsTable.ApplyTheme(p);

            _quarantineBtn.RefreshColors();
            _trustBtn.RefreshColors();
            _revealBtn.RefreshColors();
            _exportBtn.RefreshColors();
        }
    }
}
