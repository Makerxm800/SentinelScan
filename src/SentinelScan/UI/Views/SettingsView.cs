using System;
using System.Drawing;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class SettingsView : ThemedViewBase
    {
        private readonly AppDataStore _store;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly Panel _card;
        private readonly Label _themeLabel;
        private readonly ComboBox _themeCombo;

        private readonly Label _layoutLabel;
        private readonly ComboBox _layoutCombo;

        private readonly Label _maxSizeLabel;
        private readonly NumericUpDown _maxSizeInput;

        private readonly Label _entropyLabel;
        private readonly NumericUpDown _entropyInput;

        private readonly CheckBox _scanHiddenCheck;
        private readonly CheckBox _autoQuarantineCheck;
        private readonly CheckBox _checkUpdatesStartupCheck;

        private readonly Label _exclusionsLabel;
        private readonly ListBox _exclusionsList;
        private readonly ModernButton _addExclusionBtn;
        private readonly ModernButton _removeExclusionBtn;

        private readonly ModernButton _saveBtn;
        private readonly ModernButton _checkUpdatesBtn;

        public event EventHandler? SettingsApplied;
        public event EventHandler? CheckUpdatesRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public SettingsView(AppDataStore store)
        {
            _store = store;

            _titleLabel = new Label
            {
                Text = "Settings",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Configure interface theme, navigation layout, heuristic scanner thresholds, and folder exclusions.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _card = new Panel
            {
                Location = new Point(28, 100),
                Size = new Size(840, 520),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _themeLabel = new Label
            {
                Text = "Color Theme",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 22)
            };

            _themeCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 48),
                Size = new Size(220, 30)
            };
            foreach (string t in ThemeManager.ThemeNames)
            {
                _themeCombo.Items.Add(t);
            }

            _layoutLabel = new Label
            {
                Text = "Navigation Layout",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(280, 22)
            };

            _layoutCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(280, 48),
                Size = new Size(220, 30)
            };
            _layoutCombo.Items.AddRange(new object[] { "Sidebar", "Compact", "Topbar" });

            _maxSizeLabel = new Label
            {
                Text = "Max File Size to Scan (MB)",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 98)
            };

            _maxSizeInput = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 2048,
                Value = 64,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 124),
                Size = new Size(220, 30)
            };

            _entropyLabel = new Label
            {
                Text = "High-Entropy Threshold (0.0 – 8.0)",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(280, 98)
            };

            _entropyInput = new NumericUpDown
            {
                DecimalPlaces = 2,
                Increment = 0.05M,
                Minimum = 5.50M,
                Maximum = 7.99M,
                Value = 7.25M,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(280, 124),
                Size = new Size(220, 30)
            };

            _scanHiddenCheck = new CheckBox
            {
                Text = "Scan hidden files and directories",
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(24, 174)
            };

            _autoQuarantineCheck = new CheckBox
            {
                Text = "Automatically quarantine CRITICAL detections found by Real-Time Watcher",
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(24, 204)
            };

            _checkUpdatesStartupCheck = new CheckBox
            {
                Text = "Check GitHub Releases for SentinelScan updates automatically on startup",
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(24, 234)
            };

            _exclusionsLabel = new Label
            {
                Text = "Excluded Directories (skipped during scans)",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 274)
            };

            _exclusionsList = new ListBox
            {
                Font = new Font("Segoe UI", 9f),
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(24, 302),
                Size = new Size(610, 120),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _addExclusionBtn = new ModernButton
            {
                Text = "Add Exclusion...",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(650, 302),
                Size = new Size(162, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _addExclusionBtn.Click += (_, _) => AddExcludedFolder();

            _removeExclusionBtn = new ModernButton
            {
                Text = "Remove Selected",
                Variant = ButtonVariant.Surface,
                Location = new Point(650, 348),
                Size = new Size(162, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _removeExclusionBtn.Click += (_, _) =>
            {
                if (_exclusionsList.SelectedItem is string s)
                {
                    _exclusionsList.Items.Remove(s);
                }
            };

            _saveBtn = new ModernButton
            {
                Text = "Save & Apply Settings",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(24, 446),
                Size = new Size(200, 42)
            };
            _saveBtn.Click += (_, _) => SaveFromControls();

            _checkUpdatesBtn = new ModernButton
            {
                Text = "Check for Updates",
                Icon = UiIcon.UpdateArrows,
                Variant = ButtonVariant.Surface,
                Location = new Point(236, 446),
                Size = new Size(184, 42)
            };
            _checkUpdatesBtn.Click += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);

            _card.Controls.Add(_themeLabel);
            _card.Controls.Add(_themeCombo);
            _card.Controls.Add(_layoutLabel);
            _card.Controls.Add(_layoutCombo);
            _card.Controls.Add(_maxSizeLabel);
            _card.Controls.Add(_maxSizeInput);
            _card.Controls.Add(_entropyLabel);
            _card.Controls.Add(_entropyInput);
            _card.Controls.Add(_scanHiddenCheck);
            _card.Controls.Add(_autoQuarantineCheck);
            _card.Controls.Add(_checkUpdatesStartupCheck);
            _card.Controls.Add(_exclusionsLabel);
            _card.Controls.Add(_exclusionsList);
            _card.Controls.Add(_addExclusionBtn);
            _card.Controls.Add(_removeExclusionBtn);
            _card.Controls.Add(_saveBtn);
            _card.Controls.Add(_checkUpdatesBtn);

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_card);

            LoadIntoControls();
            ApplyTheme(ThemeManager.Current);
        }

        public void LoadIntoControls()
        {
            AppSettings s = _store.Settings;
            _themeCombo.SelectedItem = ThemeManager.GetPalette(s.ThemeName).Name;
            _layoutCombo.SelectedIndex = s.Layout switch
            {
                LayoutMode.Compact => 1,
                LayoutMode.Topbar => 2,
                _ => 0
            };

            _maxSizeInput.Value = Math.Clamp(s.MaxScanFileSizeMb, 1, 2048);
            _entropyInput.Value = Math.Clamp((decimal)s.HighEntropyThreshold, 5.50M, 7.99M);
            _scanHiddenCheck.Checked = s.ScanHiddenFiles;
            _autoQuarantineCheck.Checked = s.AutoQuarantineCriticalRealtime;
            _checkUpdatesStartupCheck.Checked = s.CheckUpdatesOnStartup;

            _exclusionsList.Items.Clear();
            foreach (string dir in s.ExcludedDirectories)
            {
                _exclusionsList.Items.Add(dir);
            }
        }

        private void AddExcludedFolder()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Select folder to exclude from heuristic scans",
                UseDescriptionForTitle = true
            };

            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
            {
                if (!_exclusionsList.Items.Contains(dlg.SelectedPath))
                {
                    _exclusionsList.Items.Add(dlg.SelectedPath);
                }
            }
        }

        private void SaveFromControls()
        {
            AppSettings s = _store.Settings;
            s.ThemeName = Convert.ToString(_themeCombo.SelectedItem) ?? "Midnight";
            s.Layout = _layoutCombo.SelectedIndex switch
            {
                1 => LayoutMode.Compact,
                2 => LayoutMode.Topbar,
                _ => LayoutMode.Sidebar
            };
            s.MaxScanFileSizeMb = (int)_maxSizeInput.Value;
            s.HighEntropyThreshold = (double)_entropyInput.Value;
            s.ScanHiddenFiles = _scanHiddenCheck.Checked;
            s.AutoQuarantineCriticalRealtime = _autoQuarantineCheck.Checked;
            s.CheckUpdatesOnStartup = _checkUpdatesStartupCheck.Checked;

            s.ExcludedDirectories.Clear();
            foreach (object item in _exclusionsList.Items)
            {
                if (item is string path && !string.IsNullOrWhiteSpace(path))
                {
                    s.ExcludedDirectories.Add(path);
                }
            }

            _store.SaveSettings();
            ThemeManager.SetTheme(s.ThemeName);
            SettingsApplied?.Invoke(this, EventArgs.Empty);
            StatusMessageChanged?.Invoke(this, "Settings saved and applied.");
        }

        public override void OnNavigatedTo()
        {
            LoadIntoControls();
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;

            _card.BackColor = palette.Surface;
            _themeLabel.ForeColor = palette.TextPrimary;
            _layoutLabel.ForeColor = palette.TextPrimary;
            _maxSizeLabel.ForeColor = palette.TextPrimary;
            _entropyLabel.ForeColor = palette.TextPrimary;
            _scanHiddenCheck.ForeColor = palette.TextSecondary;
            _autoQuarantineCheck.ForeColor = palette.TextSecondary;
            _checkUpdatesStartupCheck.ForeColor = palette.TextSecondary;
            _exclusionsLabel.ForeColor = palette.TextPrimary;

            _themeCombo.BackColor = palette.SurfaceAlt;
            _themeCombo.ForeColor = palette.TextPrimary;
            _layoutCombo.BackColor = palette.SurfaceAlt;
            _layoutCombo.ForeColor = palette.TextPrimary;
            _maxSizeInput.BackColor = palette.SurfaceAlt;
            _maxSizeInput.ForeColor = palette.TextPrimary;
            _entropyInput.BackColor = palette.SurfaceAlt;
            _entropyInput.ForeColor = palette.TextPrimary;
            _exclusionsList.BackColor = palette.SurfaceAlt;
            _exclusionsList.ForeColor = palette.TextPrimary;

            Invalidate(true);
        }
    }
}
