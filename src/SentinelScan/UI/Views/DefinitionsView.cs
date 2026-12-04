using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class DefinitionsView : ThemedViewBase
    {
        private readonly DefinitionsService _definitions;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly ModernButton _toggleRuleBtn;
        private readonly ModernButton _hashFileBtn;
        private readonly ModernButton _importBtn;
        private readonly ModernButton _exportBtn;

        private readonly DataGridView _rulesGrid;

        private readonly Label _customHashHeader;
        private readonly TextBox _sha256Input;
        private readonly TextBox _hashLabelInput;
        private readonly ModernButton _addBlockHashBtn;
        private readonly ModernButton _removeBlockHashBtn;
        private readonly DataGridView _hashesGrid;

        public event EventHandler<string>? StatusMessageChanged;

        public DefinitionsView(DefinitionsService definitions)
        {
            _definitions = definitions;

            _titleLabel = new Label
            {
                Text = "Heuristic Rules & SHA-256 Definitions",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Manage offline heuristic detection rules and custom SHA-256 blocklist signatures — 100% local, zero cloud queries.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _toggleRuleBtn = new ModernButton
            {
                Text = "Toggle Selected Rule",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 96),
                Size = new Size(176, 36)
            };
            _toggleRuleBtn.Click += (_, _) => ToggleSelectedRule();

            _hashFileBtn = new ModernButton
            {
                Text = "Compute File SHA-256...",
                Icon = UiIcon.Scan,
                Variant = ButtonVariant.Surface,
                Location = new Point(214, 96),
                Size = new Size(192, 36)
            };
            _hashFileBtn.Click += (_, _) => ComputeLocalFileHash();

            _importBtn = new ModernButton
            {
                Text = "Import Pack...",
                Variant = ButtonVariant.Surface,
                Location = new Point(416, 96),
                Size = new Size(132, 36)
            };
            _importBtn.Click += (_, _) => ImportDefinitionsPack();

            _exportBtn = new ModernButton
            {
                Text = "Export Pack...",
                Variant = ButtonVariant.Surface,
                Location = new Point(558, 96),
                Size = new Size(132, 36)
            };
            _exportBtn.Click += (_, _) => ExportDefinitionsPack();

            _rulesGrid = StyledGridHelper.CreateThemedGrid();
            _rulesGrid.Location = new Point(28, 144);
            _rulesGrid.Size = new Size(920, 235);
            _rulesGrid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "State", FillWeight = 10 });
            _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Severity", FillWeight = 11 });
            _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rule ID", FillWeight = 18 });
            _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category", FillWeight = 16 });
            _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Description", FillWeight = 45 });

            _customHashHeader = new Label
            {
                Text = "Custom SHA-256 Blocklist Signatures",
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 394)
            };

            _sha256Input = new TextBox
            {
                PlaceholderText = "64-character SHA-256 hex digest...",
                Font = new Font("Consolas", 9.25f),
                Location = new Point(28, 424),
                Size = new Size(410, 30)
            };

            _hashLabelInput = new TextBox
            {
                PlaceholderText = "Rule label (e.g. Custom.SuspiciousDropper)",
                Font = new Font("Segoe UI", 9.25f),
                Location = new Point(448, 424),
                Size = new Size(220, 30)
            };

            _addBlockHashBtn = new ModernButton
            {
                Text = "Add SHA-256",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(678, 420),
                Size = new Size(124, 34)
            };
            _addBlockHashBtn.Click += (_, _) => AddCustomBlockHash();

            _removeBlockHashBtn = new ModernButton
            {
                Text = "Remove Selected",
                Variant = ButtonVariant.Danger,
                Location = new Point(810, 420),
                Size = new Size(138, 34)
            };
            _removeBlockHashBtn.Click += (_, _) => RemoveSelectedBlockHash();

            _hashesGrid = StyledGridHelper.CreateThemedGrid();
            _hashesGrid.Location = new Point(28, 464);
            _hashesGrid.Size = new Size(920, 170);
            _hashesGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _hashesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Label", FillWeight = 24 });
            _hashesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Severity", FillWeight = 12 });
            _hashesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "SHA-256 Digest", FillWeight = 48 });
            _hashesGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Added (UTC)", FillWeight = 16 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_toggleRuleBtn);
            Controls.Add(_hashFileBtn);
            Controls.Add(_importBtn);
            Controls.Add(_exportBtn);
            Controls.Add(_rulesGrid);
            Controls.Add(_customHashHeader);
            Controls.Add(_sha256Input);
            Controls.Add(_hashLabelInput);
            Controls.Add(_addBlockHashBtn);
            Controls.Add(_removeBlockHashBtn);
            Controls.Add(_hashesGrid);

            RefreshTables();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshTables()
        {
            _rulesGrid.Rows.Clear();
            foreach (DetectionRule rule in _definitions.Database.BuiltInRules)
            {
                int idx = _rulesGrid.Rows.Add(
                    rule.Enabled ? "Enabled" : "Disabled",
                    rule.Severity.ToString().ToUpperInvariant(),
                    rule.Id,
                    rule.Category,
                    rule.Description);

                DataGridViewRow row = _rulesGrid.Rows[idx];
                row.Tag = rule;
                row.Cells[0].Style.ForeColor = rule.Enabled
                    ? ThemeManager.Current.Success
                    : ThemeManager.Current.TextMuted;
            }

            _hashesGrid.Rows.Clear();
            foreach (CustomHashRule h in _definitions.Database.BlocklistHashes)
            {
                int idx = _hashesGrid.Rows.Add(
                    h.Label,
                    h.Severity.ToString().ToUpperInvariant(),
                    h.Sha256,
                    h.AddedUtc.ToString("yyyy-MM-dd HH:mm"));
                _hashesGrid.Rows[idx].Tag = h;
            }
        }

        private void ToggleSelectedRule()
        {
            if (_rulesGrid.SelectedRows.Count == 0 || _rulesGrid.SelectedRows[0].Tag is not DetectionRule rule)
            {
                return;
            }

            _definitions.SetRuleEnabled(rule.Id, !rule.Enabled);
            RefreshTables();
            StatusMessageChanged?.Invoke(this, $"Rule '{rule.Id}' {(rule.Enabled ? "enabled" : "disabled")}.");
        }

        private void ComputeLocalFileHash()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select a file to compute its SHA-256 digest",
                Filter = "All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(ofd.FileName))
            {
                return;
            }

            try
            {
                string sha = DefinitionsService.ComputeFileSha256(ofd.FileName);
                double ent = HeuristicScannerService.CalculateFileEntropy(ofd.FileName);
                _sha256Input.Text = sha;
                if (string.IsNullOrWhiteSpace(_hashLabelInput.Text))
                {
                    _hashLabelInput.Text = "Custom." + Path.GetFileName(ofd.FileName);
                }

                Clipboard.SetText(sha);
                MessageBox.Show(
                    this,
                    $"File: {Path.GetFileName(ofd.FileName)}\nSHA-256: {sha}\nShannon Entropy: {ent:F2} / 8.00\n\n(SHA-256 copied to clipboard and populated into the input box.)",
                    "SHA-256 Hash Computed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not read file: {ex.Message}", "Hash Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AddCustomBlockHash()
        {
            string sha = DefinitionsService.NormalizeSha256(_sha256Input.Text);
            if (string.IsNullOrEmpty(sha))
            {
                MessageBox.Show(this, "Enter a valid 64-character hexadecimal SHA-256 hash.", "Invalid SHA-256", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_definitions.AddBlocklistHash(sha, _hashLabelInput.Text, ThreatSeverity.Critical))
            {
                _sha256Input.Clear();
                _hashLabelInput.Clear();
                RefreshTables();
                StatusMessageChanged?.Invoke(this, $"Added SHA-256 {sha.Substring(0, 12)}... to blocklist.");
            }
            else
            {
                MessageBox.Show(this, "This SHA-256 hash is already present in the blocklist.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void RemoveSelectedBlockHash()
        {
            if (_hashesGrid.SelectedRows.Count == 0 || _hashesGrid.SelectedRows[0].Tag is not CustomHashRule rule)
            {
                return;
            }

            _definitions.RemoveBlocklistHash(rule.Sha256);
            RefreshTables();
            StatusMessageChanged?.Invoke(this, $"Removed '{rule.Label}' from blocklist.");
        }

        private void ImportDefinitionsPack()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Import SentinelScan Definitions JSON",
                Filter = "JSON Files (*.json)|*.json"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                if (_definitions.ImportDatabase(ofd.FileName))
                {
                    RefreshTables();
                    StatusMessageChanged?.Invoke(this, "Imported definitions database successfully.");
                }
                else
                {
                    MessageBox.Show(this, "Selected JSON file does not match the SentinelScan definitions schema.", "Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Import error: {ex.Message}", "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExportDefinitionsPack()
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Export SentinelScan Definitions JSON",
                Filter = "JSON Files (*.json)|*.json",
                FileName = "SentinelScan_Definitions.json"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                _definitions.ExportDatabase(sfd.FileName);
                StatusMessageChanged?.Invoke(this, $"Exported definitions to {Path.GetFileName(sfd.FileName)}.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Export error: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public override void OnNavigatedTo()
        {
            RefreshTables();
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;
            _customHashHeader.ForeColor = palette.TextPrimary;

            _sha256Input.BackColor = palette.SurfaceAlt;
            _sha256Input.ForeColor = palette.TextPrimary;
            _hashLabelInput.BackColor = palette.SurfaceAlt;
            _hashLabelInput.ForeColor = palette.TextPrimary;

            StyledGridHelper.ApplyTheme(_rulesGrid, palette);
            StyledGridHelper.ApplyTheme(_hashesGrid, palette);
            Invalidate(true);
        }
    }
}
