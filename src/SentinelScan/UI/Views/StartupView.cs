using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class StartupView : ThemedViewBase
    {
        private readonly StartupInspectorService _startupService;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly ModernButton _refreshBtn;
        private readonly ModernButton _toggleBtn;
        private readonly ModernButton _scanTargetBtn;
        private readonly ModernButton _backupBtn;

        private readonly DataGridView _grid;

        public event EventHandler<string>? ScanTargetRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public StartupView(StartupInspectorService startupService)
        {
            _startupService = startupService;

            _titleLabel = new Label
            {
                Text = "Startup Inspector",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Audit registry Run keys and Startup folders. Automatically creates JSON backups before toggling user startup entries.",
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
            _refreshBtn.Click += (_, _) => LoadEntries();

            _toggleBtn = new ModernButton
            {
                Text = "Enable / Disable (HKCU)",
                Icon = UiIcon.Startup,
                Variant = ButtonVariant.Surface,
                Location = new Point(154, 96),
                Size = new Size(196, 38)
            };
            _toggleBtn.Click += (_, _) => ToggleSelectedEntry();

            _scanTargetBtn = new ModernButton
            {
                Text = "Scan Target",
                Icon = UiIcon.Scan,
                Variant = ButtonVariant.Surface,
                Location = new Point(360, 96),
                Size = new Size(140, 38)
            };
            _scanTargetBtn.Click += (_, _) => ScanSelectedTarget();

            _backupBtn = new ModernButton
            {
                Text = "Backup JSON",
                Variant = ButtonVariant.Surface,
                Location = new Point(510, 96),
                Size = new Size(140, 38)
            };
            _backupBtn.Click += (_, _) => BackupStartupEntries();

            _grid = StyledGridHelper.CreateThemedGrid();
            _grid.Location = new Point(28, 150);
            _grid.Size = new Size(920, 470);
            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "State", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Risk", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Entry Name", FillWeight = 18 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Source", FillWeight = 19 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Command / Target", FillWeight = 43 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_refreshBtn);
            Controls.Add(_toggleBtn);
            Controls.Add(_scanTargetBtn);
            Controls.Add(_backupBtn);
            Controls.Add(_grid);

            ApplyTheme(ThemeManager.Current);
        }

        public void LoadEntries()
        {
            List<StartupEntry> entries = _startupService.GetStartupEntries();
            _grid.Rows.Clear();

            foreach (StartupEntry e in entries)
            {
                int idx = _grid.Rows.Add(
                    e.IsEnabled ? "Enabled" : "Disabled",
                    e.RiskScore,
                    e.Name,
                    e.Source,
                    e.Command);

                DataGridViewRow row = _grid.Rows[idx];
                row.Tag = e;
                row.Cells[0].Style.ForeColor = e.IsEnabled
                    ? ThemeManager.Current.Success
                    : ThemeManager.Current.TextMuted;

                row.Cells[1].Style.ForeColor = e.RiskScore switch
                {
                    "High" => ThemeManager.Current.Danger,
                    "Medium" => ThemeManager.Current.Warning,
                    _ => ThemeManager.Current.TextSecondary
                };
            }

            StatusMessageChanged?.Invoke(this, $"Inspected {entries.Count} startup entries.");
        }

        private StartupEntry? GetSelected()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                return null;
            }
            return _grid.SelectedRows[0].Tag as StartupEntry;
        }

        private void ToggleSelectedEntry()
        {
            StartupEntry? entry = GetSelected();
            if (entry == null)
            {
                MessageBox.Show(this, "Select a startup entry first.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_startupService.ToggleCurrentUserStartupEntry(entry, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"{(entry.IsEnabled ? "Disabled" : "Re-enabled")} startup item '{entry.Name}'.");
                LoadEntries();
            }
            else
            {
                MessageBox.Show(this, err ?? "Could not modify startup entry.", "Startup Inspector", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ScanSelectedTarget()
        {
            StartupEntry? entry = GetSelected();
            if (entry == null || string.IsNullOrWhiteSpace(entry.ResolvedPath) || !File.Exists(entry.ResolvedPath))
            {
                MessageBox.Show(this, "Resolved startup file was not found on disk.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ScanTargetRequested?.Invoke(this, entry.ResolvedPath);
        }

        private void BackupStartupEntries()
        {
            try
            {
                string path = _startupService.BackupStartupEntriesToFile();
                StatusMessageChanged?.Invoke(this, $"Saved startup backup: {Path.GetFileName(path)}");
                MessageBox.Show(this, $"Startup entries backed up to:\n{path}", "Backup Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Backup failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public override void OnNavigatedTo()
        {
            LoadEntries();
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
