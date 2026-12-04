using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class HistoryView : ThemedViewBase
    {
        private readonly AppDataStore _store;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly ModernButton _refreshBtn;
        private readonly ModernButton _exportCsvBtn;
        private readonly ModernButton _clearBtn;

        private readonly DataGridView _grid;

        public event EventHandler<string>? StatusMessageChanged;

        public HistoryView(AppDataStore store)
        {
            _store = store;

            _titleLabel = new Label
            {
                Text = "Scan History",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Audit past scan sessions, durations, file counts, and detection totals stored locally on your machine.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _refreshBtn = new ModernButton
            {
                Text = "Refresh",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 96),
                Size = new Size(116, 38)
            };
            _refreshBtn.Click += (_, _) => LoadHistory();

            _exportCsvBtn = new ModernButton
            {
                Text = "Export CSV...",
                Variant = ButtonVariant.Surface,
                Location = new Point(154, 96),
                Size = new Size(138, 38)
            };
            _exportCsvBtn.Click += (_, _) => ExportCsv();

            _clearBtn = new ModernButton
            {
                Text = "Clear History",
                Variant = ButtonVariant.Danger,
                Location = new Point(302, 96),
                Size = new Size(138, 38)
            };
            _clearBtn.Click += (_, _) => ClearHistoryRecords();

            _grid = StyledGridHelper.CreateThemedGrid();
            _grid.Location = new Point(28, 150);
            _grid.Size = new Size(920, 470);
            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Date & Time", FillWeight = 18 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mode", FillWeight = 14 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Target", FillWeight = 30 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Files Scanned", FillWeight = 12 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Findings", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Duration", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", FillWeight = 12 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_refreshBtn);
            Controls.Add(_exportCsvBtn);
            Controls.Add(_clearBtn);
            Controls.Add(_grid);

            LoadHistory();
            ApplyTheme(ThemeManager.Current);
        }

        public void LoadHistory()
        {
            List<ScanHistoryEntry> entries = _store.LoadHistory();
            _grid.Rows.Clear();

            foreach (ScanHistoryEntry h in entries)
            {
                int idx = _grid.Rows.Add(
                    h.TimestampLocal.ToString("yyyy-MM-dd HH:mm:ss"),
                    h.Mode,
                    h.Target,
                    h.FilesScanned.ToString("N0"),
                    $"{h.FindingsCount} ({h.CriticalCount} crit)",
                    $"{h.DurationSeconds:F1}s",
                    h.Status);

                DataGridViewRow row = _grid.Rows[idx];
                row.Cells[4].Style.ForeColor = h.FindingsCount > 0
                    ? ThemeManager.Current.Warning
                    : ThemeManager.Current.Success;
            }
        }

        private void ExportCsv()
        {
            List<ScanHistoryEntry> entries = _store.LoadHistory();
            using var sfd = new SaveFileDialog
            {
                Title = "Export Scan History CSV",
                Filter = "CSV File (*.csv)|*.csv",
                FileName = $"SentinelScan_History_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Timestamp,Mode,Target,FilesScanned,FindingsCount,CriticalCount,DurationSeconds,Status");
                foreach (ScanHistoryEntry h in entries)
                {
                    string escapedTarget = "\"" + h.Target.Replace("\"", "\"\"") + "\"";
                    sb.AppendLine($"{h.TimestampLocal:O},{h.Mode},{escapedTarget},{h.FilesScanned},{h.FindingsCount},{h.CriticalCount},{h.DurationSeconds},{h.Status}");
                }
                File.WriteAllText(sfd.FileName, sb.ToString());
                StatusMessageChanged?.Invoke(this, $"Exported history to {Path.GetFileName(sfd.FileName)}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to export CSV: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ClearHistoryRecords()
        {
            DialogResult res = MessageBox.Show(
                this,
                "Clear all saved scan history logs?",
                "Clear History",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (res == DialogResult.Yes)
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

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;
            StyledGridHelper.ApplyTheme(_grid, palette);
            Invalidate(true);
        }
    }
}
