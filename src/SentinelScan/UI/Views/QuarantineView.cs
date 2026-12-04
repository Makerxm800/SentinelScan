using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class QuarantineView : ThemedViewBase
    {
        private readonly QuarantineService _quarantine;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly ModernButton _isolateFileBtn;
        private readonly ModernButton _restoreBtn;
        private readonly ModernButton _deleteBtn;
        private readonly ModernButton _verifyBtn;

        private readonly DataGridView _grid;

        public event EventHandler<string>? StatusMessageChanged;

        public QuarantineView(QuarantineService quarantine)
        {
            _quarantine = quarantine;

            _titleLabel = new Label
            {
                Text = "Quarantine Vault",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Safely isolate suspicious files in byte-armored non-executable storage with full SHA-256 verification prior to restoration.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _isolateFileBtn = new ModernButton
            {
                Text = "Quarantine File...",
                Icon = UiIcon.Quarantine,
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 96),
                Size = new Size(164, 38)
            };
            _isolateFileBtn.Click += (_, _) => QuarantineManualFile();

            _restoreBtn = new ModernButton
            {
                Text = "Restore Selected",
                Variant = ButtonVariant.Surface,
                Location = new Point(202, 96),
                Size = new Size(150, 38)
            };
            _restoreBtn.Click += (_, _) => RestoreSelected();

            _deleteBtn = new ModernButton
            {
                Text = "Delete Permanently",
                Variant = ButtonVariant.Danger,
                Location = new Point(362, 96),
                Size = new Size(168, 38)
            };
            _deleteBtn.Click += (_, _) => DeleteSelected();

            _verifyBtn = new ModernButton
            {
                Text = "Verify Vault",
                Variant = ButtonVariant.Surface,
                Location = new Point(540, 96),
                Size = new Size(130, 38)
            };
            _verifyBtn.Click += (_, _) => VerifyVault();

            _grid = StyledGridHelper.CreateThemedGrid();
            _grid.Location = new Point(28, 150);
            _grid.Size = new Size(920, 470);
            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Quarantined At", FillWeight = 16 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Severity", FillWeight = 11 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Detection / Label", FillWeight = 20 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Original Path", FillWeight = 33 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SHA-256", FillWeight = 20 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_isolateFileBtn);
            Controls.Add(_restoreBtn);
            Controls.Add(_deleteBtn);
            Controls.Add(_verifyBtn);
            Controls.Add(_grid);

            _quarantine.QuarantineChanged += (_, _) => RefreshVaultGrid();
            RefreshVaultGrid();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshVaultGrid()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshVaultGrid));
                return;
            }

            List<QuarantineItem> items = _quarantine.GetItems();
            _grid.Rows.Clear();

            foreach (QuarantineItem item in items)
            {
                int idx = _grid.Rows.Add(
                    item.QuarantinedAtLocal.ToString("yyyy-MM-dd HH:mm"),
                    item.Severity.ToString().ToUpperInvariant(),
                    item.ThreatName,
                    item.OriginalPath,
                    item.Sha256);

                DataGridViewRow row = _grid.Rows[idx];
                row.Tag = item;
                row.Cells[1].Style.ForeColor = item.Severity == ThreatSeverity.Critical
                    ? ThemeManager.Current.Danger
                    : ThemeManager.Current.Warning;
            }
        }

        private QuarantineItem? GetSelected()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                return null;
            }
            return _grid.SelectedRows[0].Tag as QuarantineItem;
        }

        private void QuarantineManualFile()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select a file to isolate in Quarantine Vault",
                Filter = "All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(ofd.FileName))
            {
                return;
            }

            _quarantine.QuarantineFile(ofd.FileName, "Manual.UserQuarantine", ThreatSeverity.Medium, out string? err);
            if (!string.IsNullOrEmpty(err))
            {
                MessageBox.Show(this, $"Could not quarantine file:\n{err}", "Quarantine Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            StatusMessageChanged?.Invoke(this, $"Isolated '{System.IO.Path.GetFileName(ofd.FileName)}' into Quarantine Vault.");
        }

        private void RestoreSelected()
        {
            QuarantineItem? item = GetSelected();
            if (item == null)
            {
                MessageBox.Show(this, "Select a quarantined item first.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                $"Restore '{item.FileName}' back to:\n{item.OriginalPath}\n\nSHA-256 integrity will be verified automatically.",
                "Restore Quarantined File",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            if (_quarantine.RestoreItem(item.Id, null, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Restored '{item.FileName}' with verified SHA-256 hash.");
            }
            else
            {
                MessageBox.Show(this, $"Restore failed:\n{err}", "Restore Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void DeleteSelected()
        {
            QuarantineItem? item = GetSelected();
            if (item == null)
            {
                MessageBox.Show(this, "Select a quarantined item first.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                $"Permanently delete '{item.FileName}' from Quarantine?\nThis action cannot be undone.",
                "Permanent Deletion",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            if (_quarantine.DeleteItemPermanently(item.Id, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Permanently deleted '{item.FileName}' from Quarantine Vault.");
            }
            else
            {
                MessageBox.Show(this, $"Delete failed:\n{err}", "Delete Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void VerifyVault()
        {
            (int valid, int missing) = _quarantine.VerifyVaultIntegrity();
            MessageBox.Show(
                this,
                $"Quarantine Vault Check Complete:\n\n• Intact containers: {valid}\n• Missing containers: {missing}",
                "Vault Integrity",
                MessageBoxButtons.OK,
                missing == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        public override void OnNavigatedTo()
        {
            RefreshVaultGrid();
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
