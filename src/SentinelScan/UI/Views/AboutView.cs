using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    /// <summary>
    /// Info page: everything about SentinelScan in one place — what it is,
    /// private by design, protection layers, where data lives (installed
    /// vs portable), version/platforms, and only the latest what's new.
    /// Updates themselves live in Settings -> Updates (one switch, one
    /// place); this page only reports the last known update status.
    /// </summary>
    public sealed class AboutView : ThemedViewBase
    {
        private readonly AppDataStore _store;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _versionBlock;
        private readonly List<Border> _cards = new List<Border>();
        private readonly List<TextBlock> _headings = new List<TextBlock>();
        private readonly List<TextBlock> _bodies = new List<TextBlock>();
        private readonly List<ActionButton> _buttons = new List<ActionButton>();
        private readonly StackPanel _rootStack;
        private readonly TextBlock _updateStatusText;
        private string _latestReleaseUrl = UpdateCheckerService.ReleasesPageUrl;
        private bool _animatedIn;

        public event EventHandler<string>? StatusMessageChanged;

        public AboutView(AppDataStore store, UpdateCheckerService updateChecker)
        {
            _store = store;
            _ = updateChecker; // status is pushed in via ApplyUpdateResult

            string osLabel = OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Desktop";
            string modeLabel = _store.IsPortable ? "Portable" : "Installed";

            _rootStack = new StackPanel
            {
                Margin = new Thickness(30, 22, 30, 28),
                Spacing = 14,
                MaxWidth = 920,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Opacity = 0,
                RenderTransform = TransformOperations.Parse("translateY(8px)"),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(220),
                        Easing = new CubicEaseOut()
                    },
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(240),
                        Easing = new CubicEaseOut()
                    }
                }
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
                Text = $"Version {UpdateCheckerService.CurrentVersionString}  ·  {osLabel}  ·  {modeLabel}  ·  Free & open source (MIT)",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_versionBlock);
            _rootStack.Children.Add(headerStack);

            _rootStack.Children.Add(MakeCard(
                SvgIcons.ShieldCheck,
                "Private by design",
                "Zero telemetry. No data collection, no account, no tracking, no ads. Your files are inspected on this device only — nothing is uploaded. The only network calls SentinelScan makes are the ones you can see: checking GitHub Releases for updates (Settings -> Updates) and the Web Shield connection monitoring you control."));

            _rootStack.Children.Add(MakeCard(
                SvgIcons.Shield,
                "Protection layers",
                "• Heuristic file scanner — executable-header verification, disguised/double extensions, ransomware notes & shadow-copy wipe scripts, fileless script stagers, packed binaries staged in Temp, custom SHA-256 allow/block lists.\n" +
                "• Real-time folder shield + encrypted quarantine vault (.qvault).\n" +
                "• Live Web & IP shield — outbound connection monitoring, blocked hosts/IPs, website & certificate checks.\n" +
                "• Advanced shields — ransomware, exploit, brute-force, tamper, email-attachment, webcam and play-mode protections.\n" +
                "• Tools — processes, startup items, firewall inspector, secure shredder, scan history and definitions."));

            _rootStack.Children.Add(MakeCard(
                SvgIcons.Startup,
                $"What's new in v{UpdateCheckerService.CurrentVersionString}",
                "• One clear navigation — a single sidebar with icon + label; no duplicate top bar or dock.\n" +
                "• Much faster Quick and Deep scans — bounded parallel inspection, single-pass reads, and an unchanged-clean cache so repeat scans skip files that have not changed.\n" +
                "• Normal-size toggles and reworked buttons/UI everywhere; exactly one update toggle (Settings -> Updates).\n" +
                "• Simple themes that work whole-app, with a Device theme that follows your system.\n" +
                "• Portable mode — keep everything in SentinelScan-data beside the app; updates stay portable.\n" +
                "• Real threats only — strong/combined indicators, clean files stay clean; typed two-line X, remade window controls, new settings gear.\n" +
                "• This Info page."));

            string dataBody = _store.IsPortable
                ? $"Portable mode is on. Settings, history, quarantine, scan cache and logs live in:\n{_store.BaseDirectory}\nYour user profile is not touched, and updates swap only the app — the data folder stays."
                : $"Installed mode. Settings, history, quarantine, scan cache and logs live in:\n{_store.BaseDirectory}\nPrefer everything beside the app (USB-friendly)? Turn portable mode on in Settings -> Storage & Portable.";
            _rootStack.Children.Add(MakeCard(SvgIcons.Folder, "Where your data lives", dataBody));

            Border updateCard = MakeCard(
                SvgIcons.UpdateArrows,
                "Updates",
                "Updates are managed in one place: Settings (gear) -> Updates — one switch for checking on launch, one Check for Updates button, silent install with SHA-256 verification and restart.");
            _updateStatusText = new TextBlock
            {
                Text = BuildInitialStatusText(),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };
            _bodies.Add(_updateStatusText);
            if (updateCard.Child is StackPanel updateStack)
            {
                updateStack.Children.Add(_updateStatusText);
            }
            _rootStack.Children.Add(updateCard);

            _rootStack.Children.Add(MakeCard(
                SvgIcons.WarningTriangle,
                "Honest limits",
                "SentinelScan is a heuristic scanner and inspection suite that works alongside your OS built-in protection (Microsoft Defender on Windows, XProtect on macOS) — it does not replace it. It has no cloud reputation service and no kernel driver, by design. Builds are not code-signed yet, so Windows/macOS may show a first-run warning."));

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var releasesBtn = new ActionButton("View GitHub Releases", null, ActionButtonStyle.Surface, 196, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            releasesBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_latestReleaseUrl);
            _buttons.Add(releasesBtn);
            btnRow.Children.Add(releasesBtn);

            var dataBtn = new ActionButton("Open data folder", SvgIcons.Folder, ActionButtonStyle.Surface, 176, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            dataBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_store.BaseDirectory);
            _buttons.Add(dataBtn);
            btnRow.Children.Add(dataBtn);
            _rootStack.Children.Add(btnRow);

            Content = UiFactory.ApplySmoothScroll(new ScrollViewer { Content = _rootStack });
            ApplyTheme(ThemeManager.Current);
        }

        private Border MakeCard(string iconSvg, string title, string body)
        {
            var icon = SvgIcons.Create(iconSvg, 17, Brushes.White);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            var iconBox = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = icon,
                Tag = icon
            };

            var heading = new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold };
            _headings.Add(heading);
            var bodyBlock = new TextBlock
            {
                Text = body,
                FontSize = 13,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap
            };
            _bodies.Add(bodyBlock);

            var textStack = new StackPanel { Spacing = 5, Children = { heading, bodyBlock } };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(iconBox, 0);
            Grid.SetColumn(textStack, 1);
            row.Children.Add(iconBox);
            row.Children.Add(textStack);

            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 15),
                Child = new StackPanel { Children = { row } },
                Tag = iconBox
            };
            _cards.Add(card);
            return card;
        }

        public override void OnNavigatedTo()
        {
            if (_animatedIn)
            {
                return;
            }
            _animatedIn = true;
            Dispatcher.UIThread.Post(() =>
            {
                _rootStack.Opacity = 1.0;
                _rootStack.RenderTransform = TransformOperations.Parse("translateY(0px)");
            });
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

        public void ApplyUpdateResult(UpdateCheckResult res)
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
            StatusMessageChanged?.Invoke(this, res.Message);
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _versionBlock.Foreground = p.TextMutedBrush;
            foreach (Border card in _cards)
            {
                card.Background = p.SurfaceBrush;
                card.BorderBrush = p.BorderBrush;
                if (card.Tag is Border iconBox)
                {
                    iconBox.Background = new SolidColorBrush(Color.FromArgb(40, p.Accent.R, p.Accent.G, p.Accent.B));
                    if (iconBox.Tag is PathIcon icon)
                    {
                        icon.Foreground = p.AccentBrush;
                    }
                }
            }
            foreach (TextBlock h in _headings) h.Foreground = p.TextPrimaryBrush;
            foreach (TextBlock b in _bodies) b.Foreground = p.TextSecondaryBrush;
            foreach (ActionButton btn in _buttons) btn.RefreshColors();
        }
    }
}
