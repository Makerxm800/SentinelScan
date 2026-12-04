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
    public sealed class DashboardView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly QuarantineService _quarantine;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly StatCardControl _filesScannedCard;
        private readonly StatCardControl _findingsCard;
        private readonly StatCardControl _criticalCard;
        private readonly StatCardControl _quarantinedCard;

        private readonly Label _scanModesHeader;
        private readonly ModernButton _quickScanBtn;
        private readonly ModernButton _deepScanBtn;
        private readonly ModernButton _customScanBtn;

        private readonly Label _devicesHeader;
        private readonly FlowLayoutPanel _devicesFlow;

        private readonly Label _shortcutsHeader;
        private readonly ModernButton _realtimeShortcutBtn;
        private readonly ModernButton _quarantineShortcutBtn;
        private readonly ModernButton _toolsShortcutBtn;
        private readonly ModernButton _updatesShortcutBtn;

        public event EventHandler<ScanModeType>? StartScanModeRequested;
        public event EventHandler<string>? StartPathScanRequested;
        public event EventHandler<string>? NavigateRequested;
        public event EventHandler? CheckUpdatesRequested;

        public DashboardView(AppDataStore store, QuarantineService quarantine)
        {
            _store = store;
            _quarantine = quarantine;

            Padding = new Padding(28, 22, 28, 24);

            _titleLabel = new Label
            {
                Text = "Dashboard",
                Font = new Font("Segoe UI", 21f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(26, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Quick access to scans, protection, and tools.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(28, 63)
            };

            // 4 Stat Cards Row (matching screenshot layout & accent stripes)
            _filesScannedCard = new StatCardControl("Files scanned", "0", StatAccentKind.Blue)
            {
                Location = new Point(28, 102),
                Size = new Size(182, 94)
            };

            _findingsCard = new StatCardControl("Findings", "0", StatAccentKind.Amber)
            {
                Location = new Point(224, 102),
                Size = new Size(182, 94)
            };

            _criticalCard = new StatCardControl("Critical", "0", StatAccentKind.Red)
            {
                Location = new Point(420, 102),
                Size = new Size(182, 94)
            };

            _quarantinedCard = new StatCardControl("Quarantined", "0", StatAccentKind.Green)
            {
                Location = new Point(616, 102),
                Size = new Size(182, 94)
            };

            // Scan modes section
            _scanModesHeader = new Label
            {
                Text = "Scan modes",
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 224)
            };

            _quickScanBtn = new ModernButton
            {
                Text = "Quick Scan",
                Icon = UiIcon.Lightning,
                Variant = ButtonVariant.PrimaryBlue,
                CornerRadius = 7f,
                Location = new Point(28, 256),
                Size = new Size(202, 48)
            };
            _quickScanBtn.Click += (_, _) => StartScanModeRequested?.Invoke(this, ScanModeType.Quick);

            _deepScanBtn = new ModernButton
            {
                Text = "Deep Scan",
                Icon = UiIcon.Microscope,
                Variant = ButtonVariant.SecondaryPurple,
                CornerRadius = 7f,
                Location = new Point(242, 256),
                Size = new Size(202, 48)
            };
            _deepScanBtn.Click += (_, _) => StartScanModeRequested?.Invoke(this, ScanModeType.Deep);

            _customScanBtn = new ModernButton
            {
                Text = "Custom",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Location = new Point(456, 256),
                Size = new Size(182, 48)
            };
            _customScanBtn.Click += (_, _) => PromptCustomFolderScan();

            // Your devices section
            _devicesHeader = new Label
            {
                Text = "Your devices",
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 332)
            };

            _devicesFlow = new FlowLayoutPanel
            {
                Location = new Point(25, 364),
                Size = new Size(940, 174),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSize = true,
                WrapContents = true,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };

            // Shortcuts section
            _shortcutsHeader = new Label
            {
                Text = "Shortcuts",
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 560)
            };

            _realtimeShortcutBtn = new ModernButton
            {
                Text = "Real-time",
                Icon = UiIcon.Realtime,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                Location = new Point(28, 592),
                Size = new Size(164, 40)
            };
            _realtimeShortcutBtn.Click += (_, _) => NavigateRequested?.Invoke(this, "Realtime");

            _quarantineShortcutBtn = new ModernButton
            {
                Text = "Quarantine",
                Icon = UiIcon.Quarantine,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                Location = new Point(204, 592),
                Size = new Size(164, 40)
            };
            _quarantineShortcutBtn.Click += (_, _) => NavigateRequested?.Invoke(this, "Quarantine");

            _toolsShortcutBtn = new ModernButton
            {
                Text = "Tools",
                Icon = UiIcon.Tools,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                Location = new Point(380, 592),
                Size = new Size(150, 40)
            };
            _toolsShortcutBtn.Click += (_, _) => NavigateRequested?.Invoke(this, "Shredder");

            _updatesShortcutBtn = new ModernButton
            {
                Text = "Check Updates",
                Icon = UiIcon.UpdateArrows,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                Location = new Point(542, 592),
                Size = new Size(168, 40)
            };
            _updatesShortcutBtn.Click += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_filesScannedCard);
            Controls.Add(_findingsCard);
            Controls.Add(_criticalCard);
            Controls.Add(_quarantinedCard);
            Controls.Add(_scanModesHeader);
            Controls.Add(_quickScanBtn);
            Controls.Add(_deepScanBtn);
            Controls.Add(_customScanBtn);
            Controls.Add(_devicesHeader);
            Controls.Add(_devicesFlow);
            Controls.Add(_shortcutsHeader);
            Controls.Add(_realtimeShortcutBtn);
            Controls.Add(_quarantineShortcutBtn);
            Controls.Add(_toolsShortcutBtn);
            Controls.Add(_updatesShortcutBtn);

            _quarantine.QuarantineChanged += (_, _) => UpdateStats();

            PopulateDevices();
            UpdateStats();
            ApplyTheme(ThemeManager.Current);
        }

        private void PromptCustomFolderScan()
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select a folder or drive to scan with SentinelScan",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false
            };

            if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                StartPathScanRequested?.Invoke(this, dialog.SelectedPath);
            }
        }

        public void PopulateDevices()
        {
            _devicesFlow.SuspendLayout();
            foreach (Control c in _devicesFlow.Controls)
            {
                c.Dispose();
            }
            _devicesFlow.Controls.Clear();

            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                foreach (DriveInfo drive in drives)
                {
                    if (!drive.IsReady)
                    {
                        continue;
                    }

                    var card = new DriveCardControl(drive)
                    {
                        Margin = new Padding(3, 0, 14, 12)
                    };
                    card.ScanDriveRequested += (_, rootPath) => StartPathScanRequested?.Invoke(this, rootPath);
                    _devicesFlow.Controls.Add(card);
                }
            }
            catch
            {
                // Ignore drive query failure
            }

            _devicesFlow.ResumeLayout();
            RepositionShortcutsBelowDevices();
        }

        private void RepositionShortcutsBelowDevices()
        {
            int bottomOfDevices = Math.Max(536, _devicesFlow.Bottom + 18);
            _shortcutsHeader.Location = new Point(28, bottomOfDevices);
            _realtimeShortcutBtn.Location = new Point(28, bottomOfDevices + 32);
            _quarantineShortcutBtn.Location = new Point(204, bottomOfDevices + 32);
            _toolsShortcutBtn.Location = new Point(380, bottomOfDevices + 32);
            _updatesShortcutBtn.Location = new Point(542, bottomOfDevices + 32);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_devicesFlow != null)
            {
                _devicesFlow.MaximumSize = new Size(Math.Max(300, ClientSize.Width - 56), 0);
                RepositionShortcutsBelowDevices();
            }
        }

        public void UpdateStats(int? filesScanned = null, int? findings = null, int? critical = null)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => UpdateStats(filesScanned, findings, critical)));
                return;
            }

            int fs = filesScanned ?? _store.Settings.LastScanFilesScanned;
            int fd = findings ?? _store.Settings.LastScanFindings;
            int cr = critical ?? _store.Settings.LastScanCritical;

            _filesScannedCard.ValueText = fs.ToString("N0");
            _findingsCard.ValueText = fd.ToString("N0");
            _criticalCard.ValueText = cr.ToString("N0");
            _quarantinedCard.ValueText = _quarantine.Count.ToString("N0");
        }

        public override void OnNavigatedTo()
        {
            PopulateDevices();
            UpdateStats();
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;
            _scanModesHeader.ForeColor = palette.TextPrimary;
            _devicesHeader.ForeColor = palette.TextPrimary;
            _shortcutsHeader.ForeColor = palette.TextPrimary;

            Invalidate(true);
        }
    }
}
