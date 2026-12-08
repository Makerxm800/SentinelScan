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

        public event EventHandler<string>? StatusMessageChanged;
        public event EventHandler? OpenUpdateOverlayRequested;

        public AboutView(AppDataStore store, UpdateCheckerService updateChecker)
        {
            _store = store;
            _updateChecker = updateChecker;

            string osLabel = OperatingSystem.IsMacOS() ? "macOS Standalone App" : "Windows Standalone App";

            var rootStack = new StackPanel
            {
                Margin = new Thickness(30, 22, 30, 28),
                Spacing = 18,
                MaxWidth = 920,
                HorizontalAlignment = HorizontalAlignment.Stretch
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
                Text = $"Version {UpdateCheckerService.CurrentVersionString}  ·  Desktop File & Web Security Suite  ·  {osLabel}",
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
                Text = "Check for updates and install newer standalone releases automatically right inside SentinelScan.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };

            var updateBtns = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _checkUpdatesBtn = new ActionButton("Check & Install Updates", SvgIcons.UpdateArrows, ActionButtonStyle.PrimaryBlue, 206, 38)
            {
                Margin = new Thickness(0, 0, 12, 6)
            };
            _checkUpdatesBtn.Clicked += (_, _) => OpenUpdateOverlayRequested?.Invoke(this, EventArgs.Empty);

            _openReleaseBtn = new ActionButton("View GitHub Releases", null, ActionButtonStyle.Surface, 184, 38)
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

            _summaryText = new TextBlock
            {
                FontSize = 13.5,
                LineHeight = 22,
                TextWrapping = TextWrapping.Wrap,
                Text =
                    "Core Protection Modules:\n\n" +
                    "  • Heuristic File Scanner — Verifies executable headers, disguised double extensions, persistence vectors, and obfuscated binaries with full per-file status.\n" +
                    "  • Live Web & IP Shield — Monitors active outbound IP & domain connections, inspects website SSL/TLS certificates & phishing redirects, and blocks malicious hosts.\n" +
                    "  • Real-Time Folder Shield & Quarantine Vault — Watches live downloads and isolates threats inside encrypted .qvault storage.\n" +
                    "  • Process, Startup, Firewall & Shredder Tools — Complete visibility into running binaries, logon items, active sockets, and secure multi-pass file wiping.\n" +
                    "  • Privacy First — Zero telemetry or cloud file uploads."
            };
            _infoCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(22, 18),
                Child = _summaryText
            };

            _disclaimerText = new TextBlock
            {
                FontSize = 12.5,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap,
                Text =
                    "Security Note: SentinelScan is an auditable desktop security and network inspection suite designed to work alongside your operating system's built-in protection (Microsoft Defender on Windows / XProtect on macOS)."
            };
            _disclaimerCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20, 16),
                Child = _disclaimerText
            };

            _openDataFolderBtn = new ActionButton("Open Local Data Folder", SvgIcons.Folder, ActionButtonStyle.Surface, 206, 40);
            _openDataFolderBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_store.BaseDirectory);

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(_updatesCard);
            rootStack.Children.Add(_infoCard);
            rootStack.Children.Add(_disclaimerCard);
            rootStack.Children.Add(_openDataFolderBtn);

            Content = UiFactory.ApplySmoothScroll(new ScrollViewer { Content = rootStack });
            ApplyTheme(ThemeManager.Current);
        }

        private string BuildInitialStatusText()
        {
            if (_store.Settings.LastUpdateCheckUtc.HasValue)
            {
                DateTime local = _store.Settings.LastUpdateCheckUtc.Value.ToLocalTime();
                return $"Installed version: v{UpdateCheckerService.CurrentVersionString}  ·  Last checked: {local:yyyy-MM-dd HH:mm}";
            }
            return $"Installed version: v{UpdateCheckerService.CurrentVersionString}";
        }

        public Task ApplyUpdateResultAsync(UpdateCheckResult res)
        {
            if (!string.IsNullOrWhiteSpace(res.ReleaseUrl))
            {
                _latestReleaseUrl = res.ReleaseUrl;
            }

            ThemePalette p = ThemeManager.Current;
            _updateStatusText.Text = res.Message;
            _updateStatusText.Foreground = res.State switch
            {
                UpdateState.UpdateAvailable => p.WarningBrush,
                UpdateState.UpToDate or UpdateState.AheadOfRelease => p.SuccessBrush,
                UpdateState.Error => p.DangerBrush,
                _ => p.TextSecondaryBrush
            };

            if (!string.IsNullOrWhiteSpace(res.ReleaseNotes))
            {
                string compact = res.ReleaseNotes.Replace("\r", " ").Replace("\n", " ").Trim();
                _releaseNotesText.Text = compact;
            }

            StatusMessageChanged?.Invoke(this, res.Message);
            return Task.CompletedTask;
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _versionBlock.Foreground = p.TextMutedBrush;

            _updatesCard.Background = p.SurfaceBrush;
            _updatesCard.BorderBrush = p.BorderBrush;
            _updatesHeader.Foreground = p.TextPrimaryBrush;
            _updateStatusText.Foreground = p.TextSecondaryBrush;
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
