using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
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
        private readonly RealtimeMonitorService? _realtimeMonitor;
        private readonly WebProtectionService? _webProtection;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;
        private readonly Border _heroCard;
        private readonly Border _heroIconBox;
        private readonly PathIcon _heroIcon;
        private readonly TextBlock _heroTitle;
        private readonly TextBlock _heroSub;
        private readonly Border _heroBadge;
        private readonly TextBlock _heroBadgeText;

        private readonly StatCardWidget _filesScannedCard;
        private readonly StatCardWidget _findingsCard;
        private readonly StatCardWidget _criticalCard;
        private readonly StatCardWidget _quarantinedCard;

        private readonly TextBlock _overviewHeader;
        private readonly List<SecurityOverviewCard> _overviewCards = new List<SecurityOverviewCard>();
        private readonly SecurityOverviewCard _malwareCard;
        private readonly SecurityOverviewCard _webCard;
        private readonly SecurityOverviewCard _ransomCard;
        private readonly SecurityOverviewCard _exploitCard;

        private readonly TextBlock _scanModesHeader;
        private readonly ActionButton _quickScanBtn;
        private readonly ActionButton _deepScanBtn;
        private readonly ActionButton _customScanBtn;

        private readonly TextBlock _devicesHeader;
        private readonly WrapPanel _devicesWrap;
        private readonly List<DriveCardWidget> _driveCards = new List<DriveCardWidget>();

        private readonly TextBlock _shortcutsHeader;
        private readonly ActionButton _webShieldBtn;
        private readonly ActionButton _realtimeBtn;
        private readonly ActionButton _quarantineBtn;
        private readonly ActionButton _toolsBtn;

        public event EventHandler<ScanModeType>? StartScanModeRequested;
        public event EventHandler<string>? StartPathScanRequested;
        public event EventHandler<string>? NavigateRequested;

        public DashboardView(
            AppDataStore store,
            QuarantineService quarantine,
            RealtimeMonitorService? realtimeMonitor = null,
            WebProtectionService? webProtection = null)
        {
            _store = store;
            _quarantine = quarantine;
            _realtimeMonitor = realtimeMonitor;
            _webProtection = webProtection;

            var rootStack = new StackPanel
            {
                Margin = new Thickness(28, 20, 28, 24),
                Spacing = 18
            };

            // Header section
            var headerStack = new StackPanel { Spacing = 5 };
            _titleBlock = new TextBlock
            {
                Text = "Dashboard",
                FontSize = 28,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Real-time multi-layer protection overview, quick scans, drives, and security tools.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);

            // Protection-status hero: status first, scan actions inside it.
            _heroIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 26, Brushes.White);
            _heroIconBox = new Border
            {
                Width = 52, Height = 52,
                CornerRadius = new CornerRadius(15),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _heroIcon
            };
            _heroTitle = new TextBlock { FontSize = 19, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
            _heroSub = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
            _heroBadgeText = new TextBlock { FontSize = 11, FontWeight = FontWeight.Bold };
            _heroBadge = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _heroBadgeText
            };
            var heroTop = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            Grid.SetColumn(_heroIconBox, 0);
            var heroText = new StackPanel
            {
                Spacing = 3,
                Margin = new Thickness(14, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { _heroTitle, _heroSub }
            };
            Grid.SetColumn(heroText, 1);
            Grid.SetColumn(_heroBadge, 2);
            heroTop.Children.Add(_heroIconBox);
            heroTop.Children.Add(heroText);
            heroTop.Children.Add(_heroBadge);
            _heroCard = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 16),
                Child = new StackPanel { Spacing = 14, Children = { heroTop } }
            };

            // 4 Responsive Stat cards row
            var statsWrap = new UniformGrid
            {
                Columns = 4
            };

            _filesScannedCard = new StatCardWidget("Files scanned", "0", StatStripeKind.Blue) { Margin = new Thickness(0, 0, 10, 6) };
            _findingsCard = new StatCardWidget("Findings", "0", StatStripeKind.Amber) { Margin = new Thickness(4, 0, 6, 6) };
            _criticalCard = new StatCardWidget("Critical", "0", StatStripeKind.Red) { Margin = new Thickness(6, 0, 4, 6) };
            _quarantinedCard = new StatCardWidget("Quarantined", "0", StatStripeKind.Green) { Margin = new Thickness(10, 0, 0, 6) };

            statsWrap.Children.Add(_filesScannedCard);
            statsWrap.Children.Add(_findingsCard);
            statsWrap.Children.Add(_criticalCard);
            statsWrap.Children.Add(_quarantinedCard);

            // Security Overview Cards (Malwarebytes-style Real-Time Layer Toggles, non-clipping text)
            var overviewStack = new StackPanel { Spacing = 12 };
            _overviewHeader = new TextBlock
            {
                Text = "Real-Time Protection Layers",
                FontSize = 15,
                FontWeight = FontWeight.SemiBold
            };

            var overviewGrid = new UniformGrid { Columns = 4 };

            _malwareCard = new SecurityOverviewCard(
                "Malware & PUP Shield",
                "Folder watcher & header guard",
                SvgIcons.Realtime,
                _store.Settings.AutoStartRealtimeShield && _store.Settings.ProtectionMalwareAndPup)
            {
                Margin = new Thickness(0, 0, 10, 8)
            };
            _malwareCard.Toggled += (_, on) =>
            {
                _store.Settings.AutoStartRealtimeShield = on;
                _store.Settings.ProtectionMalwareAndPup = on;
                _store.SaveSettings();
                if (on) _realtimeMonitor?.Start();
                else _realtimeMonitor?.Stop();
                RefreshProtectionCards();
            };

            _webCard = new SecurityOverviewCard(
                "Web & IP Protection",
                "Outbound IP, TLS & phishing",
                SvgIcons.Globe,
                _store.Settings.EnableWebProtection)
            {
                Margin = new Thickness(4, 0, 6, 8)
            };
            _webCard.Toggled += (_, on) =>
            {
                _store.Settings.EnableWebProtection = on;
                _store.SaveSettings();
                if (on) _webProtection?.StartMonitoring();
                else _webProtection?.StopMonitoring();
                RefreshProtectionCards();
            };

            _ransomCard = new SecurityOverviewCard(
                "Ransomware Shield",
                "Shadow-copy & note defense",
                SvgIcons.ShieldAlert,
                _store.Settings.ProtectionRansomware)
            {
                Margin = new Thickness(6, 0, 4, 8)
            };
            _ransomCard.Toggled += (_, on) =>
            {
                _store.Settings.ProtectionRansomware = on;
                _store.SaveSettings();
                RefreshProtectionCards();
            };

            _exploitCard = new SecurityOverviewCard(
                "Exploit & Script Guard",
                "Fileless, brute-force & apps",
                SvgIcons.ShieldCheck,
                _store.Settings.ProtectionExploit && _store.Settings.ProtectionAdvancedScriptAndFileless)
            {
                Margin = new Thickness(10, 0, 0, 8)
            };
            _exploitCard.Toggled += (_, on) =>
            {
                _store.Settings.ProtectionExploit = on;
                _store.Settings.ProtectionAdvancedScriptAndFileless = on;
                _store.Settings.ProtectionBruteForce = on;
                _store.SaveSettings();
                RefreshProtectionCards();
            };

            _overviewCards.Add(_malwareCard);
            _overviewCards.Add(_webCard);
            _overviewCards.Add(_ransomCard);
            _overviewCards.Add(_exploitCard);

            overviewGrid.Children.Add(_malwareCard);
            overviewGrid.Children.Add(_webCard);
            overviewGrid.Children.Add(_ransomCard);
            overviewGrid.Children.Add(_exploitCard);
            overviewStack.Children.Add(_overviewHeader);
            overviewStack.Children.Add(overviewGrid);

            // Scan modes section
            var scanModesStack = new StackPanel { Spacing = 12 };
            _scanModesHeader = new TextBlock
            {
                Text = "Scan now",
                FontSize = 15,
                FontWeight = FontWeight.SemiBold
            };

            var modesRow = new WrapPanel { Orientation = Orientation.Horizontal };
            _quickScanBtn = new ActionButton("Quick Scan", SvgIcons.Startup, ActionButtonStyle.PrimaryBlue, 204, 48, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _quickScanBtn.Clicked += (_, _) => StartScanModeRequested?.Invoke(this, ScanModeType.Quick);

            _deepScanBtn = new ActionButton("Deep Scan", SvgIcons.Microscope, ActionButtonStyle.SecondaryPurple, 204, 48, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _deepScanBtn.Clicked += (_, _) => StartScanModeRequested?.Invoke(this, ScanModeType.Deep);

            _customScanBtn = new ActionButton("Custom Scan", SvgIcons.Folder, ActionButtonStyle.Surface, 188, 48, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _customScanBtn.Clicked += async (_, _) => await PromptCustomFolderScanAsync();

            modesRow.Children.Add(_quickScanBtn);
            modesRow.Children.Add(_deepScanBtn);
            modesRow.Children.Add(_customScanBtn);
            scanModesStack.Children.Add(_scanModesHeader);
            scanModesStack.Children.Add(modesRow);
            ((StackPanel)_heroCard.Child!).Children.Add(scanModesStack);

            // Your devices section
            var devicesStack = new StackPanel { Spacing = 12 };
            _devicesHeader = new TextBlock
            {
                Text = "Your devices",
                FontSize = 15,
                FontWeight = FontWeight.SemiBold
            };
            _devicesWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            devicesStack.Children.Add(_devicesHeader);
            devicesStack.Children.Add(_devicesWrap);

            // Shortcuts section (generous non-clipping widths)
            var shortcutsStack = new StackPanel { Spacing = 12 };
            _shortcutsHeader = new TextBlock
            {
                Text = "Shortcuts",
                FontSize = 15,
                FontWeight = FontWeight.SemiBold
            };

            var shortcutsRow = new WrapPanel { Orientation = Orientation.Horizontal };
            _webShieldBtn = new ActionButton("Web Protection", SvgIcons.Globe, ActionButtonStyle.Surface, 168, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _webShieldBtn.Clicked += (_, _) => NavigateRequested?.Invoke(this, "WebShield");

            _realtimeBtn = new ActionButton("Real-Time Shield", SvgIcons.Realtime, ActionButtonStyle.Surface, 168, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _realtimeBtn.Clicked += (_, _) => NavigateRequested?.Invoke(this, "Realtime");

            _quarantineBtn = new ActionButton("Quarantine", SvgIcons.Quarantine, ActionButtonStyle.Surface, 156, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _quarantineBtn.Clicked += (_, _) => NavigateRequested?.Invoke(this, "Quarantine");

            _toolsBtn = new ActionButton("Shredder", SvgIcons.Shredder, ActionButtonStyle.Surface, 148, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _toolsBtn.Clicked += (_, _) => NavigateRequested?.Invoke(this, "Shredder");

            shortcutsRow.Children.Add(_webShieldBtn);
            shortcutsRow.Children.Add(_realtimeBtn);
            shortcutsRow.Children.Add(_quarantineBtn);
            shortcutsRow.Children.Add(_toolsBtn);
            shortcutsStack.Children.Add(_shortcutsHeader);
            shortcutsStack.Children.Add(shortcutsRow);

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(_heroCard);
            rootStack.Children.Add(statsWrap);
            rootStack.Children.Add(overviewStack);
            rootStack.Children.Add(devicesStack);
            rootStack.Children.Add(shortcutsStack);

            Content = UiFactory.ApplySmoothScroll(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = rootStack
            });

            _quarantine.QuarantineChanged += (_, _) => UpdateStats();

            PopulateDevices();
            UpdateStats();
            RefreshProtectionCards();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshProtectionCards()
        {
            Dispatcher.UIThread.Post(() =>
            {
                AppSettings s = _store.Settings;
                _malwareCard.SetState(s.AutoStartRealtimeShield && s.ProtectionMalwareAndPup);
                _webCard.SetState(s.EnableWebProtection);
                _ransomCard.SetState(s.ProtectionRansomware);
                _exploitCard.SetState(s.ProtectionExploit && s.ProtectionAdvancedScriptAndFileless);
                int on = 0;
                if (s.AutoStartRealtimeShield && s.ProtectionMalwareAndPup) on++;
                if (s.EnableWebProtection) on++;
                if (s.ProtectionRansomware) on++;
                if (s.ProtectionExploit && s.ProtectionAdvancedScriptAndFileless) on++;
                _heroTitle.Text = on == 4 ? "You are protected" : on == 0 ? "Shields are paused" : "Partially protected";
                _heroSub.Text = on == 4
                    ? "All 4 protection layers are on. Run a Quick Scan any time."
                    : $"{on} of 4 protection layers are on — turn the rest on below for full cover.";
                _heroBadgeText.Text = $"{on}/4 LAYERS ON";
                ApplyTheme(ThemeManager.Current);
            });
        }

        private async System.Threading.Tasks.Task PromptCustomFolderScanAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null)
            {
                return;
            }

            IReadOnlyList<IStorageFolder> picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select a folder or drive to scan with SentinelScan",
                AllowMultiple = false
            });

            if (picked.Count > 0)
            {
                string? localPath = picked[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(localPath))
                {
                    StartPathScanRequested?.Invoke(this, localPath);
                }
            }
        }

        public void PopulateDevices()
        {
            _driveCards.Clear();
            _devicesWrap.Children.Clear();

            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                var byRoot = new Dictionary<string, DriveInfo>(StringComparer.OrdinalIgnoreCase);
                var candidates = new List<DeviceCandidate>();
                foreach (DriveInfo d in drives)
                {
                    string root;
                    try { root = d.RootDirectory.FullName; }
                    catch { continue; }
                    byRoot[root] = d;
                    bool ready; long total;
                    try { ready = d.IsReady; total = ready ? d.TotalSize : 0; }
                    catch { ready = false; total = 0; }
                    candidates.Add(new DeviceCandidate(root, ready, total, d.DriveType.ToString()));
                }

                // Real drives only: deduped, no pseudo/system mounts
                // (/tmp twice, /sys, /dev, /dev/shm...). See DeviceFilter.
                IReadOnlyList<DeviceCandidate> real = DeviceFilter.Filter(
                    candidates, OperatingSystem.IsWindows(), OperatingSystem.IsMacOS());

                foreach (DeviceCandidate c in real)
                {
                    if (!byRoot.TryGetValue(c.Root, out DriveInfo? d))
                    {
                        continue;
                    }
                    string root = c.Root;
                    string displayName;
                    if (OperatingSystem.IsMacOS())
                    {
                        displayName = root == "/"
                            ? (string.IsNullOrWhiteSpace(d.VolumeLabel) || d.VolumeLabel == "/" ? "Macintosh HD" : d.VolumeLabel)
                            : Path.GetFileName(root.TrimEnd('/'));
                    }
                    else if (OperatingSystem.IsWindows())
                    {
                        displayName = string.IsNullOrWhiteSpace(d.VolumeLabel)
                            ? root.TrimEnd('\\')
                            : $"{d.VolumeLabel} ({root.TrimEnd('\\')})";
                    }
                    else
                    {
                        displayName = root == "/" ? "System disk" : Path.GetFileName(root.TrimEnd('/'));
                    }

                    string typeLabel = d.DriveType switch
                    {
                        DriveType.Removable => "Removable disk",
                        DriveType.Network => "Network drive",
                        DriveType.CDRom => "Optical drive",
                        _ => "Local disk"
                    };

                    long total = d.TotalSize;
                    long used = Math.Max(0L, total - d.AvailableFreeSpace);

                    var card = new DriveCardWidget(root, displayName, typeLabel, used, total);
                    card.ScanRequested += (_, targetRoot) => StartPathScanRequested?.Invoke(this, targetRoot);
                    card.ApplyTheme(ThemeManager.Current);
                    _driveCards.Add(card);
                    _devicesWrap.Children.Add(card);
                }

                if (_driveCards.Count == 0)
                {
                    ThemePalette p = ThemeManager.Current;
                    _devicesWrap.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(10),
                        BorderThickness = new Thickness(1),
                        BorderBrush = p.BorderBrush,
                        Background = p.SurfaceBrush,
                        Padding = new Thickness(16, 12),
                        Child = new TextBlock
                        {
                            Text = "No drives found yet — connect a drive and reopen Dashboard.",
                            FontSize = 12.5,
                            Foreground = p.TextMutedBrush
                        }
                    });
                }
            }
            catch
            {
                // Ignore volume enumeration errors
            }
        }

        public void UpdateStats(int? filesScanned = null, int? findings = null, int? critical = null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                int fs = filesScanned ?? _store.Settings.LastScanFilesScanned;
                int fd = findings ?? _store.Settings.LastScanFindings;
                int cr = critical ?? _store.Settings.LastScanCritical;

                _filesScannedCard.ValueText = fs.ToString("N0");
                _findingsCard.ValueText = fd.ToString("N0");
                _criticalCard.ValueText = cr.ToString("N0");
                _quarantinedCard.ValueText = _quarantine.Count.ToString("N0");
            });
        }

        public override void OnNavigatedTo()
        {
            PopulateDevices();
            UpdateStats();
            RefreshProtectionCards();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _heroCard.Background = p.SurfaceBrush;
            _heroCard.BorderBrush = new SolidColorBrush(Color.FromArgb(90, p.Accent.R, p.Accent.G, p.Accent.B));
            _heroIconBox.Background = new SolidColorBrush(Color.FromArgb(42, p.Accent.R, p.Accent.G, p.Accent.B));
            _heroIcon.Foreground = p.AccentBrush;
            _heroTitle.Foreground = p.TextPrimaryBrush;
            _heroSub.Foreground = p.TextMutedBrush;
            _heroBadge.Background = new SolidColorBrush(Color.FromArgb(36, p.Accent.R, p.Accent.G, p.Accent.B));
            _heroBadgeText.Foreground = p.AccentBrush;
            _overviewHeader.Foreground = p.TextPrimaryBrush;
            _scanModesHeader.Foreground = p.TextPrimaryBrush;
            _devicesHeader.Foreground = p.TextPrimaryBrush;
            _shortcutsHeader.Foreground = p.TextPrimaryBrush;

            _filesScannedCard.ApplyTheme(p);
            _findingsCard.ApplyTheme(p);
            _criticalCard.ApplyTheme(p);
            _quarantinedCard.ApplyTheme(p);

            foreach (SecurityOverviewCard oc in _overviewCards)
            {
                oc.ApplyTheme(p);
            }

            _quickScanBtn.RefreshColors();
            _deepScanBtn.RefreshColors();
            _customScanBtn.RefreshColors();

            foreach (DriveCardWidget card in _driveCards)
            {
                card.ApplyTheme(p);
            }

            _webShieldBtn.RefreshColors();
            _realtimeBtn.RefreshColors();
            _quarantineBtn.RefreshColors();
            _toolsBtn.RefreshColors();
        }

        private sealed class SecurityOverviewCard : Border
        {
            private readonly Border _iconBox;
            private readonly PathIcon _icon;
            private readonly TextBlock _titleBlock;
            private readonly TextBlock _subBlock;
            private readonly TextBlock _statusBadge;
            private readonly ModernToggleSwitch _switch;

            public event EventHandler<bool>? Toggled;

            public SecurityOverviewCard(string title, string subtitle, string iconSvg, bool initialOn)
            {
                MinWidth = 195;
                CornerRadius = new CornerRadius(14);
                BorderThickness = new Thickness(1);
                Padding = new Thickness(14, 12);
                RenderTransform = UiAnim.CardRest;
                Transitions = UiAnim.CreateControlTransitions();

                var topRow = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
                };

                _icon = SvgIcons.Create(iconSvg, 16, Brushes.White);
                _iconBox = new Border
                {
                    Width = 32,
                    Height = 32,
                    CornerRadius = new CornerRadius(8),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _icon
                };
                Grid.SetColumn(_iconBox, 0);

                _statusBadge = new TextBlock
                {
                    FontSize = 11,
                    FontWeight = FontWeight.Bold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0)
                };
                Grid.SetColumn(_statusBadge, 1);

                _switch = new ModernToggleSwitch(initialOn);
                _switch.Toggled += (_, val) =>
                {
                    ApplyTheme(ThemeManager.Current);
                    Toggled?.Invoke(this, val);
                };
                Grid.SetColumn(_switch, 2);

                topRow.Children.Add(_iconBox);
                topRow.Children.Add(_statusBadge);
                topRow.Children.Add(_switch);

                _titleBlock = new TextBlock
                {
                    Text = title,
                    FontSize = 13.5,
                    FontWeight = FontWeight.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                };

                _subBlock = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                };

                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        topRow,
                        new StackPanel { Spacing = 2, Children = { _titleBlock, _subBlock } }
                    }
                };

                PointerEntered += (_, _) => RenderTransform = UiAnim.CardLift;
                PointerExited += (_, _) => RenderTransform = UiAnim.CardRest;

                ApplyTheme(ThemeManager.Current);
            }

            public void SetState(bool on)
            {
                _switch.IsChecked = on;
                ApplyTheme(ThemeManager.Current);
            }

            public void ApplyTheme(ThemePalette p)
            {
                bool on = _switch.IsChecked;
                Color tone = on ? p.Success : p.TextMuted;

                Background = p.SurfaceBrush;
                BorderBrush = on
                    ? new SolidColorBrush(Color.FromArgb(95, p.Accent.R, p.Accent.G, p.Accent.B))
                    : p.BorderBrush;

                _iconBox.Background = on
                    ? new SolidColorBrush(Color.FromArgb(40, p.Accent.R, p.Accent.G, p.Accent.B))
                    : p.SurfaceAltBrush;
                _icon.Foreground = on ? p.AccentBrush : p.TextMutedBrush;

                _statusBadge.Text = on ? "ACTIVE" : "OFF";
                _statusBadge.Foreground = new SolidColorBrush(tone);

                _titleBlock.Foreground = p.TextPrimaryBrush;
                _subBlock.Foreground = p.TextMutedBrush;
                _switch.UpdateAppearance();
            }
        }
    }
}
