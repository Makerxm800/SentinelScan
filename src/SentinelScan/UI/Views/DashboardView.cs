using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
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

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly StatCardWidget _filesScannedCard;
        private readonly StatCardWidget _findingsCard;
        private readonly StatCardWidget _criticalCard;
        private readonly StatCardWidget _quarantinedCard;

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
        private readonly ActionButton _updatesBtn;

        public event EventHandler<ScanModeType>? StartScanModeRequested;
        public event EventHandler<string>? StartPathScanRequested;
        public event EventHandler<string>? NavigateRequested;
        public event EventHandler? CheckUpdatesRequested;

        public DashboardView(AppDataStore store, QuarantineService quarantine)
        {
            _store = store;
            _quarantine = quarantine;

            var rootStack = new StackPanel
            {
                Margin = new Thickness(30, 24, 30, 28),
                Spacing = 22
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
                Text = "Quick access to scans, protection, and tools.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);

            // 4 Responsive Stat cards row
            var statsWrap = new Avalonia.Controls.Primitives.UniformGrid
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

            // Scan modes section
            var scanModesStack = new StackPanel { Spacing = 12 };
            _scanModesHeader = new TextBlock
            {
                Text = "Scan modes",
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

            _customScanBtn = new ActionButton("Custom", SvgIcons.Folder, ActionButtonStyle.Surface, 184, 48, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _customScanBtn.Clicked += async (_, _) => await PromptCustomFolderScanAsync();

            modesRow.Children.Add(_quickScanBtn);
            modesRow.Children.Add(_deepScanBtn);
            modesRow.Children.Add(_customScanBtn);
            scanModesStack.Children.Add(_scanModesHeader);
            scanModesStack.Children.Add(modesRow);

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

            // Shortcuts section
            var shortcutsStack = new StackPanel { Spacing = 12 };
            _shortcutsHeader = new TextBlock
            {
                Text = "Shortcuts",
                FontSize = 15,
                FontWeight = FontWeight.SemiBold
            };

            var shortcutsRow = new WrapPanel { Orientation = Orientation.Horizontal };
            _webShieldBtn = new ActionButton("Web Shield", SvgIcons.Globe, ActionButtonStyle.Surface, 152, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _webShieldBtn.Clicked += (_, _) => NavigateRequested?.Invoke(this, "WebShield");

            _realtimeBtn = new ActionButton("Real-time", SvgIcons.Realtime, ActionButtonStyle.Surface, 152, 40, 8)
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

            _updatesBtn = new ActionButton("Check Updates", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 168, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _updatesBtn.Clicked += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);

            shortcutsRow.Children.Add(_webShieldBtn);
            shortcutsRow.Children.Add(_realtimeBtn);
            shortcutsRow.Children.Add(_quarantineBtn);
            shortcutsRow.Children.Add(_toolsBtn);
            shortcutsRow.Children.Add(_updatesBtn);
            shortcutsStack.Children.Add(_shortcutsHeader);
            shortcutsStack.Children.Add(shortcutsRow);

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(statsWrap);
            rootStack.Children.Add(scanModesStack);
            rootStack.Children.Add(devicesStack);
            rootStack.Children.Add(shortcutsStack);

            Content = new ScrollViewer
            {
                Content = rootStack
            };

            _quarantine.QuarantineChanged += (_, _) => UpdateStats();

            PopulateDevices();
            UpdateStats();
            ApplyTheme(ThemeManager.Current);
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
                foreach (DriveInfo d in drives)
                {
                    if (!d.IsReady || d.TotalSize <= 0)
                    {
                        continue;
                    }

                    string root = d.RootDirectory.FullName;

                    // On macOS, filter out internal APFS system mount points (/System/Volumes/*, /dev, /private)
                    if (OperatingSystem.IsMacOS())
                    {
                        if (root != "/" && !root.StartsWith("/Volumes/", StringComparison.Ordinal))
                        {
                            continue;
                        }
                    }

                    string displayName;
                    if (OperatingSystem.IsMacOS())
                    {
                        displayName = root == "/"
                            ? (string.IsNullOrWhiteSpace(d.VolumeLabel) || d.VolumeLabel == "/" ? "Macintosh HD" : d.VolumeLabel)
                            : Path.GetFileName(root.TrimEnd('/'));
                    }
                    else
                    {
                        displayName = root.TrimEnd('\\');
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
                    _driveCards.Add(card);
                    _devicesWrap.Children.Add(card);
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
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _scanModesHeader.Foreground = p.TextPrimaryBrush;
            _devicesHeader.Foreground = p.TextPrimaryBrush;
            _shortcutsHeader.Foreground = p.TextPrimaryBrush;

            _filesScannedCard.ApplyTheme(p);
            _findingsCard.ApplyTheme(p);
            _criticalCard.ApplyTheme(p);
            _quarantinedCard.ApplyTheme(p);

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
            _updatesBtn.RefreshColors();
        }
    }
}
