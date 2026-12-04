using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class AboutView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly UpdateCheckerService _updateChecker;

        private readonly Label _titleLabel;
        private readonly Label _versionLabel;

        private readonly Panel _updatesCard;
        private readonly Label _updatesHeader;
        private readonly Label _updateStatusLabel;
        private readonly Label _releaseNotesLabel;
        private readonly ModernButton _checkUpdatesBtn;
        private readonly ModernButton _openReleaseBtn;

        private readonly Panel _infoCard;
        private readonly Label _summaryText;
        private readonly Panel _disclaimerCard;
        private readonly Label _disclaimerText;
        private readonly ModernButton _openDataFolderBtn;

        private string _latestReleaseUrl = UpdateCheckerService.ReleasesPageUrl;
        private bool _isChecking;

        public event EventHandler<string>? StatusMessageChanged;

        public AboutView(AppDataStore store, UpdateCheckerService updateChecker)
        {
            _store = store;
            _updateChecker = updateChecker;

            _titleLabel = new Label
            {
                Text = "SentinelScan",
                Font = new Font("Segoe UI", 22f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 22)
            };

            _versionLabel = new Label
            {
                Text = $"Version {UpdateCheckerService.CurrentVersionString}  ·  Offline Heuristic PC Security Toolkit  ·  C# Windows Forms (.NET 8)",
                Font = new Font("Segoe UI", 9.75f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 66)
            };

            // Software Updates card
            _updatesCard = new Panel
            {
                Location = new Point(28, 104),
                Size = new Size(840, 154),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(20)
            };

            _updatesHeader = new Label
            {
                Text = "Software Updates",
                Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            };

            _updateStatusLabel = new Label
            {
                Text = BuildInitialLastCheckedText(),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = false,
                Location = new Point(20, 44),
                Size = new Size(800, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _releaseNotesLabel = new Label
            {
                Text = "Click 'Check for Updates' to query official GitHub Releases for Makerxm800/SentinelScan.",
                Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
                AutoEllipsis = true,
                AutoSize = false,
                Location = new Point(20, 68),
                Size = new Size(800, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _checkUpdatesBtn = new ModernButton
            {
                Text = "Check for Updates",
                Icon = UiIcon.UpdateArrows,
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(20, 98),
                Size = new Size(184, 38)
            };
            _checkUpdatesBtn.Click += async (_, _) => await RunUpdateCheckAsync(showPopupOnResult: false);

            _openReleaseBtn = new ModernButton
            {
                Text = "View GitHub Releases",
                Variant = ButtonVariant.Surface,
                Location = new Point(216, 98),
                Size = new Size(184, 38)
            };
            _openReleaseBtn.Click += (_, _) => OpenUrl(_latestReleaseUrl);

            _updatesCard.Controls.Add(_updatesHeader);
            _updatesCard.Controls.Add(_updateStatusLabel);
            _updatesCard.Controls.Add(_releaseNotesLabel);
            _updatesCard.Controls.Add(_checkUpdatesBtn);
            _updatesCard.Controls.Add(_openReleaseBtn);

            // Capabilities card
            _infoCard = new Panel
            {
                Location = new Point(28, 274),
                Size = new Size(840, 200),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(20)
            };

            _summaryText = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                Text =
                    "Core Capabilities:\r\n\r\n" +
                    "  • Heuristic File Scanner — Detects double-extension masquerading, RTLO spoofing, disguised MZ/PE binaries, autorun persistence, loose temp executables, and high-entropy packed binaries.\r\n" +
                    "  • Quarantine Vault — Isolates flagged files inside reversible byte-armored .qvault containers with SHA-256 verification on restore.\r\n" +
                    "  • Real-Time Folder Watcher — Monitors user folders via FileSystemWatcher with zero background kernel hooks.\r\n" +
                    "  • Process, Startup & Firewall Inspectors — Transparent visibility into running processes, logon persistence, and active TCP/UDP sockets.\r\n" +
                    "  • Privacy First — Zero telemetry or cloud file uploads. Network is only used when checking GitHub Releases for updates."
            };
            _infoCard.Controls.Add(_summaryText);

            _disclaimerCard = new Panel
            {
                Location = new Point(28, 490),
                Size = new Size(840, 98),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(20)
            };

            _disclaimerText = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                Text =
                    "Security Note:\r\n" +
                    "SentinelScan is an open-source, auditable heuristic scanner and system inspection utility. " +
                    "It does not install kernel drivers or replace OS-level signature engines such as Microsoft Defender — " +
                    "use it as a transparent, privacy-first companion toolkit."
            };
            _disclaimerCard.Controls.Add(_disclaimerText);

            _openDataFolderBtn = new ModernButton
            {
                Text = "Open Local Data Folder",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(28, 604),
                Size = new Size(210, 40)
            };
            _openDataFolderBtn.Click += (_, _) => OpenUrl(_store.BaseDirectory);

            Controls.Add(_titleLabel);
            Controls.Add(_versionLabel);
            Controls.Add(_updatesCard);
            Controls.Add(_infoCard);
            Controls.Add(_disclaimerCard);
            Controls.Add(_openDataFolderBtn);

            ApplyTheme(ThemeManager.Current);
        }

        private string BuildInitialLastCheckedText()
        {
            if (_store.Settings.LastUpdateCheckUtc.HasValue)
            {
                DateTime local = _store.Settings.LastUpdateCheckUtc.Value.ToLocalTime();
                return $"Installed version: v{UpdateCheckerService.CurrentVersionString}  ·  Last checked: {local:yyyy-MM-dd HH:mm}";
            }
            return $"Installed version: v{UpdateCheckerService.CurrentVersionString}  ·  Not checked yet";
        }

        public async System.Threading.Tasks.Task RunUpdateCheckAsync(bool showPopupOnResult)
        {
            if (_isChecking)
            {
                return;
            }

            _isChecking = true;
            _checkUpdatesBtn.Enabled = false;
            _checkUpdatesBtn.Text = "Checking...";
            _updateStatusLabel.ForeColor = ThemeManager.Current.TextSecondary;
            _updateStatusLabel.Text = "Contacting GitHub Releases (Makerxm800/SentinelScan)...";
            StatusMessageChanged?.Invoke(this, "Checking GitHub Releases for updates...");

            try
            {
                UpdateCheckResult result = await _updateChecker.CheckForUpdatesAsync();
                ApplyUpdateResult(result, showPopupOnResult);
            }
            finally
            {
                _isChecking = false;
                _checkUpdatesBtn.Enabled = true;
                _checkUpdatesBtn.Text = "Check for Updates";
            }
        }

        public void ApplyUpdateResult(UpdateCheckResult result, bool showPopup)
        {
            if (!string.IsNullOrWhiteSpace(result.ReleaseUrl))
            {
                _latestReleaseUrl = result.ReleaseUrl;
            }

            ThemePalette p = ThemeManager.Current;
            _updateStatusLabel.Text = result.Message;

            switch (result.State)
            {
                case UpdateState.UpdateAvailable:
                    _updateStatusLabel.ForeColor = p.Warning;
                    _openReleaseBtn.Text = $"Download v{result.LatestVersion}";
                    _openReleaseBtn.Variant = ButtonVariant.Success;
                    break;

                case UpdateState.UpToDate:
                case UpdateState.AheadOfRelease:
                    _updateStatusLabel.ForeColor = p.Success;
                    _openReleaseBtn.Text = "View GitHub Releases";
                    _openReleaseBtn.Variant = ButtonVariant.Surface;
                    break;

                case UpdateState.NoReleasePublished:
                    _updateStatusLabel.ForeColor = p.TextSecondary;
                    _openReleaseBtn.Text = "View GitHub Releases";
                    _openReleaseBtn.Variant = ButtonVariant.Surface;
                    break;

                default:
                    _updateStatusLabel.ForeColor = p.Danger;
                    _openReleaseBtn.Text = "View GitHub Releases";
                    _openReleaseBtn.Variant = ButtonVariant.Surface;
                    break;
            }

            if (!string.IsNullOrWhiteSpace(result.ReleaseNotes))
            {
                string singleLine = result.ReleaseNotes.Replace("\r", " ").Replace("\n", " ").Trim();
                _releaseNotesLabel.Text = $"Release notes: {singleLine}";
            }
            else if (result.PublishedAtUtc.HasValue)
            {
                _releaseNotesLabel.Text = $"Published: {result.PublishedAtUtc.Value.ToLocalTime():yyyy-MM-dd HH:mm}  ·  {result.ReleaseTitle}";
            }
            else
            {
                _releaseNotesLabel.Text = BuildInitialLastCheckedText();
            }

            StatusMessageChanged?.Invoke(this, result.Message);

            if (showPopup)
            {
                if (result.State == UpdateState.UpdateAvailable)
                {
                    string notesSnippet = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                        ? string.Empty
                        : $"\n\nRelease Notes:\n{(result.ReleaseNotes.Length > 360 ? result.ReleaseNotes.Substring(0, 360) + "..." : result.ReleaseNotes)}";

                    DialogResult openNow = MessageBox.Show(
                        this,
                        $"{result.Message}{notesSnippet}\n\nWould you like to open the GitHub Release page in your browser?",
                        "Update Available — SentinelScan",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);

                    if (openNow == DialogResult.Yes)
                    {
                        OpenUrl(_latestReleaseUrl);
                    }
                }
                else
                {
                    MessageBoxIcon icon = result.State == UpdateState.Error ? MessageBoxIcon.Warning : MessageBoxIcon.Information;
                    MessageBox.Show(this, result.Message, "Check for Updates — SentinelScan", MessageBoxButtons.OK, icon);
                }
            }
        }

        private static void OpenUrl(string urlOrPath)
        {
            if (string.IsNullOrWhiteSpace(urlOrPath))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = urlOrPath,
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore shell launch error
            }
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _versionLabel.ForeColor = palette.TextMuted;

            _updatesCard.BackColor = palette.Surface;
            _updatesHeader.ForeColor = palette.TextPrimary;
            if (!_isChecking)
            {
                _updateStatusLabel.ForeColor = palette.TextSecondary;
            }
            _releaseNotesLabel.ForeColor = palette.TextMuted;

            _infoCard.BackColor = palette.Surface;
            _summaryText.ForeColor = palette.TextSecondary;

            _disclaimerCard.BackColor = palette.SurfaceAlt;
            _disclaimerText.ForeColor = palette.Warning;

            Invalidate(true);
        }
    }
}
