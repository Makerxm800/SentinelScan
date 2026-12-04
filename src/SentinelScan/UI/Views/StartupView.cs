using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class StartupView : ThemedViewBase
    {
        private readonly StartupInspectorService _startupService;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _refreshBtn;
        private readonly ActionButton _toggleBtn;
        private readonly ActionButton _scanTargetBtn;
        private readonly ActionButton _backupBtn;

        private readonly ModernTableWidget _table;

        public event EventHandler<string>? ScanTargetRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public StartupView(StartupInspectorService startupService)
        {
            _startupService = startupService;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Startup Inspector",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = OperatingSystem.IsMacOS()
                    ? "Audit macOS LaunchAgents & LaunchDaemons. Automatically saves JSON backups before toggling user LaunchAgents."
                    : "Audit Windows Registry Run keys & Startup folders. Automatically saves JSON backups before toggling HKCU entries.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _refreshBtn = new ActionButton("Refresh", null, ActionButtonStyle.PrimaryBlue, 114, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _refreshBtn.Clicked += (_, _) => LoadEntries();

            _toggleBtn = new ActionButton("Enable / Disable", SvgIcons.Startup, ActionButtonStyle.Surface, 168, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _toggleBtn.Clicked += async (_, _) => await ToggleSelectedAsync();

            _scanTargetBtn = new ActionButton("Scan Target", SvgIcons.Scan, ActionButtonStyle.Surface, 142, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _scanTargetBtn.Clicked += async (_, _) => await ScanSelectedTargetAsync();

            _backupBtn = new ActionButton("Backup JSON", null, ActionButtonStyle.Surface, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _backupBtn.Clicked += async (_, _) => await BackupEntriesAsync();

            toolbar.Children.Add(_refreshBtn);
            toolbar.Children.Add(_toggleBtn);
            toolbar.Children.Add(_scanTargetBtn);
            toolbar.Children.Add(_backupBtn);
            Grid.SetRow(toolbar, 1);

            _table = new ModernTableWidget(
                new TableColumnSpec("Risk", new GridLength(96)),
                new TableColumnSpec("State", new GridLength(96)),
                new TableColumnSpec("Entry Name", new GridLength(1.3, GridUnitType.Star)),
                new TableColumnSpec("Source", new GridLength(1.3, GridUnitType.Star)),
                new TableColumnSpec("Command / Target", new GridLength(2.4, GridUnitType.Star)));
            Grid.SetRow(_table, 2);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_table);

            Content = rootGrid;
            ApplyTheme(ThemeManager.Current);
        }

        public void LoadEntries()
        {
            ThemePalette p = ThemeManager.Current;
            List<StartupEntry> entries = _startupService.GetStartupEntries();
            _table.ClearRows();

            foreach (StartupEntry e in entries)
            {
                Color badge = e.RiskScore switch
                {
                    "High" => p.Danger,
                    "Medium" => p.Warning,
                    _ => p.Success
                };

                string icon = e.RiskScore switch
                {
                    "High" => SvgIcons.ShieldAlert,
                    "Medium" => SvgIcons.WarningTriangle,
                    _ => SvgIcons.ShieldCheck
                };

                _table.AddRow(
                    e,
                    new[]
                    {
                        e.RiskScore.ToUpperInvariant(),
                        e.IsEnabled ? "Enabled" : "Disabled",
                        e.Name,
                        e.Source,
                        e.Command
                    },
                    badge,
                    firstCellIconSvg: icon);
            }

            StatusMessageChanged?.Invoke(this, $"Inspected {entries.Count} startup entries.");
        }

        private async Task ToggleSelectedAsync()
        {
            if (_table.SelectedTag is not StartupEntry entry)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a startup entry first.");
                return;
            }

            if (_startupService.ToggleCurrentUserStartupEntry(entry, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"{(entry.IsEnabled ? "Disabled" : "Re-enabled")} startup item '{entry.Name}'.");
                LoadEntries();
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Startup Inspector", err ?? "Unable to toggle startup item.");
            }
        }

        private async Task ScanSelectedTargetAsync()
        {
            if (_table.SelectedTag is not StartupEntry entry ||
                string.IsNullOrWhiteSpace(entry.ResolvedPath) ||
                !File.Exists(entry.ResolvedPath))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Resolved startup binary was not found on disk.");
                return;
            }

            ScanTargetRequested?.Invoke(this, entry.ResolvedPath);
        }

        private async Task BackupEntriesAsync()
        {
            try
            {
                string path = _startupService.BackupStartupEntriesToFile();
                StatusMessageChanged?.Invoke(this, $"Saved startup backup: {Path.GetFileName(path)}");
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Backup Saved", $"Startup entries backed up to:\n{path}");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Backup Error", ex.Message);
            }
        }

        public override void OnNavigatedTo()
        {
            LoadEntries();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _refreshBtn.RefreshColors();
            _toggleBtn.RefreshColors();
            _scanTargetBtn.RefreshColors();
            _backupBtn.RefreshColors();
            _table.ApplyTheme(p);
        }
    }
}
