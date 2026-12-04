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

        private readonly ActionButton _toggleRuleBtn;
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
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,1.2*,Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Heuristic Rules & SHA-256 Definitions",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Manage built-in offline heuristic detection rules and custom SHA-256 blocklist signatures.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            _toggleRuleBtn = new ActionButton("Toggle Selected Rule", null, ActionButtonStyle.PrimaryBlue, 178, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _toggleRuleBtn.Clicked += (_, _) => ToggleSelectedRule();

            _hashCalcBtn = new ActionButton("Compute File SHA-256...", SvgIcons.Scan, ActionButtonStyle.Surface, 198, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _hashCalcBtn.Clicked += async (_, _) => await ComputeFileHashAsync();

            _importBtn = new ActionButton("Import Pack...", null, ActionButtonStyle.Surface, 136, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _importBtn.Clicked += async (_, _) => await ImportPackAsync();

            _exportBtn = new ActionButton("Export Pack...", null, ActionButtonStyle.Surface, 136, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _exportBtn.Clicked += async (_, _) => await ExportPackAsync();

            toolbar.Children.Add(_toggleRuleBtn);
            toolbar.Children.Add(_hashCalcBtn);
            toolbar.Children.Add(_importBtn);
            toolbar.Children.Add(_exportBtn);
            Grid.SetRow(toolbar, 1);

            _rulesTable = new ModernTableWidget(
                new TableColumnSpec("State", new GridLength(95)),
                new TableColumnSpec("Severity", new GridLength(100)),
                new TableColumnSpec("Rule ID", new GridLength(175)),
                new TableColumnSpec("Category", new GridLength(155)),
                new TableColumnSpec("Description", new GridLength(2.2, GridUnitType.Star)));
            _rulesTable.Margin = new Thickness(0, 0, 0, 16);
            Grid.SetRow(_rulesTable, 2);

            _customHeader = new TextBlock
            {
                Text = "Custom SHA-256 Blocklist Signatures",
                FontSize = 14.5,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(_customHeader, 3);

            var inputRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            _sha256Box = new TextBox
            {
                Watermark = "64-character SHA-256 hex digest...",
                Width = 380,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _labelBox = new TextBox
            {
                Watermark = "Label (e.g. Custom.BlockedPayload)",
                Width = 220,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _addHashBtn = new ActionButton("Add SHA-256", null, ActionButtonStyle.PrimaryBlue, 128, 36) { Margin = new Thickness(0, 0, 10, 8) };
            _addHashBtn.Clicked += async (_, _) => await AddHashAsync();

            _removeHashBtn = new ActionButton("Remove Selected", null, ActionButtonStyle.Danger, 146, 36) { Margin = new Thickness(0, 0, 10, 8) };
            _removeHashBtn.Clicked += (_, _) => RemoveSelectedHash();

            inputRow.Children.Add(_sha256Box);
            inputRow.Children.Add(_labelBox);
            inputRow.Children.Add(_addHashBtn);
            inputRow.Children.Add(_removeHashBtn);
            Grid.SetRow(inputRow, 4);

            _hashesTable = new ModernTableWidget(
                new TableColumnSpec("Severity", new GridLength(105)),
                new TableColumnSpec("Label", new GridLength(1.2, GridUnitType.Star)),
                new TableColumnSpec("SHA-256 Digest", new GridLength(2.4, GridUnitType.Star)),
                new TableColumnSpec("Added (UTC)", new GridLength(150)));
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
                Color stateColor = rule.Enabled ? p.Success : p.TextMuted;
                _rulesTable.AddRow(
                    rule,
                    new[]
                    {
                        rule.Enabled ? "ENABLED" : "OFF",
                        rule.Severity.ToString().ToUpperInvariant(),
                        rule.Id,
                        rule.Category,
                        rule.Description
                    },
                    stateColor);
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
                    p.Danger);
            }
        }

        private void ToggleSelectedRule()
        {
            if (_rulesTable.SelectedTag is DetectionRule rule)
            {
                _definitions.SetRuleEnabled(rule.Id, !rule.Enabled);
                RefreshTables();
                StatusMessageChanged?.Invoke(this, $"Rule '{rule.Id}' {(rule.Enabled ? "enabled" : "disabled")}.");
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
                    "SHA-256 Computed",
                    $"File: {Path.GetFileName(path)}\nSHA-256: {sha}\nShannon Entropy: {ent:F2} / 8.00\n\n(Copied to clipboard and placed in the input field.)");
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
                StatusMessageChanged?.Invoke(this, $"Added SHA-256 {sha.Substring(0, 12)}... to blocklist.");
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

            _toggleRuleBtn.RefreshColors();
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
