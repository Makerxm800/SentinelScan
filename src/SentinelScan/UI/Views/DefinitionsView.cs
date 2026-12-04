using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
    public sealed class DefinitionsView : ThemedViewBase
    {
        private readonly DefinitionsService _definitions;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _enableAllBtn;
        private readonly ActionButton _hashCalcBtn;
        private readonly ActionButton _importBtn;
        private readonly ActionButton _exportBtn;

        private readonly ModernTableWidget _rulesTable;

        private readonly TextBlock _customHeader;
        private readonly TextBox _sha256Box;
        private readonly TextBox _labelBox;
        private readonly ActionButton _addHashBtn;
        private readonly ActionButton _removeHashBtn;

        private readonly ModernTableWidget _hashesTable;

        public event EventHandler<string>? StatusMessageChanged;

        public DefinitionsView(DefinitionsService definitions)
        {
            _definitions = definitions;

            var rootGrid = new Grid
            {
                Margin = new Thickness(28, 20, 28, 20),
                RowDefinitions = new RowDefinitions("Auto,Auto,1.3*,Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 12) };
            _titleBlock = new TextBlock
            {
                Text = "Heuristic Protection Rules & SHA-256 Signatures",
                FontSize = 25,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Toggle individual offline detection modules directly with the switches on the right, or add custom SHA-256 threat signatures.",
                FontSize = 12.5
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            _enableAllBtn = new ActionButton("Enable All Built-in Rules", SvgIcons.ShieldCheck, ActionButtonStyle.PrimaryBlue, 198, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _enableAllBtn.Clicked += (_, _) =>
            {
                foreach (DetectionRule rule in _definitions.Database.BuiltInRules)
                {
                    _definitions.SetRuleEnabled(rule.Id, true);
                }
                RefreshTables();
                StatusMessageChanged?.Invoke(this, "All built-in protection rules enabled.");
            };

            _hashCalcBtn = new ActionButton("Inspect File SHA-256 & Entropy...", SvgIcons.Scan, ActionButtonStyle.Surface, 232, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _hashCalcBtn.Clicked += async (_, _) => await ComputeFileHashAsync();

            _importBtn = new ActionButton("Import Pack...", SvgIcons.Folder, ActionButtonStyle.Surface, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _importBtn.Clicked += async (_, _) => await ImportPackAsync();

            _exportBtn = new ActionButton("Export Pack...", SvgIcons.FileDoc, ActionButtonStyle.Surface, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _exportBtn.Clicked += async (_, _) => await ExportPackAsync();

            toolbar.Children.Add(_enableAllBtn);
            toolbar.Children.Add(_hashCalcBtn);
            toolbar.Children.Add(_importBtn);
            toolbar.Children.Add(_exportBtn);
            Grid.SetRow(toolbar, 1);

            _rulesTable = new ModernTableWidget(
                new TableColumnSpec("Severity", new GridLength(108)),
                new TableColumnSpec("Protection Module", new GridLength(185)),
                new TableColumnSpec("Category", new GridLength(145)),
                new TableColumnSpec("What This Rule Protects Against", new GridLength(2.2, GridUnitType.Star)),
                new TableColumnSpec("Active", new GridLength(76)));
            _rulesTable.Margin = new Thickness(0, 0, 0, 16);
            Grid.SetRow(_rulesTable, 2);

            _customHeader = new TextBlock
            {
                Text = "Custom SHA-256 Threat Blocklist",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(_customHeader, 3);

            var inputRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            _sha256Box = new TextBox
            {
                Watermark = "Paste 64-character SHA-256 hex digest to block...",
                Width = 380,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _labelBox = new TextBox
            {
                Watermark = "Threat label (e.g. Custom.BlockedDropper)",
                Width = 230,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _addHashBtn = new ActionButton("Block SHA-256", SvgIcons.ShieldAlert, ActionButtonStyle.PrimaryBlue, 144, 36) { Margin = new Thickness(0, 0, 10, 8) };
            _addHashBtn.Clicked += async (_, _) => await AddHashAsync();

            _removeHashBtn = new ActionButton("Remove Selected", null, ActionButtonStyle.Danger, 146, 36) { Margin = new Thickness(0, 0, 10, 8) };
            _removeHashBtn.Clicked += (_, _) => RemoveSelectedHash();

            inputRow.Children.Add(_sha256Box);
            inputRow.Children.Add(_labelBox);
            inputRow.Children.Add(_addHashBtn);
            inputRow.Children.Add(_removeHashBtn);
            Grid.SetRow(inputRow, 4);

            _hashesTable = new ModernTableWidget(
                new TableColumnSpec("Severity", new GridLength(110)),
                new TableColumnSpec("Threat Label", new GridLength(1.2, GridUnitType.Star)),
                new TableColumnSpec("SHA-256 Digest", new GridLength(2.4, GridUnitType.Star)),
                new TableColumnSpec("Added (UTC)", new GridLength(150)))
            {
                EmptyMessage = "No custom blocked SHA-256 hashes added yet."
            };
            Grid.SetRow(_hashesTable, 5);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_rulesTable);
            rootGrid.Children.Add(_customHeader);
            rootGrid.Children.Add(inputRow);
            rootGrid.Children.Add(_hashesTable);

            Content = rootGrid;
            RefreshTables();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshTables()
        {
            ThemePalette p = ThemeManager.Current;
            _rulesTable.ClearRows();

            foreach (DetectionRule rule in _definitions.Database.BuiltInRules)
            {
                DetectionRule captured = rule;
                Color sevColor = rule.Severity switch
                {
                    ThreatSeverity.Critical => p.Danger,
                    ThreatSeverity.High => Color.FromRgb(255, 114, 76),
                    ThreatSeverity.Medium => p.Warning,
                    _ => p.Accent
                };

                var toggle = new ModernToggleSwitch(rule.Enabled)
                {
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                toggle.Toggled += (_, enabled) =>
                {
                    _definitions.SetRuleEnabled(captured.Id, enabled);
                    StatusMessageChanged?.Invoke(this, $"Protection module '{captured.Name}' {(enabled ? "enabled" : "disabled")}.");
                };

                _rulesTable.AddRow(
                    rule,
                    new[]
                    {
                        rule.Severity.ToString().ToUpperInvariant(),
                        rule.Name,
                        rule.Category,
                        rule.Description,
                        string.Empty
                    },
                    sevColor,
                    firstCellIconSvg: rule.Severity >= ThreatSeverity.High ? SvgIcons.ShieldAlert : SvgIcons.ShieldCheck,
                    trailingCustomControl: toggle);
            }

            _hashesTable.ClearRows();
            foreach (CustomHashRule h in _definitions.Database.BlocklistHashes)
            {
                _hashesTable.AddRow(
                    h,
                    new[]
                    {
                        h.Severity.ToString().ToUpperInvariant(),
                        h.Label,
                        h.Sha256,
                        h.AddedUtc.ToString("yyyy-MM-dd HH:mm")
                    },
                    p.Danger,
                    firstCellIconSvg: SvgIcons.ShieldAlert);
            }
        }

        private async Task ComputeFileHashAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select a file to compute SHA-256 & Shannon entropy",
                AllowMultiple = false
            });

            if (picked.Count == 0) return;
            string? path = picked[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                string sha = DefinitionsService.ComputeFileSha256(path);
                double ent = HeuristicScannerService.CalculateFileEntropy(path);
                _sha256Box.Text = sha;
                if (string.IsNullOrWhiteSpace(_labelBox.Text))
                {
                    _labelBox.Text = "Custom." + Path.GetFileName(path);
                }

                if (top.Clipboard != null)
                {
                    await top.Clipboard.SetTextAsync(sha);
                }

                await ModalDialog.ShowInfoAsync(
                    OwnerWindow,
                    "File Fingerprint Computed",
                    $"File: {Path.GetFileName(path)}\nPath: {path}\nSHA-256: {sha}\nShannon Entropy: {ent:F2} / 8.00\n\n(SHA-256 copied to clipboard.)");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Hash Error", ex.Message);
            }
        }

        private async Task AddHashAsync()
        {
            string sha = DefinitionsService.NormalizeSha256(_sha256Box.Text);
            if (string.IsNullOrEmpty(sha))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Invalid SHA-256", "Enter a valid 64-character hexadecimal SHA-256 digest.");
                return;
            }

            if (_definitions.AddBlocklistHash(sha, _labelBox.Text ?? string.Empty, ThreatSeverity.Critical))
            {
                _sha256Box.Text = string.Empty;
                _labelBox.Text = string.Empty;
                RefreshTables();
                StatusMessageChanged?.Invoke(this, $"Added SHA-256 {sha.Substring(0, 12)}... to custom blocklist.");
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "This SHA-256 digest is already in the blocklist.");
            }
        }

        private void RemoveSelectedHash()
        {
            if (_hashesTable.SelectedTag is CustomHashRule h)
            {
                _definitions.RemoveBlocklistHash(h.Sha256);
                RefreshTables();
                StatusMessageChanged?.Invoke(this, $"Removed '{h.Label}' from blocklist.");
            }
        }

        private async Task ImportPackAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import SentinelScan Definitions JSON",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } }
                }
            });

            if (picked.Count == 0) return;
            string? path = picked[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                if (_definitions.ImportDatabase(path))
                {
                    RefreshTables();
                    StatusMessageChanged?.Invoke(this, "Imported definitions database successfully.");
                }
                else
                {
                    await ModalDialog.ShowInfoAsync(OwnerWindow, "Import Failed", "Selected JSON file does not match the SentinelScan definitions format.");
                }
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Import Error", ex.Message);
            }
        }

        private async Task ExportPackAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IStorageFile? outFile = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export SentinelScan Definitions JSON",
                SuggestedFileName = "SentinelScan_Definitions.json",
                DefaultExtension = "json"
            });

            string? path = outFile?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                _definitions.ExportDatabase(path);
                StatusMessageChanged?.Invoke(this, $"Exported definitions to {Path.GetFileName(path)}.");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Export Error", ex.Message);
            }
        }

        public override void OnNavigatedTo()
        {
            RefreshTables();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _customHeader.Foreground = p.TextPrimaryBrush;

            _sha256Box.Background = p.SurfaceAltBrush;
            _sha256Box.BorderBrush = p.BorderBrush;
            _sha256Box.Foreground = p.TextPrimaryBrush;

            _labelBox.Background = p.SurfaceAltBrush;
            _labelBox.BorderBrush = p.BorderBrush;
            _labelBox.Foreground = p.TextPrimaryBrush;

            _enableAllBtn.RefreshColors();
            _hashCalcBtn.RefreshColors();
            _importBtn.RefreshColors();
            _exportBtn.RefreshColors();
            _addHashBtn.RefreshColors();
            _removeHashBtn.RefreshColors();

            _rulesTable.ApplyTheme(p);
            _hashesTable.ApplyTheme(p);
        }
    }
}
