using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
    public sealed class HistoryView : ThemedViewBase
    {
        private readonly AppDataStore _store;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _refreshBtn;
        private readonly ActionButton _exportBtn;
        private readonly ActionButton _clearBtn;

        private readonly ModernTableWidget _table;

        public event EventHandler<string>? StatusMessageChanged;

        public HistoryView(AppDataStore store)
        {
            _store = store;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Scan History",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Audit past scan runs, durations, file counts, and detection totals stored locally on your machine.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _refreshBtn = new ActionButton("Refresh", null, ActionButtonStyle.PrimaryBlue, 114, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _refreshBtn.Clicked += (_, _) => LoadHistory();

            _exportBtn = new ActionButton("Export CSV...", null, ActionButtonStyle.Surface, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _exportBtn.Clicked += async (_, _) => await ExportCsvAsync();

            _clearBtn = new ActionButton("Clear History", null, ActionButtonStyle.Danger, 140, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _clearBtn.Clicked += async (_, _) => await ClearHistoryAsync();

            toolbar.Children.Add(_refreshBtn);
            toolbar.Children.Add(_exportBtn);
            toolbar.Children.Add(_clearBtn);
            Grid.SetRow(toolbar, 1);

            _table = new ModernTableWidget(
                new TableColumnSpec("Status", new GridLength(110)),
                new TableColumnSpec("Date & Time", new GridLength(160)),
                new TableColumnSpec("Mode", new GridLength(125)),
                new TableColumnSpec("Target", new GridLength(2.2, GridUnitType.Star)),
                new TableColumnSpec("Scanned", new GridLength(105)),
                new TableColumnSpec("Findings", new GridLength(120)),
                new TableColumnSpec("Duration", new GridLength(90)));
            Grid.SetRow(_table, 2);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_table);

            Content = rootGrid;
            LoadHistory();
            ApplyTheme(ThemeManager.Current);
        }

        public void LoadHistory()
        {
            ThemePalette p = ThemeManager.Current;
            List<ScanHistoryEntry> entries = _store.LoadHistory();
            _table.ClearRows();

            foreach (ScanHistoryEntry h in entries)
            {
                Color badge = h.FindingsCount > 0 ? p.Warning : p.Success;
                _table.AddRow(
                    h,
                    new[]
                    {
                        h.Status,
                        h.TimestampLocal.ToString("yyyy-MM-dd HH:mm:ss"),
                        h.Mode,
                        h.Target,
                        h.FilesScanned.ToString("N0"),
                        $"{h.FindingsCount} ({h.CriticalCount} crit)",
                        $"{h.DurationSeconds:F1}s"
                    },
                    badge);
            }
        }

        private async Task ExportCsvAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IStorageFile? outFile = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export Scan History CSV",
                SuggestedFileName = $"SentinelScan_History_{DateTime.Now:yyyyMMdd}.csv",
                DefaultExtension = "csv",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("CSV File") { Patterns = new[] { "*.csv" } }
                }
            });

            string? outPath = outFile?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(outPath)) return;

            try
            {
                List<ScanHistoryEntry> entries = _store.LoadHistory();
                var sb = new StringBuilder();
                sb.AppendLine("Timestamp,Mode,Target,FilesScanned,FindingsCount,CriticalCount,DurationSeconds,Status");
                foreach (ScanHistoryEntry h in entries)
                {
                    string escapedTarget = "\"" + h.Target.Replace("\"", "\"\"") + "\"";
                    sb.AppendLine($"{h.TimestampLocal:O},{h.Mode},{escapedTarget},{h.FilesScanned},{h.FindingsCount},{h.CriticalCount},{h.DurationSeconds},{h.Status}");
                }
                await File.WriteAllTextAsync(outPath, sb.ToString());
                StatusMessageChanged?.Invoke(this, $"Exported history to {Path.GetFileName(outPath)}.");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Export Error", ex.Message);
            }
        }

        private async Task ClearHistoryAsync()
        {
            bool ok = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Clear History",
                "Clear all saved scan history logs?",
                "Clear",
                isDanger: true);

            if (ok)
            {
                _store.ClearHistory();
                LoadHistory();
                StatusMessageChanged?.Invoke(this, "Scan history cleared.");
            }
        }

        public override void OnNavigatedTo()
        {
            LoadHistory();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _refreshBtn.RefreshColors();
            _exportBtn.RefreshColors();
            _clearBtn.RefreshColors();
            _table.ApplyTheme(p);
        }
    }
}
