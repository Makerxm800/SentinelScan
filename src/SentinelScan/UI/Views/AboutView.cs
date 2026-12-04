using System;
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
    public sealed class AboutView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly UpdateCheckerService _updateChecker;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _versionBlock;

        private readonly Border _updatesCard;
        private readonly TextBlock _updatesHeader;
        private readonly TextBlock _updateStatusText;
        private readonly TextBlock _releaseNotesText;
        private readonly ActionButton _checkUpdatesBtn;
        private readonly ActionButton _openReleaseBtn;

        private readonly Border _infoCard;
        private readonly TextBlock _summaryText;

        private readonly Border _disclaimerCard;
        private readonly TextBlock _disclaimerText;

        private readonly ActionButton _openDataFolderBtn;

        private string _latestReleaseUrl = UpdateCheckerService.ReleasesPageUrl;
        private bool _isChecking;

        public event EventHandler<string>? StatusMessageChanged;

        public AboutView(AppDataStore store, UpdateCheckerService updateChecker)
        {
            _store = store;
            _updateChecker = updateChecker;

            string osLabel = OperatingSystem.IsMacOS() ? "macOS Native (.app)" : "Windows Native (.exe)";

            var rootStack = new StackPanel
            {
                Margin = new Thickness(30, 22, 30, 28),
                Spacing = 18,
                MaxWidth = 900,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var headerStack = new StackPanel { Spacing = 4 };
            _titleBlock = new TextBlock
            {
                Text = "SentinelScan",
                FontSize = 28,
                FontWeight = FontWeight.Bold
            };
            _versionBlock = new TextBlock
            {
                Text = $"Version {UpdateCheckerService.CurrentVersionString}  ·  Offline Heuristic Security Suite  ·  .NET 10 · {osLabel}",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_versionBlock);

            // Software Updates Card
            var updatesStack = new StackPanel { Spacing = 10 };
            _updatesHeader = new TextBlock
            {
                Text = "Software Updates",
                FontSize = 15.5,
                FontWeight = FontWeight.SemiBold
            };
            _updateStatusText = new TextBlock
            {
                Text = BuildInitialStatusText(),
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap
            };
            _releaseNotesText = new TextBlock
            {
                Text = "Click 'Check for Updates' to check official GitHub Releases for Windows (.exe) and macOS (.app) builds.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };

            var updateBtns = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _checkUpdatesBtn = new ActionButton("Check for Updates", SvgIcons.UpdateArrows, ActionButtonStyle.PrimaryBlue, 186, 38)
            {
                Margin = new Thickness(0, 0, 12, 6)
            };
            _checkUpdatesBtn.Clicked += async (_, _) => await RunUpdateCheckAsync(showPopup: false);

            _openReleaseBtn = new ActionButton("View GitHub Releases", null, ActionButtonStyle.Surface, 188, 38)
            {
                Margin = new Thickness(0, 0, 12, 6)
            };
            _openReleaseBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_latestReleaseUrl);

            updateBtns.Children.Add(_checkUpdatesBtn);
            updateBtns.Children.Add(_openReleaseBtn);

            updatesStack.Children.Add(_updatesHeader);
            updatesStack.Children.Add(_updateStatusText);
            updatesStack.Children.Add(_releaseNotesText);
            updatesStack.Children.Add(updateBtns);

            _updatesCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 18),
                Child = updatesStack
            };

            // Info Card
            _summaryText = new TextBlock
            {
                FontSize = 13.5,
                LineHeight = 22,
                TextWrapping = TextWrapping.Wrap,
                Text =
                    "Core Capabilities:\n\n" +
                    "  • Heuristic File Scanner — Detects double-extension masquerading, RTLO spoofing, disguised Windows MZ/PE & macOS Mach-O binaries, autorun persistence, loose temp executables, and high-entropy packed binaries.\n" +
                    "  • Quarantine Vault — Isolates flagged files inside reversible byte-armored .qvault containers with SHA-256 verification on restore.\n" +
                    "  • Real-Time Folder Watcher — Monitors user folders via native OS file system events with zero kernel hooks.\n" +
                    "  • Process, Startup & Firewall Inspectors — Full visibility into running processes, logon persistence, and active TCP/UDP sockets on both Windows and macOS.\n" +
                    "  • Privacy First — Zero telemetry or cloud file uploads. Network is only used when checking GitHub Releases for updates."
            };
            _infoCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 18),
                Child = _summaryText
            };

            // Disclaimer Card
            _disclaimerText = new TextBlock
            {
                FontSize = 12.5,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
                Text =
                    "Security Note: SentinelScan is an open-source, auditable heuristic scanner and system inspection utility. " +
                    "It does not install kernel-mode drivers and is designed to work alongside — not replace — your operating system's built-in protection (Microsoft Defender on Windows / XProtect on macOS)."
            };
            _disclaimerCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20, 16),
                Child = _disclaimerText
            };

            _openDataFolderBtn = new ActionButton("Open Local Data Folder", SvgIcons.Folder, ActionButtonStyle.Surface, 214, 40);
            _openDataFolderBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_store.BaseDirectory);

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(_updatesCard);
            rootStack.Children.Add(_infoCard);
            rootStack.Children.Add(_disclaimerCard);
            rootStack.Children.Add(_openDataFolderBtn);

            Content = new ScrollViewer { Content = rootStack };
            ApplyTheme(ThemeManager.Current);
        }

        private string BuildInitialStatusText()
        {
            if (_store.Settings.LastUpdateCheckUtc.HasValue)
            {
                DateTime local = _store.Settings.LastUpdateCheckUtc.Value.ToLocalTime();
                return $"Installed version: v{UpdateCheckerService.CurrentVersionString}  ·  Last checked: {local:yyyy-MM-dd HH:mm}";
            }
            return $"Installed version: v{UpdateCheckerService.CurrentVersionString}  ·  Not checked yet";
        }

        public async Task RunUpdateCheckAsync(bool showPopup)
        {
            if (_isChecking) return;

            _isChecking = true;
            _checkUpdatesBtn.IsActionEnabled = false;
            _checkUpdatesBtn.LabelText = "Checking...";
            _updateStatusText.Foreground = ThemeManager.Current.TextSecondaryBrush;
            _updateStatusText.Text = "Contacting GitHub Releases (Makerxm800/SentinelScan)...";
            StatusMessageChanged?.Invoke(this, "Checking GitHub Releases for updates...");

            try
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync();
                await ApplyUpdateResultAsync(res, showPopup);
            }
            finally
            {
                _isChecking = false;
                _checkUpdatesBtn.IsActionEnabled = true;
                _checkUpdatesBtn.LabelText = "Check for Updates";
            }
        }

        public async Task ApplyUpdateResultAsync(UpdateCheckResult res, bool showPopup)
        {
            if (!string.IsNullOrWhiteSpace(res.ReleaseUrl))
            {
                _latestReleaseUrl = res.ReleaseUrl;
            }

            ThemePalette p = ThemeManager.Current;
            _updateStatusText.Text = res.Message;

            switch (res.State)
            {
                case UpdateState.UpdateAvailable:
                    _updateStatusText.Foreground = p.WarningBrush;
                    _openReleaseBtn.LabelText = $"Download v{res.LatestVersion}";
                    _openReleaseBtn.ButtonStyle = ActionButtonStyle.Success;
                    break;

                case UpdateState.UpToDate:
                case UpdateState.AheadOfRelease:
                    _updateStatusText.Foreground = p.SuccessBrush;
                    _openReleaseBtn.LabelText = "View GitHub Releases";
                    _openReleaseBtn.ButtonStyle = ActionButtonStyle.Surface;
                    break;

                case UpdateState.NoReleasePublished:
                    _updateStatusText.Foreground = p.TextSecondaryBrush;
                    _openReleaseBtn.LabelText = "View GitHub Releases";
                    _openReleaseBtn.ButtonStyle = ActionButtonStyle.Surface;
                    break;

                default:
                    _updateStatusText.Foreground = p.DangerBrush;
                    _openReleaseBtn.LabelText = "View GitHub Releases";
                    _openReleaseBtn.ButtonStyle = ActionButtonStyle.Surface;
                    break;
            }

            if (!string.IsNullOrWhiteSpace(res.ReleaseNotes))
            {
                string compact = res.ReleaseNotes.Replace("\r", " ").Replace("\n", " ").Trim();
                _releaseNotesText.Text = $"Release notes: {compact}";
            }
            else if (res.PublishedAtUtc.HasValue)
            {
                _releaseNotesText.Text = $"Published: {res.PublishedAtUtc.Value.ToLocalTime():yyyy-MM-dd HH:mm}  ·  {res.ReleaseTitle}";
            }
            else
            {
                _releaseNotesText.Text = BuildInitialStatusText();
            }

            StatusMessageChanged?.Invoke(this, res.Message);

            if (showPopup)
            {
                if (res.State == UpdateState.UpdateAvailable)
                {
                    bool download = await ModalDialog.ShowConfirmAsync(
                        OwnerWindow,
                        $"Update Available — v{res.LatestVersion}",
                        $"{res.Message}\n\nOpen the official release download in your browser now?",
                        "Download Update");

                    if (download)
                    {
                        PlatformShellHelper.OpenPathOrUrl(_latestReleaseUrl);
                    }
                }
                else
                {
                    await ModalDialog.ShowInfoAsync(OwnerWindow, "Check for Updates", res.Message);
                }
            }
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _versionBlock.Foreground = p.TextMutedBrush;

            _updatesCard.Background = p.SurfaceBrush;
            _updatesCard.BorderBrush = p.BorderBrush;
            _updatesHeader.Foreground = p.TextPrimaryBrush;
            if (!_isChecking)
            {
                _updateStatusText.Foreground = p.TextSecondaryBrush;
            }
            _releaseNotesText.Foreground = p.TextMutedBrush;

            _infoCard.Background = p.SurfaceBrush;
            _infoCard.BorderBrush = p.BorderBrush;
            _summaryText.Foreground = p.TextSecondaryBrush;

            _disclaimerCard.Background = p.SurfaceAltBrush;
            _disclaimerCard.BorderBrush = p.BorderBrush;
            _disclaimerText.Foreground = p.WarningBrush;

            _checkUpdatesBtn.RefreshColors();
            _openReleaseBtn.RefreshColors();
            _openDataFolderBtn.RefreshColors();
        }
    }
}
