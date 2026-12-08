using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
    public sealed class RealtimeView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly RealtimeMonitorService _monitor;
        private readonly QuarantineService _quarantine;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly Border _controlBanner;
        private readonly ActionButton _toggleBtn;
        private readonly Border _pulseDot;
        private readonly TextBlock _statusBadge;
        private readonly ModernToggleSwitch _noiseSwitch;
        private readonly TextBlock _noiseSwitchLabel;
        private readonly ModernToggleSwitch _autoQuarSwitch;
        private readonly TextBlock _autoQuarSwitchLabel;

        private readonly TextBlock _foldersHeader;
        private readonly WrapPanel _foldersWrap;
        private readonly ActionButton _addFolderBtn;

        private readonly TabPillButton _tabAll;
        private readonly TabPillButton _tabRisks;
        private readonly TabPillButton _tabClean;
        private readonly ActionButton _clearLogBtn;
        private string _activeTab = "All";

        private readonly ModernTableWidget _eventsTable;

        // Right Inspector
        private readonly Border _detailCard;
        private readonly Border _detailBanner;
        private readonly PathIcon _detailIcon;
        private readonly TextBlock _detailHeadline;
        private readonly TextBlock _detailSub;
        private readonly TextBlock _detailActionVal;
        private readonly TextBlock _detailPathVal;
        private readonly TextBlock _detailReasonVal;
        private readonly TextBlock _detailMetaVal;
        private readonly ActionButton _revealBtn;
        private readonly ActionButton _quarantineBtn;
        private readonly List<TextBlock> _captions = new List<TextBlock>();

        private readonly List<RealtimeEvent> _events = new List<RealtimeEvent>();
        private RealtimeEvent? _selectedEvent;

        public event EventHandler<string>? StatusMessageChanged;

        public RealtimeView(AppDataStore store, RealtimeMonitorService monitor, QuarantineService quarantine)
        {
            _store = store;
            _monitor = monitor;
            _quarantine = quarantine;

            var rootGrid = new Grid
            {
                Margin = new Thickness(28, 20, 28, 20),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*")
            };

            // Row 0: Header
            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 12) };
            _titleBlock = new TextBlock
            {
                Text = "Real-time Folder Shield",
                FontSize = 25,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Monitors Downloads, Desktop, and custom folders in real time — inspecting newly created or modified files automatically.",
                FontSize = 12.5
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            // Row 1: Control Banner with Live Toggles
            var bannerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto")
            };

            _toggleBtn = new ActionButton("Enable Shield", SvgIcons.Realtime, ActionButtonStyle.PrimaryBlue, 162, 38, 8);
            _toggleBtn.Clicked += (_, _) => ToggleMonitor();
            Grid.SetColumn(_toggleBtn, 0);

            var statusRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(14, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pulseDot = new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusBadge = new TextBlock
            {
                Text = "Shield paused",
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusRow.Children.Add(_pulseDot);
            statusRow.Children.Add(_statusBadge);
            Grid.SetColumn(statusRow, 1);

            // Quick inline toggle 1: Filter Cache/Temp Noise
            var noiseRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, 0, 18, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _noiseSwitchLabel = new TextBlock
            {
                Text = "Skip Cache/Temp Noise",
                FontSize = 12,
                FontWeight = FontWeight.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            _noiseSwitch = new ModernToggleSwitch(_store.Settings.FilterHarmlessCacheNoise);
            ToolTip.SetTip(noiseRow, "Ignore harmless app cache/history lock churn (.sp0, .tmp, .etl) so only meaningful files appear.");
            _noiseSwitch.Toggled += (_, v) =>
            {
                _store.Settings.FilterHarmlessCacheNoise = v;
                _store.SaveSettings();
                StatusMessageChanged?.Invoke(this, v ? "Smart cache/temp noise filter enabled." : "Showing all raw temp/cache file events.");
            };
            noiseRow.Children.Add(_noiseSwitchLabel);
            noiseRow.Children.Add(_noiseSwitch);
            Grid.SetColumn(noiseRow, 2);

            // Quick inline toggle 2: Auto-Quarantine Critical
            var autoQRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };
            _autoQuarSwitchLabel = new TextBlock
            {
                Text = "Auto-Quarantine Critical",
                FontSize = 12,
                FontWeight = FontWeight.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            _autoQuarSwitch = new ModernToggleSwitch(_store.Settings.AutoQuarantineCriticalRealtime);
            ToolTip.SetTip(autoQRow, "Automatically isolate critical threat hashes & ransomware notes into .qvault storage.");
            _autoQuarSwitch.Toggled += (_, v) =>
            {
                _store.Settings.AutoQuarantineCriticalRealtime = v;
                _store.SaveSettings();
                StatusMessageChanged?.Invoke(this, v ? "Auto-quarantine enabled for critical threats." : "Auto-quarantine disabled (alerts only).");
            };
            autoQRow.Children.Add(_autoQuarSwitchLabel);
            autoQRow.Children.Add(_autoQuarSwitch);
            Grid.SetColumn(autoQRow, 3);

            bannerGrid.Children.Add(_toggleBtn);
            bannerGrid.Children.Add(statusRow);
            bannerGrid.Children.Add(noiseRow);
            bannerGrid.Children.Add(autoQRow);

            _controlBanner = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11),
                Margin = new Thickness(0, 0, 0, 12),
                Child = bannerGrid
            };
            Grid.SetRow(_controlBanner, 1);

            // Row 2: Watched Folder Chips
            var watchedSection = new StackPanel { Spacing = 7, Margin = new Thickness(0, 0, 0, 12) };
            var watchedHeaderRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            _foldersHeader = new TextBlock
            {
                Text = "Protected Directories",
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _addFolderBtn = new ActionButton("Add Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 136, 32, 7);
            _addFolderBtn.Clicked += async (_, _) => await AddWatchedFolderAsync();
            Grid.SetColumn(_foldersHeader, 0);
            Grid.SetColumn(_addFolderBtn, 1);
            watchedHeaderRow.Children.Add(_foldersHeader);
            watchedHeaderRow.Children.Add(_addFolderBtn);

            _foldersWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            watchedSection.Children.Add(watchedHeaderRow);
            watchedSection.Children.Add(_foldersWrap);
            Grid.SetRow(watchedSection, 2);

            // Row 3: 3 Filter Tabs + Clear Log
            var tabsGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var tabsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            _tabAll = new TabPillButton("All", "All Live Events", SvgIcons.Realtime) { Margin = new Thickness(0, 0, 8, 4), IsSelected = true };
            _tabRisks = new TabPillButton("Risks", "Flagged Risks", SvgIcons.ShieldAlert, Color.FromRgb(255, 72, 104)) { Margin = new Thickness(0, 0, 8, 4) };
            _tabClean = new TabPillButton("Clean", "Verified Clean", SvgIcons.ShieldCheck, Color.FromRgb(61, 220, 151)) { Margin = new Thickness(0, 0, 8, 4) };

            _tabAll.Selected += (_, k) => SetTab(k);
            _tabRisks.Selected += (_, k) => SetTab(k);
            _tabClean.Selected += (_, k) => SetTab(k);

            tabsWrap.Children.Add(_tabAll);
            tabsWrap.Children.Add(_tabRisks);
            tabsWrap.Children.Add(_tabClean);
            Grid.SetColumn(tabsWrap, 0);

            _clearLogBtn = new ActionButton("Clear Log", SvgIcons.Shredder, ActionButtonStyle.Surface, 118, 34, 8);
            _clearLogBtn.Clicked += (_, _) =>
            {
                _monitor.ClearLog();
                _events.Clear();
                _selectedEvent = null;
                RebuildTable();
                UpdateDetailPanel(null);
            };
            Grid.SetColumn(_clearLogBtn, 1);

            tabsGrid.Children.Add(tabsWrap);
            tabsGrid.Children.Add(_clearLogBtn);
            Grid.SetRow(tabsGrid, 3);

            // Row 4: Split Table + Event Details Card (Responsive Proportional Scaling)
            var splitGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("2.2*,14,1*")
            };

            _eventsTable = new ModernTableWidget(
                new TableColumnSpec("Status", new GridLength(116)),
                new TableColumnSpec("Time", new GridLength(82)),
                new TableColumnSpec("Event", new GridLength(86)),
                new TableColumnSpec("File & Full Path", new GridLength(2.2, GridUnitType.Star)),
                new TableColumnSpec("What Shield Did", new GridLength(1.5, GridUnitType.Star)))
            {
                EmptyMessage = "Waiting for live file events...",
                EmptySubMessage = "New downloads or modified files inside your protected directories appear here automatically."
            };
            _eventsTable.SelectionChanged += (_, tag) =>
            {
                _selectedEvent = tag as RealtimeEvent;
                UpdateDetailPanel(_selectedEvent);
            };
            Grid.SetColumn(_eventsTable, 0);

            // Right Event Details Card
            _detailIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 20, Brushes.White);
            _detailHeadline = new TextBlock { Text = "LIVE EVENT INSPECTOR", FontSize = 13, FontWeight = FontWeight.Bold };
            _detailSub = new TextBlock { Text = "Select a live event row", FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
            var dbGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var iconHolder = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0), Child = _detailIcon };
            Grid.SetColumn(iconHolder, 0);
            var hStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _detailHeadline, _detailSub } };
            Grid.SetColumn(hStack, 1);
            dbGrid.Children.Add(iconHolder);
            dbGrid.Children.Add(hStack);

            _detailBanner = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9),
                Child = dbGrid
            };

            _detailActionVal = new TextBlock { Text = "—", FontSize = 12, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
            _detailMetaVal = new TextBlock { Text = "—", FontSize = 12, TextWrapping = TextWrapping.Wrap };
            _detailPathVal = new TextBlock { Text = "—", FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 16 };
            _detailReasonVal = new TextBlock { Text = "—", FontSize = 12, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };

            var btnWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            _revealBtn = new ActionButton("Open Folder", SvgIcons.Folder, ActionButtonStyle.Surface, 0, 34, 8) { IsActionEnabled = false, Margin = new Thickness(0, 0, 8, 6) };
            _revealBtn.Clicked += (_, _) =>
            {
                if (_selectedEvent != null && File.Exists(_selectedEvent.FilePath))
                {
                    PlatformShellHelper.RevealFile(_selectedEvent.FilePath);
                }
            };

            _quarantineBtn = new ActionButton("Quarantine", SvgIcons.Quarantine, ActionButtonStyle.PrimaryBlue, 0, 34, 8) { IsActionEnabled = false, Margin = new Thickness(0, 0, 8, 6) };
            _quarantineBtn.Clicked += async (_, _) => await QuarantineSelectedEventAsync();
            btnWrap.Children.Add(_revealBtn);
            btnWrap.Children.Add(_quarantineBtn);

            var detailStack = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(15, 14, 21, 14),
                Children =
                {
                    _detailBanner,
                    MakeCap("WHAT SHIELD DID WITH FILE"),
                    _detailActionVal,
                    MakeCap("FORMAT & FILE SIZE"),
                    _detailMetaVal,
                    MakeCap("FULL FILE PATH"),
                    _detailPathVal,
                    MakeCap("INSPECTION RESULT"),
                    _detailReasonVal,
                    btnWrap
                }
            };

            _detailCard = new Border
            {
                MinWidth = 310,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Child = UiFactory.ApplySmoothScroll(new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Content = detailStack
                })
            };
            Grid.SetColumn(_detailCard, 2);

            splitGrid.Children.Add(_eventsTable);
            splitGrid.Children.Add(_detailCard);
            Grid.SetRow(splitGrid, 4);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(controlBannerElement());
            rootGrid.Children.Add(watchedSection);
            rootGrid.Children.Add(tabsGrid);
            rootGrid.Children.Add(splitGrid);

            Content = rootGrid;

            _monitor.EventLogged += OnEventLogged;
            _monitor.StatusChanged += (_, _) => UpdateStatusUi();

            _events.AddRange(_monitor.GetRecentEvents());
            RefreshFolderChips();
            RebuildTable();
            UpdateStatusUi();
            ApplyTheme(ThemeManager.Current);
            UpdateDetailPanel(null);
        }

        private Control controlBannerElement() => _controlBanner;

        private TextBlock MakeCap(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeight.Bold };
            _captions.Add(t);
            return t;
        }

        private void SetTab(string key)
        {
            _activeTab = key;
            _tabAll.IsSelected = key == "All";
            _tabRisks.IsSelected = key == "Risks";
            _tabClean.IsSelected = key == "Clean";
            RebuildTable();
        }

        private void ToggleMonitor()
        {
            if (_monitor.IsRunning)
            {
                _monitor.Stop();
                StatusMessageChanged?.Invoke(this, "Real-time Folder Shield paused.");
            }
            else
            {
                _monitor.Start();
                StatusMessageChanged?.Invoke(
                    this,
                    _monitor.IsRunning
                        ? $"Real-time Folder Shield active on {_monitor.WatchedFolderCount} folder(s)."
                        : "No valid folders configured to monitor.");
            }
            UpdateStatusUi();
        }

        private async Task AddWatchedFolderAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFolder> folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select directory to protect in real time",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                string? path = folders[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path) && !_store.Settings.RealtimeWatchedFolders.Contains(path))
                {
                    _store.Settings.RealtimeWatchedFolders.Add(path);
                    _store.SaveSettings();
                    RefreshFolderChips();
                    if (_monitor.IsRunning) _monitor.Start();
                }
            }
        }

        private void RefreshFolderChips()
        {
            ThemePalette p = ThemeManager.Current;
            _foldersWrap.Children.Clear();

            foreach (string folder in _store.Settings.RealtimeWatchedFolders)
            {
                string captured = folder;
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center
                };

                row.Children.Add(SvgIcons.Create(SvgIcons.Folder, 14, p.AccentBrush));
                row.Children.Add(new TextBlock
                {
                    Text = captured,
                    FontSize = 12,
                    Foreground = p.TextPrimaryBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var remBtn = new ActionButton(string.Empty, SvgIcons.XMark, ActionButtonStyle.Surface, 22, 22, 5);
                ToolTip.SetTip(remBtn, "Stop watching this directory");
                remBtn.Clicked += (_, _) =>
                {
                    _store.Settings.RealtimeWatchedFolders.Remove(captured);
                    _store.SaveSettings();
                    RefreshFolderChips();
                    if (_monitor.IsRunning) _monitor.Start();
                };
                row.Children.Add(remBtn);

                var chip = new Border
                {
                    Background = p.SurfaceBrush,
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(11, 6),
                    Margin = new Thickness(0, 0, 8, 6),
                    Child = row
                };
                _foldersWrap.Children.Add(chip);
            }
        }

        private void OnEventLogged(object? sender, RealtimeEvent evt)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _events.Insert(0, evt);
                if (_events.Count > 300)
                {
                    _events.RemoveRange(300, _events.Count - 300);
                }

                UpdateTabCounts();
                if (MatchesTab(evt))
                {
                    AddEventRow(evt, insertTop: true);
                }
            });
        }

        private bool MatchesTab(RealtimeEvent e)
        {
            return _activeTab switch
            {
                "Risks" => e.Severity.HasValue || e.Quarantined,
                "Clean" => !e.Severity.HasValue && !e.Quarantined,
                _ => true
            };
        }

        private void UpdateTabCounts()
        {
            int risks = 0;
            int clean = 0;
            foreach (RealtimeEvent e in _events)
            {
                if (e.Severity.HasValue || e.Quarantined) risks++;
                else clean++;
            }
            _tabAll.SetCount(_events.Count);
            _tabRisks.SetCount(risks);
            _tabClean.SetCount(clean);
        }

        private void RebuildTable()
        {
            UpdateTabCounts();
            _eventsTable.ClearRows();
            foreach (RealtimeEvent e in _events)
            {
                if (MatchesTab(e))
                {
                    AddEventRow(e, insertTop: false);
                }
            }
        }

        private void AddEventRow(RealtimeEvent evt, bool insertTop)
        {
            ThemePalette p = ThemeManager.Current;
            Color badge = evt.Quarantined
                ? p.AccentSecondary
                : (evt.Severity.HasValue ? p.Danger : p.Success);
            string icon = evt.Quarantined
                ? SvgIcons.Quarantine
                : (evt.Severity.HasValue ? SvgIcons.ShieldAlert : SvgIcons.ShieldCheck);

            _eventsTable.AddRow(
                evt,
                new[]
                {
                    evt.Status.ToUpperInvariant(),
                    evt.TimestampLocal.ToString("HH:mm:ss"),
                    evt.EventType,
                    evt.FilePath,
                    evt.ActionTaken
                },
                badge,
                insertAtTop: insertTop,
                firstCellIconSvg: icon);
        }

        private void UpdateDetailPanel(RealtimeEvent? evt)
        {
            ThemePalette p = ThemeManager.Current;
            if (evt == null)
            {
                _detailBanner.Background = p.SurfaceAltBrush;
                _detailBanner.BorderBrush = p.BorderBrush;
                _detailIcon.Data = StreamGeometry.Parse(SvgIcons.ShieldCheck);
                _detailIcon.Foreground = p.AccentBrush;
                _detailHeadline.Text = "LIVE EVENT INSPECTOR";
                _detailSub.Text = "Click any event row on the left";
                _detailActionVal.Text = "Real-time inspections are read-only unless Auto-Quarantine Critical is enabled.";
                _detailMetaVal.Text = "—";
                _detailPathVal.Text = "—";
                _detailReasonVal.Text = "Select an event from the live log to view its binary format, file size, and check summary.";
                _revealBtn.IsActionEnabled = false;
                _quarantineBtn.IsActionEnabled = false;
                return;
            }

            Color tone = evt.Quarantined ? p.AccentSecondary : (evt.Severity.HasValue ? p.Danger : p.Success);
            _detailBanner.Background = new SolidColorBrush(Color.FromArgb(30, tone.R, tone.G, tone.B));
            _detailBanner.BorderBrush = new SolidColorBrush(Color.FromArgb(115, tone.R, tone.G, tone.B));
            _detailIcon.Data = StreamGeometry.Parse(evt.Quarantined ? SvgIcons.Quarantine : (evt.Severity.HasValue ? SvgIcons.ShieldAlert : SvgIcons.ShieldCheck));
            _detailIcon.Foreground = new SolidColorBrush(tone);
            _detailHeadline.Text = evt.Severity.HasValue ? $"RISK ALERT · {evt.RiskScore}/100" : (evt.Quarantined ? "QUARANTINED" : "VERIFIED CLEAN");
            _detailSub.Text = $"{evt.EventType} at {evt.TimestampLocal:HH:mm:ss} · {evt.RuleName}";

            _detailActionVal.Text = evt.ActionTaken;
            _detailMetaVal.Text = $"{evt.FileCategory} ({evt.BinaryFormat}) · {InspectedFileRecord.FormatBytes(evt.FileSizeBytes)}";
            _detailPathVal.Text = evt.FilePath;
            _detailReasonVal.Text = string.IsNullOrEmpty(evt.Sha256)
                ? evt.Detail
                : $"{evt.Detail}\n\nSHA-256: {evt.Sha256}";

            bool exists = File.Exists(evt.FilePath);
            _revealBtn.IsActionEnabled = exists;
            _quarantineBtn.IsActionEnabled = exists && !evt.Quarantined;
        }

        private async Task QuarantineSelectedEventAsync()
        {
            if (_selectedEvent == null || !File.Exists(_selectedEvent.FilePath)) return;

            _quarantine.QuarantineFile(
                _selectedEvent.FilePath,
                _selectedEvent.RuleName,
                _selectedEvent.Severity ?? ThreatSeverity.Medium,
                out string? err);

            if (!string.IsNullOrEmpty(err))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Quarantine Failed", err);
                return;
            }

            _selectedEvent.Quarantined = true;
            _selectedEvent.Status = "Quarantined";
            _selectedEvent.ActionTaken = "Isolated in encrypted Quarantine Vault (.qvault)";
            RebuildTable();
            UpdateDetailPanel(_selectedEvent);
            StatusMessageChanged?.Invoke(this, $"Quarantined '{_selectedEvent.FileName}'.");
        }

        private void UpdateStatusUi()
        {
            Dispatcher.UIThread.Post(() =>
            {
                ThemePalette p = ThemeManager.Current;
                _noiseSwitch.IsChecked = _store.Settings.FilterHarmlessCacheNoise;
                _autoQuarSwitch.IsChecked = _store.Settings.AutoQuarantineCriticalRealtime;

                if (_monitor.IsRunning)
                {
                    _toggleBtn.LabelText = "Pause Shield";
                    _toggleBtn.ButtonStyle = ActionButtonStyle.Danger;
                    _pulseDot.Background = p.SuccessBrush;
                    _statusBadge.Text = $"Active — Protecting {_monitor.WatchedFolderCount} directory(s)";
                    _statusBadge.Foreground = p.SuccessBrush;
                }
                else
                {
                    _toggleBtn.LabelText = "Enable Shield";
                    _toggleBtn.ButtonStyle = ActionButtonStyle.PrimaryBlue;
                    _pulseDot.Background = p.TextMutedBrush;
                    _statusBadge.Text = "Paused — Click Enable Shield to monitor live downloads & changes";
                    _statusBadge.Foreground = p.TextMutedBrush;
                }
            });
        }

        public override void OnNavigatedTo()
        {
            RefreshFolderChips();
            UpdateStatusUi();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;

            _controlBanner.Background = p.SurfaceBrush;
            _controlBanner.BorderBrush = p.BorderBrush;
            _noiseSwitchLabel.Foreground = p.TextSecondaryBrush;
            _autoQuarSwitchLabel.Foreground = p.TextSecondaryBrush;
            _noiseSwitch.UpdateAppearance();
            _autoQuarSwitch.UpdateAppearance();

            _foldersHeader.Foreground = p.TextPrimaryBrush;
            _addFolderBtn.RefreshColors();
            _toggleBtn.RefreshColors();
            _clearLogBtn.RefreshColors();

            _tabAll.RefreshAppearance();
            _tabRisks.RefreshAppearance();
            _tabClean.RefreshAppearance();

            _eventsTable.ApplyTheme(p);

            _detailCard.Background = p.SurfaceBrush;
            _detailCard.BorderBrush = p.BorderBrush;
            _detailHeadline.Foreground = p.TextPrimaryBrush;
            _detailSub.Foreground = p.TextMutedBrush;
            _detailActionVal.Foreground = p.TextPrimaryBrush;
            _detailMetaVal.Foreground = p.TextSecondaryBrush;
            _detailPathVal.Foreground = p.TextSecondaryBrush;
            _detailReasonVal.Foreground = p.TextSecondaryBrush;
            foreach (var c in _captions) c.Foreground = p.TextMutedBrush;

            _revealBtn.RefreshColors();
            _quarantineBtn.RefreshColors();

            RefreshFolderChips();
            UpdateStatusUi();
            UpdateDetailPanel(_selectedEvent);
        }
    }
}
