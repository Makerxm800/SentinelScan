using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class SettingsPopupWindow : Window
    {
        private readonly AppDataStore _store;
        private readonly RealtimeMonitorService _realtimeMonitor;

        private readonly Border _outerShell;
        private readonly Border _leftNavPane;
        private readonly Border _footerBar;
        private readonly TextBlock _headerTitle;
        private readonly TextBlock _headerSub;

        private readonly List<NavRailButton> _tabButtons = new List<NavRailButton>();
        private readonly Border _pageHost;

        private readonly Control _protectionPage;
        private readonly Control _scannerPage;
        private readonly Control _appearancePage;
        private readonly Control _exclusionsPage;

        // Toggles that make 100% real-world antivirus sense
        private readonly SettingToggleCard _autoStartRealtimeToggle;
        private readonly SettingToggleCard _autoQuarantineToggle;
        private readonly SettingToggleCard _filterCacheNoiseToggle;

        private readonly SettingToggleCard _inspectHeadersToggle;
        private readonly SettingToggleCard _detectSpoofingToggle;
        private readonly SettingToggleCard _detectEntropyToggle;
        private readonly SettingToggleCard _scanHiddenToggle;

        private readonly ComboBox _sensitivityPresetCombo;
        private readonly ComboBox _maxFileSizeCombo;

        private readonly ComboBox _themeCombo;
        private readonly List<LayoutPickerPopup.LayoutChoiceCard> _layoutCards = new List<LayoutPickerPopup.LayoutChoiceCard>();
        private LayoutMode _selectedLayout;

        private readonly SettingToggleCard _checkUpdatesStartupToggle;
        private readonly ListBox _exclusionsList;
        private readonly List<string> _workingExclusions = new List<string>();

        private readonly List<TextBlock> _sectionTitles = new List<TextBlock>();
        private readonly List<TextBlock> _sectionCaptions = new List<TextBlock>();
        private readonly List<ActionButton> _buttons = new List<ActionButton>();

        public event EventHandler? SettingsSaved;
        public event EventHandler? CheckUpdatesRequested;

        public SettingsPopupWindow(AppDataStore store, RealtimeMonitorService realtimeMonitor)
        {
            _store = store;
            _realtimeMonitor = realtimeMonitor;
            _selectedLayout = _store.Settings.Layout;

            Title = "SentinelScan Settings";
            Icon = AppIconLoader.GetWindowIcon();
            Width = 820;
            Height = 640;
            MinWidth = 740;
            MinHeight = 560;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            // Build all toggle cards first
            _autoStartRealtimeToggle = new SettingToggleCard(
                "Real-Time Folder Shield on Launch",
                "Automatically monitor your Downloads, Desktop, and custom folders in the background whenever SentinelScan opens.",
                SvgIcons.Realtime,
                _store.Settings.AutoStartRealtimeShield);

            _autoQuarantineToggle = new SettingToggleCard(
                "Auto-Quarantine Critical Threats",
                "Immediately isolate files matching critical malware hashes or ransomware artifacts into encrypted .qvault storage.",
                SvgIcons.Quarantine,
                _store.Settings.AutoQuarantineCriticalRealtime);

            _filterCacheNoiseToggle = new SettingToggleCard(
                "Smart Cache & Temp Churn Filter",
                "Ignore harmless app history/cache lock files (.tmp, .sp0, .etl, browser partial locks) so your Real-Time log stays clean.",
                SvgIcons.ShieldCheck,
                _store.Settings.FilterHarmlessCacheNoise);

            _inspectHeadersToggle = new SettingToggleCard(
                "Deep Binary Header Verification (PE & Mach-O)",
                "Read raw MZ/PE (Windows) and Mach-O (macOS) magic headers inside every file to catch executables disguised as PDFs or images.",
                SvgIcons.Microscope,
                _store.Settings.InspectExecutableHeaders);

            _detectSpoofingToggle = new SettingToggleCard(
                "Extension Masquerade & Unicode Spoofing Shield",
                "Detect deceptive double extensions (e.g., invoice.pdf.exe) and hidden Right-to-Left Override (U+202E) filename tricks.",
                SvgIcons.ShieldAlert,
                _store.Settings.DetectExtensionSpoofing);

            _detectEntropyToggle = new SettingToggleCard(
                "Packed & Encrypted Payload Heuristics (Entropy)",
                "Flag compiled executables with abnormally high byte randomness typical of malware crypters, packers, and obfuscators.",
                SvgIcons.Scan,
                _store.Settings.DetectHighEntropyBinaries);

            _scanHiddenToggle = new SettingToggleCard(
                "Inspect Hidden Files & Dot-Directories",
                "Include OS-hidden files and hidden folders during Quick, Deep, and Custom heuristic scans.",
                SvgIcons.Folder,
                _store.Settings.ScanHiddenFiles);

            _checkUpdatesStartupToggle = new SettingToggleCard(
                "Check for SentinelScan Updates on Launch",
                "Silently check GitHub Releases at startup and notify you in the status bar when a newer standalone build is available.",
                SvgIcons.UpdateArrows,
                _store.Settings.CheckUpdatesOnStartup);

            _sensitivityPresetCombo = new ComboBox
            {
                Width = 290,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[]
                {
                    "Strict — Flag entropy ≥ 6.95 (Maximum caution)",
                    "Balanced — Flag entropy ≥ 7.25 (Recommended)",
                    "Relaxed — Flag entropy ≥ 7.55 (Fewer packer alerts)"
                }
            };

            _maxFileSizeCombo = new ComboBox
            {
                Width = 240,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[]
                {
                    "32 MB (Fastest)",
                    "64 MB (Standard)",
                    "128 MB (Recommended)",
                    "256 MB (Large installers)",
                    "512 MB (Deep archive inspection)"
                }
            };

            _themeCombo = new ComboBox
            {
                Width = 240,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = ThemeManager.ThemeNames
            };
            _themeCombo.SelectionChanged += (_, _) =>
            {
                if (_themeCombo.SelectedItem is string tName)
                {
                    ThemeManager.SetTheme(tName);
                    ApplyPopupTheme(ThemeManager.Current);
                }
            };

            _exclusionsList = new ListBox
            {
                Height = 145,
                CornerRadius = new CornerRadius(8)
            };

            _protectionPage = BuildProtectionPage();
            _scannerPage = BuildScannerPage();
            _appearancePage = BuildAppearancePage();
            _exclusionsPage = BuildExclusionsPage();

            // Popup Shell Layout
            var mainGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*,Auto")
            };

            // Top Popup Header
            var topBar = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                Margin = new Thickness(22, 16, 18, 14)
            };

            var gearBadge = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 12, 0),
                Child = SvgIcons.Create(SvgIcons.Gear, 19, Brushes.White)
            };
            gearBadge.Background = ThemeManager.Current.AccentBrush;
            Grid.SetColumn(gearBadge, 0);

            var titleStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            _headerTitle = new TextBlock
            {
                Text = "SentinelScan Preferences",
                FontSize = 18,
                FontWeight = FontWeight.Bold
            };
            _headerSub = new TextBlock
            {
                Text = "Configure real-time protection shields, heuristic sensitivity, interface layout, and scan exclusions.",
                FontSize = 12
            };
            titleStack.Children.Add(_headerTitle);
            titleStack.Children.Add(_headerSub);
            Grid.SetColumn(titleStack, 1);

            var closeXBtn = new ActionButton(string.Empty, SvgIcons.XMark, ActionButtonStyle.Surface, 34, 34, 8);
            closeXBtn.Clicked += (_, _) => Close();
            _buttons.Add(closeXBtn);
            Grid.SetColumn(closeXBtn, 2);

            topBar.Children.Add(gearBadge);
            topBar.Children.Add(titleStack);
            topBar.Children.Add(closeXBtn);
            Grid.SetRow(topBar, 0);

            // Center Split: Category Sidebar + Page Host
            var bodyGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("210,*")
            };

            var navStack = new StackPanel
            {
                Margin = new Thickness(12, 8, 12, 12),
                Spacing = 5
            };

            (string Key, string Label, string Icon)[] tabs =
            {
                ("Protection", "Protection & Shield", SvgIcons.ShieldCheck),
                ("Scanner", "Heuristic Engine", SvgIcons.Microscope),
                ("Appearance", "Theme & Layout", SvgIcons.LayoutSidebar),
                ("Exclusions", "Exclusions & Updates", SvgIcons.Folder)
            };

            foreach (var t in tabs)
            {
                var navBtn = new NavRailButton(t.Key, t.Label, t.Icon);
                navBtn.Selected += (_, key) => SwitchPopupTab(key);
                _tabButtons.Add(navBtn);
                navStack.Children.Add(navBtn);
            }

            _leftNavPane = new Border
            {
                BorderThickness = new Thickness(0, 1, 1, 0),
                Child = navStack
            };
            Grid.SetColumn(_leftNavPane, 0);

            _pageHost = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 18, 22, 16),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(150),
                        Easing = new CubicEaseOut()
                    }
                }
            };
            Grid.SetColumn(_pageHost, 1);

            bodyGrid.Children.Add(_leftNavPane);
            bodyGrid.Children.Add(_pageHost);
            Grid.SetRow(bodyGrid, 1);

            // Footer Bar
            var footerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                Margin = new Thickness(20, 12)
            };

            var checkUpdBtn = new ActionButton("Check for Updates", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 174, 38, 8);
            checkUpdBtn.Clicked += (_, _) =>
            {
                CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);
                Close();
            };
            _buttons.Add(checkUpdBtn);
            Grid.SetColumn(checkUpdBtn, 0);

            var cancelBtn = new ActionButton("Cancel", null, ActionButtonStyle.Surface, 104, 38, 8)
            {
                Margin = new Thickness(0, 0, 10, 0)
            };
            cancelBtn.Clicked += (_, _) =>
            {
                // Restore saved theme if user cancelled theme preview
                ThemeManager.SetTheme(_store.Settings.ThemeName);
                Close();
            };
            _buttons.Add(cancelBtn);
            Grid.SetColumn(cancelBtn, 2);

            var saveBtn = new ActionButton("Save & Apply", SvgIcons.CheckCircle, ActionButtonStyle.PrimaryBlue, 152, 38, 8);
            saveBtn.Clicked += (_, _) => SaveAndClose();
            _buttons.Add(saveBtn);
            Grid.SetColumn(saveBtn, 3);

            footerGrid.Children.Add(checkUpdBtn);
            footerGrid.Children.Add(cancelBtn);
            footerGrid.Children.Add(saveBtn);

            _footerBar = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = footerGrid
            };
            Grid.SetRow(_footerBar, 2);

            mainGrid.Children.Add(topBar);
            mainGrid.Children.Add(bodyGrid);
            mainGrid.Children.Add(_footerBar);

            _outerShell = new Border
            {
                BorderThickness = new Thickness(1),
                Opacity = 0.0,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = TransformOperations.Parse("scale(0.96, 0.96)"),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(185),
                        Easing = new CubicEaseOut()
                    },
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(195),
                        Easing = new CubicEaseOut()
                    }
                },
                Child = mainGrid
            };

            Content = _outerShell;

            LoadCurrentSettingsIntoUi();
            SwitchPopupTab("Protection");
            ApplyPopupTheme(ThemeManager.Current);

            Opened += (_, _) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _outerShell.Opacity = 1.0;
                    _outerShell.RenderTransform = TransformOperations.Parse("scale(1, 1)");
                });
            };
        }

        private Control BuildProtectionPage()
        {
            var stack = new StackPanel { Spacing = 12 };
            stack.Children.Add(MakeSectionHeader(
                "Real-Time Protection & Quarantine Response",
                "Control how SentinelScan monitors live file downloads and handles critical threat detections."));
            stack.Children.Add(_autoStartRealtimeToggle);
            stack.Children.Add(_autoQuarantineToggle);
            stack.Children.Add(_filterCacheNoiseToggle);
            return new ScrollViewer { Content = stack };
        }

        private Control BuildScannerPage()
        {
            var stack = new StackPanel { Spacing = 11 };
            stack.Children.Add(MakeSectionHeader(
                "Offline Heuristic Analysis Modules",
                "Each protection layer runs locally on your machine with zero file uploads."));
            stack.Children.Add(_inspectHeadersToggle);
            stack.Children.Add(_detectSpoofingToggle);
            stack.Children.Add(_detectEntropyToggle);
            stack.Children.Add(_scanHiddenToggle);

            var tuningRow = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 6, 0, 0)
            };

            var entCol = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 20, 8) };
            var entLbl = new TextBlock { Text = "Packer / Entropy Sensitivity", FontSize = 12.5, FontWeight = FontWeight.SemiBold };
            _sectionTitles.Add(entLbl);
            entCol.Children.Add(entLbl);
            entCol.Children.Add(_sensitivityPresetCombo);

            var sizeCol = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 0, 8) };
            var sizeLbl = new TextBlock { Text = "Max Single-File Scan Size", FontSize = 12.5, FontWeight = FontWeight.SemiBold };
            _sectionTitles.Add(sizeLbl);
            sizeCol.Children.Add(sizeLbl);
            sizeCol.Children.Add(_maxFileSizeCombo);

            tuningRow.Children.Add(entCol);
            tuningRow.Children.Add(sizeCol);
            stack.Children.Add(tuningRow);

            return new ScrollViewer { Content = stack };
        }

        private Control BuildAppearancePage()
        {
            var stack = new StackPanel { Spacing = 14 };
            stack.Children.Add(MakeSectionHeader(
                "Color Theme & Navigation Menu Layout",
                "Preview color palettes instantly and pick where navigation menus appear."));

            var themeRow = new StackPanel { Spacing = 6 };
            var themeLbl = new TextBlock { Text = "Color Theme Palette", FontSize = 12.5, FontWeight = FontWeight.SemiBold };
            _sectionTitles.Add(themeLbl);
            themeRow.Children.Add(themeLbl);
            themeRow.Children.Add(_themeCombo);
            stack.Children.Add(themeRow);

            var layoutLbl = new TextBlock
            {
                Text = "Menu Bar Position",
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 4, 0, 0)
            };
            _sectionTitles.Add(layoutLbl);
            stack.Children.Add(layoutLbl);

            (LayoutMode Mode, string Title, string Desc, string Icon)[] specs =
            {
                (LayoutMode.Sidebar, "Left Sidebar (Full)", "Vertical left rail showing both icons and page names", SvgIcons.LayoutSidebar),
                (LayoutMode.Compact, "Compact Rail (Icons Only)", "Slim left icon rail with hover tooltips for wider tables", SvgIcons.LayoutCompact),
                (LayoutMode.Topbar, "Top Navigation Bar", "Horizontal tab strip placed directly below the app header", SvgIcons.LayoutTopbar),
                (LayoutMode.BottomDock, "Bottom Floating Dock", "Centered floating pill bar anchored above the status bar", SvgIcons.LayoutBottomDock)
            };

            var cardsStack = new StackPanel { Spacing = 8 };
            foreach (var s in specs)
            {
                var card = new LayoutPickerPopup.LayoutChoiceCard(s.Mode, s.Title, s.Desc, s.Icon);
                card.Selected += (_, mode) =>
                {
                    _selectedLayout = mode;
                    foreach (var c in _layoutCards)
                    {
                        c.SetActive(c.Mode == mode);
                    }
                };
                _layoutCards.Add(card);
                cardsStack.Children.Add(card);
            }
            stack.Children.Add(cardsStack);

            return new ScrollViewer { Content = stack };
        }

        private Control BuildExclusionsPage()
        {
            var stack = new StackPanel { Spacing = 14 };
            stack.Children.Add(MakeSectionHeader(
                "Excluded Folders & Startup Update Checks",
                "Directories listed below are skipped during Quick, Deep, and Custom scans."));

            var exclGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(_exclusionsList, 0);

            var exclBtnStack = new StackPanel { Spacing = 10, Margin = new Thickness(12, 0, 0, 0) };
            var addBtn = new ActionButton("Add Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 150, 36, 8);
            addBtn.Clicked += async (_, _) => await AddExcludedFolderAsync();
            _buttons.Add(addBtn);

            var remBtn = new ActionButton("Remove Selected", null, ActionButtonStyle.Surface, 150, 36, 8);
            remBtn.Clicked += (_, _) =>
            {
                if (_exclusionsList.SelectedItem is string sel)
                {
                    _workingExclusions.Remove(sel);
                    RefreshExclusionsList();
                }
            };
            _buttons.Add(remBtn);

            exclBtnStack.Children.Add(addBtn);
            exclBtnStack.Children.Add(remBtn);
            Grid.SetColumn(exclBtnStack, 1);

            exclGrid.Children.Add(_exclusionsList);
            exclGrid.Children.Add(exclBtnStack);
            stack.Children.Add(exclGrid);

            stack.Children.Add(_checkUpdatesStartupToggle);
            return new ScrollViewer { Content = stack };
        }

        private StackPanel MakeSectionHeader(string title, string caption)
        {
            var sp = new StackPanel { Spacing = 3, Margin = new Thickness(0, 0, 0, 4) };
            var t = new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.Bold };
            var c = new TextBlock { Text = caption, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            _sectionTitles.Add(t);
            _sectionCaptions.Add(c);
            sp.Children.Add(t);
            sp.Children.Add(c);
            return sp;
        }

        private void SwitchPopupTab(string key)
        {
            foreach (var btn in _tabButtons)
            {
                btn.IsSelected = string.Equals(btn.PageKey, key, StringComparison.OrdinalIgnoreCase);
            }

            _pageHost.Opacity = 0.35;
            _pageHost.Child = key switch
            {
                "Scanner" => _scannerPage,
                "Appearance" => _appearancePage,
                "Exclusions" => _exclusionsPage,
                _ => _protectionPage
            };
            Dispatcher.UIThread.Post(() => _pageHost.Opacity = 1.0);
        }

        private void LoadCurrentSettingsIntoUi()
        {
            AppSettings s = _store.Settings;
            _themeCombo.SelectedItem = ThemeManager.GetPalette(s.ThemeName).Name;
            _selectedLayout = s.Layout;
            foreach (var c in _layoutCards)
            {
                c.SetActive(c.Mode == _selectedLayout);
            }

            _sensitivityPresetCombo.SelectedIndex = s.HighEntropyThreshold <= 7.05
                ? 0
                : (s.HighEntropyThreshold >= 7.45 ? 2 : 1);

            _maxFileSizeCombo.SelectedIndex = s.MaxScanFileSizeMb switch
            {
                <= 32 => 0,
                <= 64 => 1,
                <= 128 => 2,
                <= 256 => 3,
                _ => 4
            };

            _workingExclusions.Clear();
            _workingExclusions.AddRange(s.ExcludedDirectories);
            RefreshExclusionsList();
        }

        private void RefreshExclusionsList()
        {
            _exclusionsList.ItemsSource = null;
            _exclusionsList.ItemsSource = new List<string>(_workingExclusions);
        }

        private async Task AddExcludedFolderAsync()
        {
            IReadOnlyList<IStorageFolder> picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select folder to skip during scans",
                AllowMultiple = false
            });

            if (picked.Count > 0)
            {
                string? path = picked[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path) && !_workingExclusions.Contains(path))
                {
                    _workingExclusions.Add(path);
                    RefreshExclusionsList();
                }
            }
        }

        private void SaveAndClose()
        {
            AppSettings s = _store.Settings;
            s.ThemeName = Convert.ToString(_themeCombo.SelectedItem) ?? "Midnight";
            s.Layout = _selectedLayout;

            s.AutoStartRealtimeShield = _autoStartRealtimeToggle.IsChecked;
            s.AutoQuarantineCriticalRealtime = _autoQuarantineToggle.IsChecked;
            s.FilterHarmlessCacheNoise = _filterCacheNoiseToggle.IsChecked;

            s.InspectExecutableHeaders = _inspectHeadersToggle.IsChecked;
            s.DetectExtensionSpoofing = _detectSpoofingToggle.IsChecked;
            s.DetectHighEntropyBinaries = _detectEntropyToggle.IsChecked;
            s.ScanHiddenFiles = _scanHiddenToggle.IsChecked;
            s.CheckUpdatesOnStartup = _checkUpdatesStartupToggle.IsChecked;

            s.HighEntropyThreshold = _sensitivityPresetCombo.SelectedIndex switch
            {
                0 => 6.95,
                2 => 7.55,
                _ => 7.25
            };

            s.MaxScanFileSizeMb = _maxFileSizeCombo.SelectedIndex switch
            {
                0 => 32,
                1 => 64,
                2 => 128,
                3 => 256,
                _ => 512
            };

            s.ExcludedDirectories.Clear();
            s.ExcludedDirectories.AddRange(_workingExclusions);

            _store.SaveSettings();
            ThemeManager.SetTheme(s.ThemeName);

            if (s.AutoStartRealtimeShield && !_realtimeMonitor.IsRunning)
            {
                _realtimeMonitor.Start();
            }

            SettingsSaved?.Invoke(this, EventArgs.Empty);
            Close();
        }

        private void ApplyPopupTheme(ThemePalette p)
        {
            Background = p.BgPrimaryBrush;
            _outerShell.Background = p.BgPrimaryBrush;
            _outerShell.BorderBrush = p.BorderBrush;

            _leftNavPane.Background = p.BgSidebarBrush;
            _leftNavPane.BorderBrush = p.BorderBrush;
            _pageHost.Background = p.SurfaceBrush;
            _pageHost.BorderBrush = p.BorderBrush;

            _footerBar.Background = p.BgHeaderBrush;
            _footerBar.BorderBrush = p.BorderBrush;

            _headerTitle.Foreground = p.TextPrimaryBrush;
            _headerSub.Foreground = p.TextMutedBrush;

            _exclusionsList.Background = p.SurfaceAltBrush;
            _exclusionsList.BorderBrush = p.BorderBrush;

            foreach (var t in _sectionTitles) t.Foreground = p.TextPrimaryBrush;
            foreach (var c in _sectionCaptions) c.Foreground = p.TextMutedBrush;
            foreach (var nav in _tabButtons) nav.RefreshAppearance();
            foreach (var b in _buttons) b.RefreshColors();
            foreach (var lc in _layoutCards) lc.RefreshColors();

            _autoStartRealtimeToggle.ApplyTheme(p);
            _autoQuarantineToggle.ApplyTheme(p);
            _filterCacheNoiseToggle.ApplyTheme(p);
            _inspectHeadersToggle.ApplyTheme(p);
            _detectSpoofingToggle.ApplyTheme(p);
            _detectEntropyToggle.ApplyTheme(p);
            _scanHiddenToggle.ApplyTheme(p);
            _checkUpdatesStartupToggle.ApplyTheme(p);
        }
    }
}
