using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class ShredderView : ThemedViewBase
    {
        private readonly ShredderService _shredder;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly Panel _cardPanel;
        private readonly Label _selectedFileHeader;
        private readonly TextBox _filePathBox;
        private readonly ModernButton _browseBtn;

        private readonly Label _fileDetailsLabel;
        private readonly Label _modeLabel;
        private readonly ComboBox _passModeCombo;

        private readonly ProgressBar _progressBar;
        private readonly ModernButton _shredBtn;
        private readonly Label _resultLabel;

        private CancellationTokenSource? _cts;

        public event EventHandler<string>? StatusMessageChanged;

        public ShredderView(ShredderService shredder)
        {
            _shredder = shredder;

            _titleLabel = new Label
            {
                Text = "Secure File Shredder",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Permanently overwrite sensitive files before unlinking them from the file system so remnants cannot be trivially recovered.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _cardPanel = new Panel
            {
                Location = new Point(28, 104),
                Size = new Size(760, 320),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _selectedFileHeader = new Label
            {
                Text = "Target file to shred",
                Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(22, 20)
            };

            _filePathBox = new TextBox
            {
                ReadOnly = true,
                PlaceholderText = "Click Browse File... to choose a file",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(22, 48),
                Size = new Size(560, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _browseBtn = new ModernButton
            {
                Text = "Browse File...",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(596, 44),
                Size = new Size(140, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _browseBtn.Click += (_, _) => BrowseTargetFile();

            _fileDetailsLabel = new Label
            {
                Text = "No file selected.",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(22, 88)
            };

            _modeLabel = new Label
            {
                Text = "Overwrite algorithm",
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(22, 132)
            };

            _passModeCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(22, 160),
                Size = new Size(340, 30)
            };
            _passModeCombo.Items.Add("1-Pass Zero Fill (Fast)");
            _passModeCombo.Items.Add("3-Pass Random + Zero (Standard)");
            _passModeCombo.Items.Add("7-Pass Multi-Pattern (Thorough)");
            _passModeCombo.SelectedIndex = 1;

            _progressBar = new ProgressBar
            {
                Location = new Point(22, 212),
                Size = new Size(714, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _shredBtn = new ModernButton
            {
                Text = "Shred File Permanently",
                Icon = UiIcon.Shredder,
                Variant = ButtonVariant.Danger,
                Location = new Point(22, 246),
                Size = new Size(216, 42)
            };
            _shredBtn.Click += (_, _) => ExecuteShredAsync();

            _resultLabel = new Label
            {
                Text = "Protected system paths (Windows / Program Files) are automatically blocked.",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(254, 258)
            };

            _cardPanel.Controls.Add(_selectedFileHeader);
            _cardPanel.Controls.Add(_filePathBox);
            _cardPanel.Controls.Add(_browseBtn);
            _cardPanel.Controls.Add(_fileDetailsLabel);
            _cardPanel.Controls.Add(_modeLabel);
            _cardPanel.Controls.Add(_passModeCombo);
            _cardPanel.Controls.Add(_progressBar);
            _cardPanel.Controls.Add(_shredBtn);
            _cardPanel.Controls.Add(_resultLabel);

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_cardPanel);

            ApplyTheme(ThemeManager.Current);
        }

        private void BrowseTargetFile()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select file to shred permanently",
                Filter = "All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(ofd.FileName))
            {
                return;
            }

            _filePathBox.Text = ofd.FileName;
            try
            {
                var fi = new FileInfo(ofd.FileName);
                string sha = fi.Length <= 32 * 1024 * 1024
                    ? DefinitionsService.ComputeFileSha256(fi.FullName).Substring(0, 24) + "..."
                    : "(Large file)";
                _fileDetailsLabel.Text = $"Size: {fi.Length:N0} bytes  ·  Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm}  ·  SHA-256: {sha}";
            }
            catch
            {
                _fileDetailsLabel.Text = "Selected file metadata unavailable.";
            }
        }

        private async void ExecuteShredAsync()
        {
            string target = _filePathBox.Text.Trim();
            if (!ShredderService.IsSafeUserTarget(target, out string reason))
            {
                MessageBox.Show(this, reason, "SentinelScan Shredder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ShredPassMode mode = _passModeCombo.SelectedIndex switch
            {
                0 => ShredPassMode.OnePassZero,
                2 => ShredPassMode.SevenPassThorough,
                _ => ShredPassMode.ThreePassStandard
            };

            DialogResult confirm = MessageBox.Show(
                this,
                $"IRREVERSIBLE ACTION:\n\nPermanently overwrite and destroy:\n{target}\n\nPasses: {(int)mode}\n\nContinue?",
                "Confirm Secure File Shred",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            _shredBtn.Enabled = false;
            _browseBtn.Enabled = false;
            _progressBar.Value = 0;
            _cts = new CancellationTokenSource();

            var progress = new Progress<int>(pct => _progressBar.Value = Math.Clamp(pct, 0, 100));

            try
            {
                (bool ok, string msg) = await _shredder.ShredFileAsync(target, mode, progress, _cts.Token);
                _resultLabel.Text = msg;
                _resultLabel.ForeColor = ok ? ThemeManager.Current.Success : ThemeManager.Current.Danger;
                StatusMessageChanged?.Invoke(this, msg);

                if (ok)
                {
                    _filePathBox.Clear();
                    _fileDetailsLabel.Text = "File securely destroyed.";
                }
            }
            finally
            {
                _shredBtn.Enabled = true;
                _browseBtn.Enabled = true;
                _cts?.Dispose();
                _cts = null;
            }
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;

            _cardPanel.BackColor = palette.Surface;
            _selectedFileHeader.ForeColor = palette.TextPrimary;
            _filePathBox.BackColor = palette.SurfaceAlt;
            _filePathBox.ForeColor = palette.TextPrimary;
            _fileDetailsLabel.ForeColor = palette.TextMuted;
            _modeLabel.ForeColor = palette.TextPrimary;
            _passModeCombo.BackColor = palette.SurfaceAlt;
            _passModeCombo.ForeColor = palette.TextPrimary;
            _resultLabel.ForeColor = palette.TextMuted;

            Invalidate(true);
        }
    }
}
