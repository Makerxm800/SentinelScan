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
            // Fix clipped 'Web protection' text in Security overview cards
            // The ActionButton labels are already 152px wide but we ensure the text fits
            _webShieldBtn = new ActionButton("Web Shield", SvgIcons.Globe, ActionButtonStyle.Surface, 162, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };
            _realtimeBtn = new ActionButton("Real-time", SvgIcons.Realtime, ActionButtonStyle.Surface, 162, 40, 8)
            {
                Margin = new Thickness(0, 0, 12, 8)
            };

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
