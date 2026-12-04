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
    public sealed class ProcessesView : ThemedViewBase
    {
        private readonly ProcessInspectorService _processService;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;
        private readonly TextBox _filterBox;
        private readonly ActionButton _refreshBtn;
        private readonly ActionButton _scanExeBtn;
        private readonly ActionButton _revealBtn;
        private readonly ActionButton _terminateBtn;

        private readonly ModernTableWidget _table;
        private List<ProcessEntry> _allProcesses = new List<ProcessEntry>();

        public event EventHandler<string>? ScanBinaryRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public ProcessesView(ProcessInspectorService processService)
        {
            _processService = processService;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Running Processes",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Inspect active user and OS processes, RAM consumption, thread counts, and executable path risk scores.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 14)
            };

            _filterBox = new TextBox
            {
                Watermark = "Filter by name, PID, or path...",
                Width = 260,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _filterBox.TextChanged += (_, _) => PopulateFiltered();

            _refreshBtn = new ActionButton("Refresh", null, ActionButtonStyle.PrimaryBlue, 110, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _refreshBtn.Clicked += (_, _) => RefreshProcessesAsync();

            _scanExeBtn = new ActionButton("Scan Binary", SvgIcons.Scan, ActionButtonStyle.Surface, 142, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _scanExeBtn.Clicked += async (_, _) => await ScanSelectedAsync();

            _revealBtn = new ActionButton("Reveal Path", SvgIcons.Folder, ActionButtonStyle.Surface, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _revealBtn.Clicked += async (_, _) => await RevealSelectedAsync();

            _terminateBtn = new ActionButton("End Process", null, ActionButtonStyle.Danger, 128, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _terminateBtn.Clicked += async (_, _) => await TerminateSelectedAsync();

            toolbar.Children.Add(_filterBox);
            toolbar.Children.Add(_refreshBtn);
            toolbar.Children.Add(_scanExeBtn);
            toolbar.Children.Add(_revealBtn);
            toolbar.Children.Add(_terminateBtn);
            Grid.SetRow(toolbar, 1);

            _table = new ModernTableWidget(
                new TableColumnSpec("Risk", new GridLength(105)),
                new TableColumnSpec("PID", new GridLength(82)),
                new TableColumnSpec("Process Name", new GridLength(1.2, GridUnitType.Star)),
                new TableColumnSpec("Memory", new GridLength(105)),
                new TableColumnSpec("Threads", new GridLength(82)),
                new TableColumnSpec("Executable Path", new GridLength(2.3, GridUnitType.Star)));
            Grid.SetRow(_table, 2);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_table);

            Content = rootGrid;
            ApplyTheme(ThemeManager.Current);
        }

        public async void RefreshProcessesAsync()
        {
            _refreshBtn.IsActionEnabled = false;
            StatusMessageChanged?.Invoke(this, "Enumerating active processes...");
            try
            {
                _allProcesses = await Task.Run(() => _processService.GetRunningProcesses());
                PopulateFiltered();
                StatusMessageChanged?.Invoke(this, $"Loaded {_allProcesses.Count} active processes.");
            }
            finally
            {
                _refreshBtn.IsActionEnabled = true;
            }
        }

        private void PopulateFiltered()
        {
            string query = (_filterBox.Text ?? string.Empty).Trim();
            ThemePalette p = ThemeManager.Current;
            _table.ClearRows();

            foreach (ProcessEntry proc in _allProcesses)
            {
                if (!string.IsNullOrEmpty(query) &&
                    !proc.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !proc.ExecutablePath.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !proc.Pid.ToString().Contains(query, StringComparison.Ordinal))
                {
                    continue;
                }

                Color badge = proc.RiskLevel switch
                {
                    "Elevated" => p.Danger,
                    "Review" => p.Warning,
                    _ => p.Success
                };

                string icon = proc.RiskLevel switch
                {
                    "Elevated" => SvgIcons.ShieldAlert,
                    "Review" => SvgIcons.WarningTriangle,
                    _ => SvgIcons.ShieldCheck
                };

                _table.AddRow(
                    proc,
                    new[]
                    {
                        proc.RiskLevel.ToUpperInvariant(),
                        proc.Pid.ToString(),
                        proc.ProcessName,
                        $"{proc.MemoryMb:F1} MB",
                        proc.ThreadCount.ToString(),
                        proc.ExecutablePath
                    },
                    badge,
                    firstCellIconSvg: icon);
            }
        }

        private async Task ScanSelectedAsync()
        {
            if (_table.SelectedTag is not ProcessEntry proc || !File.Exists(proc.ExecutablePath))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a process with an accessible binary path.");
                return;
            }

            ScanBinaryRequested?.Invoke(this, proc.ExecutablePath);
        }

        private async Task RevealSelectedAsync()
        {
            if (_table.SelectedTag is not ProcessEntry proc || !File.Exists(proc.ExecutablePath))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Process executable path is protected by the OS.");
                return;
            }

            PlatformShellHelper.RevealFile(proc.ExecutablePath);
        }

        private async Task TerminateSelectedAsync()
        {
            if (_table.SelectedTag is not ProcessEntry proc)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a process first.");
                return;
            }

            bool confirmed = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Terminate Process",
                $"Are you sure you want to terminate '{proc.ProcessName}' (PID {proc.Pid})?\nUnsaved data in that process may be lost.",
                "Terminate",
                isDanger: true);

            if (!confirmed) return;

            if (_processService.TryTerminateProcess(proc.Pid, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Terminated process {proc.ProcessName} (PID {proc.Pid}).");
                RefreshProcessesAsync();
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Access Denied", err ?? "Unable to terminate process.");
            }
        }

        public override void OnNavigatedTo()
        {
            if (_allProcesses.Count == 0)
            {
                RefreshProcessesAsync();
            }
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _filterBox.Background = p.SurfaceAltBrush;
            _filterBox.BorderBrush = p.BorderBrush;
            _filterBox.Foreground = p.TextPrimaryBrush;

            _refreshBtn.RefreshColors();
            _scanExeBtn.RefreshColors();
            _revealBtn.RefreshColors();
            _terminateBtn.RefreshColors();
            _table.ApplyTheme(p);
        }
    }
}
