using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;
using SentinelScan.UI.Views;

namespace SentinelScan.UI
{
    public sealed class MainWindow : Window
    {
        private readonly AppDataStore _store;
        private readonly DefinitionsService _definitions;
        private readonly QuarantineService _quarantine;
        private readonly HeuristicScannerService _scanner;
        private readonly RealtimeMonitorService _realtimeMonitor;
        private readonly ProcessInspectorService _processInspector;
        private readonly StartupInspectorService _startupInspector;
        private readonly FirewallInspectorService _firewallInspector;
        private readonly ShredderService _shredder;
        private readonly UpdateCheckerService _updateChecker;

        private readonly Border _headerBorder;
        private readonly Border _logoBadge;
        private readonly TextBlock _appTitleText;
        private readonly TextBlock _appSubtitleText;
        private readonly ComboBox _themeCombo;
        private readonly ActionButton _updateHeaderBtn;
        private readonly ActionButton _layoutBtn;
        private readonly Flyout _layoutFlyout;
        private readonly ActionButton _settingsBtn;

        private readonly Border _sidebarBorder;
        private readonly StackPanel _sidebarStack;
        private readonly Border _topbarBorder;
        private readonly WrapPanel _topbarWrap;
        private readonly Border _bottomDockHost;
        private readonly Border _bottomDockPill;
        private readonly WrapPanel _bottomDockWrap;

        private readonly Border _contentHost;
        private readonly Border _animatedPageWrapper;

        private readonly Border _statusBorder;
        private readonly TextBlock _statusLeftText;
        private readonly TextBlock _statusRightText;

        private readonly List<NavRailButton> _navButtons = new List<NavRailButton>();
        private readonly Dictionary<string, ThemedViewBase> _views = new Dictionary<string, ThemedViewBase>(StringComparer.OrdinalIgnoreCase);

        private readonly DashboardView _dashboardView;
        private readonly ScanView _scanView;
        private readonly AboutView _aboutView;

        private string _activePageKey = string.Empty;
        private bool _suppressThemeComboEvent;

        public MainWindow()
        {
            _store = new AppDataStore();
            _definitions = new DefinitionsService(_store);
            _quarantine = new QuarantineService(_store);
            _scanner = new HeuristicScannerService(_store, _definitions, _quarantine);
            _realtimeMonitor = new RealtimeMonitorService(_store, _scanner, _quarantine);
            _processInspector = new ProcessInspectorService();
            _startupInspector = new StartupInspectorService(_store);
            _firewallInspector = new FirewallInspectorService();
            _shredder = new ShredderService();
            _updateChecker = new UpdateCheckerService(_store);

            ThemeManager.SetTheme(_store.Settings.ThemeName);

            Title = $"SentinelScan v{UpdateCheckerService.CurrentVersionString}";
            Icon = AppIconLoader.GetWindowIcon();
            Width = 1320;
            Height = 848;
            MinWidth = 1080;
            MinHeight = 690;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var rootGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("68,Auto,*,Auto,28")
            };

            // 1. Header Bar
            var headerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                Margin = new Thickness(20, 0)
            };

            var brandRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 13,
                VerticalAlignment = VerticalAlignment.Center
            };

            Bitmap? brandBitmap = AppIconLoader.GetBrandBitmap();
            if (brandBitmap != null)
            {
                _logoBadge = new Border
                {
                    Width = 42,
                    Height = 42,
                    CornerRadius = new CornerRadius(10),
                    ClipToBounds = true,
                    Child = new Image
                    {
                        Source = brandBitmap,
                        Width = 42,
                        Height = 42,
                        Stretch = Stretch.UniformToFill
                    }
                };
            }
            else
            {
                _logoBadge = new Border
                {
                    Width = 42,
                    Height = 42,
                    CornerRadius = new CornerRadius(10),
                    Child = SvgIcons.Create(SvgIcons.ShieldCheck, 22, Brushes.White)
                };
            }

            var brandTitles = new StackPanel
            {
                Spacing = 1,
                VerticalAlignment = VerticalAlignment.Center
            };
            _appTitleText = new TextBlock
            {
                Text = "SentinelScan",
                FontSize = 19,
                FontWeight = FontWeight.Bold
            };
            _appSubtitleText = new TextBlock
            {
                Text = $"v{UpdateCheckerService.CurrentVersionString} · offline heuristic security suite",
                FontSize = 11.5
            };
            brandTitles.Children.Add(_appTitleText);
            brandTitles.Children.Add(_appSubtitleText);

            brandRow.Children.Add(_logoBadge);
            brandRow.Children.Add(brandTitles);
            Grid.SetColumn(brandRow, 0);

            var rightHeaderControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };

            _themeCombo = new ComboBox
            {
                Width = 148,
                Height = 36,
                CornerRadius = new CornerRadius(8),
                ItemsSource = ThemeManager.ThemeNames,
                SelectedItem = ThemeManager.Current.Name
            };
            _themeCombo.SelectionChanged += (_, _) =>
            {
                if (_suppressThemeComboEvent) return;
                if (_themeCombo.SelectedItem is string selectedTheme)
                {
                    _store.Settings.ThemeName = selectedTheme;
                    _store.SaveSettings();
                    ThemeManager.SetTheme(selectedTheme);
                }
            };

            _updateHeaderBtn = new ActionButton(string.Empty, SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 38, 36, 8);
            ToolTip.SetTip(_updateHeaderBtn, "Check for Updates");
            _updateHeaderBtn.Clicked += async (_, _) => await TriggerInteractiveUpdateCheckAsync();

            _layoutBtn = new ActionButton("Layout", SvgIcons.LayoutSidebar, ActionButtonStyle.Surface, 94, 36, 8);
            ToolTip.SetTip(_layoutBtn, "Choose navigation menu layout (Sidebar, Compact Rail, Top Bar, Bottom Dock)");
            _layoutFlyout = LayoutPickerPopup.Create(
                () => _store.Settings.Layout,
                chosen =>
                {
                    _store.Settings.Layout = chosen;
                    _store.SaveSettings();
                    ApplyLayoutMode(chosen);
                });
            FlyoutBase.SetAttachedFlyout(_layoutBtn, _layoutFlyout);
            _layoutBtn.Clicked += (_, _) => FlyoutBase.ShowAttachedFlyout(_layoutBtn);

            _settingsBtn = new ActionButton("Settings", SvgIcons.Gear, ActionButtonStyle.Surface, 106, 36, 8);
            ToolTip.SetTip(_settingsBtn, "Open Settings Popup");
            _settingsBtn.Clicked += async (_, _) => await OpenSettingsPopupAsync();

            rightHeaderControls.Children.Add(_themeCombo);
            rightHeaderControls.Children.Add(_updateHeaderBtn);
            rightHeaderControls.Children.Add(_layoutBtn);
            rightHeaderControls.Children.Add(_settingsBtn);
            Grid.SetColumn(rightHeaderControls, 2);

            headerGrid.Children.Add(brandRow);
            headerGrid.Children.Add(rightHeaderControls);

            _headerBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = headerGrid
            };
            Grid.SetRow(_headerBorder, 0);

            // 2. Optional Horizontal Topbar Navigation
            _topbarWrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(16, 6)
            };
            _topbarBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                IsVisible = false,
                Child = _topbarWrap
            };
            Grid.SetRow(_topbarBorder, 1);

            // 3. Body Grid (Left Sidebar + Smooth Animated Content Host)
            var bodyGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*")
            };

            _sidebarStack = new StackPanel
            {
                Margin = new Thickness(10, 14),
                Spacing = 4
            };
            _sidebarBorder = new Border
            {
                Width = 212,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Child = new ScrollViewer { Content = _sidebarStack }
            };
            Grid.SetColumn(_sidebarBorder, 0);

            _animatedPageWrapper = new Border
            {
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(175),
                        Easing = new CubicEaseOut()
                    },
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(185),
                        Easing = new CubicEaseOut()
                    }
                }
            };

            _contentHost = new Border
            {
                ClipToBounds = true,
                Child = _animatedPageWrapper
            };
            Grid.SetColumn(_contentHost, 1);

            bodyGrid.Children.Add(_sidebarBorder);
            bodyGrid.Children.Add(_contentHost);
            Grid.SetRow(bodyGrid, 2);

            // 4. Optional Bottom Floating Dock Navigation
            _bottomDockWrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _bottomDockPill = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5),
                Margin = new Thickness(16, 4, 16, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = _bottomDockWrap
            };
            _bottomDockHost = new Border
            {
                IsVisible = false,
                Child = _bottomDockPill
            };
            Grid.SetRow(_bottomDockHost, 3);

            // 5. Bottom Status Bar
            var statusGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(14, 0)
            };
            _statusLeftText = new TextBlock
            {
                Text = "Ready.",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusRightText = new TextBlock
            {
                Text = "Layout: Left Sidebar",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_statusLeftText, 0);
            Grid.SetColumn(_statusRightText, 1);
            statusGrid.Children.Add(_statusLeftText);
            statusGrid.Children.Add(_statusRightText);

            _statusBorder = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = statusGrid
            };
            Grid.SetRow(_statusBorder, 4);

            rootGrid.Children.Add(_headerBorder);
            rootGrid.Children.Add(_topbarBorder);
            rootGrid.Children.Add(bodyGrid);
            rootGrid.Children.Add(_bottomDockHost);
            rootGrid.Children.Add(_statusBorder);

            Content = rootGrid;

            CreateNavigationButtons();

            // Views (Settings is now a modal popup window rather than a tab!)
            _dashboardView = new DashboardView(_store, _quarantine);
            _scanView = new ScanView(_store, _scanner, _quarantine, _definitions);
            var realtimeView = new RealtimeView(_store, _realtimeMonitor, _quarantine);
            var processesView = new ProcessesView(_processInspector);
            var quarantineView = new QuarantineView(_quarantine);
            var shredderView = new ShredderView(_shredder);
            var startupView = new StartupView(_startupInspector);
            var firewallView = new FirewallView(_firewallInspector);
            var historyView = new HistoryView(_store);
            var definitionsView = new DefinitionsView(_definitions);
            _aboutView = new AboutView(_store, _updateChecker);

            _views["Dashboard"] = _dashboardView;
            _views["Scan"] = _scanView;
            _views["Realtime"] = realtimeView;
            _views["Processes"] = processesView;
            _views["Quarantine"] = quarantineView;
            _views["Shredder"] = shredderView;
            _views["Startup"] = startupView;
            _views["Firewall"] = firewallView;
            _views["History"] = historyView;
            _views["Definitions"] = definitionsView;
            _views["About"] = _aboutView;

            // Wire cross-view events
            _dashboardView.StartScanModeRequested += (_, mode) =>
            {
                NavigateTo("Scan");
                _scanView.StartModeScan(mode);
            };
            _dashboardView.StartPathScanRequested += (_, path) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(path);
            };
            _dashboardView.NavigateRequested += (_, key) => NavigateTo(key);
            _dashboardView.CheckUpdatesRequested += async (_, _) => await TriggerInteractiveUpdateCheckAsync();

            _scanView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _scanView.LiveStatsUpdated += (_, stats) =>
                _dashboardView.UpdateStats(stats.Scanned, stats.Findings, stats.Critical);

            realtimeView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            processesView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            processesView.ScanBinaryRequested += (_, exePath) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(exePath);
            };

            quarantineView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            shredderView.StatusMessageChanged += (_, msg) => SetStatusText(msg);

            startupView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            startupView.ScanTargetRequested += (_, path) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(path);
            };

            firewallView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            historyView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            definitionsView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _aboutView.StatusMessageChanged += (_, msg) => SetStatusText(msg);

            ThemeManager.ThemeChanged += OnGlobalThemeChanged;
            Opened += OnWindowOpened;
            Closed += OnWindowClosed;

            ApplyShellTheme(ThemeManager.Current);
            ApplyLayoutMode(_store.Settings.Layout);
            NavigateTo("Dashboard");
        }

        private async void OnWindowOpened(object? sender, EventArgs e)
        {
            if (_store.Settings.AutoStartRealtimeShield && !_realtimeMonitor.IsRunning)
            {
                _realtimeMonitor.Start();
                if (_realtimeMonitor.IsRunning)
                {
                    SetStatusText($"Real-time Folder Shield active — protecting {_realtimeMonitor.WatchedFolderCount} folder(s).");
                }
            }

            if (_store.Settings.CheckUpdatesOnStartup)
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync();
                await _aboutView.ApplyUpdateResultAsync(res, showPopup: false);
                if (res.State == UpdateState.UpdateAvailable)
                {
                    SetStatusText($"Update available: v{res.LatestVersion} — open About to download.");
                }
            }
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            _realtimeMonitor.Dispose();
            ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
        }

        private void CreateNavigationButtons()
        {
            (string Key, string Title, string IconSvg)[] specs =
            {
                ("Dashboard", "Dashboard", SvgIcons.Dashboard),
                ("Scan", "Scan", SvgIcons.Scan),
                ("Realtime", "Real-time", SvgIcons.Realtime),
                ("Processes", "Processes", SvgIcons.Processes),
                ("Quarantine", "Quarantine", SvgIcons.Quarantine),
                ("Shredder", "Shredder", SvgIcons.Shredder),
                ("Startup", "Startup", SvgIcons.Startup),
                ("Firewall", "Firewall", SvgIcons.Firewall),
                ("History", "History", SvgIcons.History),
                ("Definitions", "Definitions", SvgIcons.Definitions),
                ("About", "About", SvgIcons.About)
            };

            foreach (var s in specs)
            {
                var btn = new NavRailButton(s.Key, s.Title, s.IconSvg);
                btn.Selected += (_, pageKey) => NavigateTo(pageKey);
                _navButtons.Add(btn);
            }
        }

        public void NavigateTo(string pageKey)
        {
            if (string.Equals(pageKey, "Settings", StringComparison.OrdinalIgnoreCase))
            {
                _ = OpenSettingsPopupAsync();
                return;
            }

            if (!_views.TryGetValue(pageKey, out ThemedViewBase? view))
            {
                return;
            }

            foreach (NavRailButton btn in _navButtons)
            {
                btn.IsSelected = string.Equals(btn.PageKey, pageKey, StringComparison.OrdinalIgnoreCase);
            }

            if (!string.Equals(_activePageKey, pageKey, StringComparison.OrdinalIgnoreCase) || _animatedPageWrapper.Child == null)
            {
                _activePageKey = pageKey;
                _animatedPageWrapper.Opacity = 0.0;
                _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(7px)");
                _animatedPageWrapper.Child = view;

                Dispatcher.UIThread.Post(() =>
                {
                    _animatedPageWrapper.Opacity = 1.0;
                    _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(0px)");
                });
            }

            view.OnNavigatedTo();
        }

        private async Task OpenSettingsPopupAsync()
        {
            var popup = new SettingsPopupWindow(_store, _realtimeMonitor);
            popup.SettingsSaved += (_, _) =>
            {
                ApplyLayoutMode(_store.Settings.Layout);
                SetStatusText("Settings saved and applied.");
            };
            popup.CheckUpdatesRequested += async (_, _) => await TriggerInteractiveUpdateCheckAsync();
            await popup.ShowDialog(this);
        }

        private async Task TriggerInteractiveUpdateCheckAsync()
        {
            NavigateTo("About");
            await _aboutView.RunUpdateCheckAsync(showPopup: true);
        }

        private void ApplyLayoutMode(LayoutMode mode)
        {
            _sidebarStack.Children.Clear();
            _topbarWrap.Children.Clear();
            _bottomDockWrap.Children.Clear();

            _sidebarBorder.IsVisible = false;
            _topbarBorder.IsVisible = false;
            _bottomDockHost.IsVisible = false;

            switch (mode)
            {
                case LayoutMode.Topbar:
                    _topbarBorder.IsVisible = true;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = true;
                        btn.Margin = new Thickness(0, 0, 6, 3);
                        _topbarWrap.Children.Add(btn);
                    }
                    _statusRightText.Text = "Layout: Top Tab Bar";
                    break;

                case LayoutMode.BottomDock:
                    _bottomDockHost.IsVisible = true;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = true;
                        btn.Margin = new Thickness(2, 0);
                        _bottomDockWrap.Children.Add(btn);
                    }
                    _statusRightText.Text = "Layout: Bottom Dock";
                    break;

                case LayoutMode.Compact:
                    _sidebarBorder.IsVisible = true;
                    _sidebarBorder.Width = 68;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = true;
                        btn.IsHorizontalBar = false;
                        btn.Margin = new Thickness(0);
                        _sidebarStack.Children.Add(btn);
                    }
                    _statusRightText.Text = "Layout: Compact Rail";
                    break;

                default:
                    _sidebarBorder.IsVisible = true;
                    _sidebarBorder.Width = 212;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = false;
                        btn.Margin = new Thickness(0);
                        _sidebarStack.Children.Add(btn);
                    }
                    _statusRightText.Text = "Layout: Left Sidebar";
                    break;
            }
        }

        private void SetStatusText(string message)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _statusLeftText.Text = string.IsNullOrWhiteSpace(message) ? "Ready." : message;
            });
        }

        private void OnGlobalThemeChanged(object? sender, EventArgs e)
        {
            ApplyShellTheme(ThemeManager.Current);
        }

        private void ApplyShellTheme(ThemePalette p)
        {
            if (Application.Current != null)
            {
                Application.Current.RequestedThemeVariant = p.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
            }

            _suppressThemeComboEvent = true;
            _themeCombo.SelectedItem = p.Name;
            _suppressThemeComboEvent = false;

            Background = p.BgPrimaryBrush;
            _headerBorder.Background = p.BgHeaderBrush;
            _headerBorder.BorderBrush = p.BorderBrush;
            if (AppIconLoader.GetBrandBitmap() == null)
            {
                _logoBadge.Background = p.AccentBrush;
            }
            _appTitleText.Foreground = p.TextPrimaryBrush;
            _appSubtitleText.Foreground = p.TextMutedBrush;

            _sidebarBorder.Background = p.BgSidebarBrush;
            _sidebarBorder.BorderBrush = p.BorderBrush;
            _topbarBorder.Background = p.BgSidebarBrush;
            _topbarBorder.BorderBrush = p.BorderBrush;
            _bottomDockHost.Background = p.BgPrimaryBrush;
            _bottomDockPill.Background = p.SurfaceBrush;
            _bottomDockPill.BorderBrush = p.BorderBrush;
            _contentHost.Background = p.BgPrimaryBrush;

            _statusBorder.Background = p.BgStatusBrush;
            _statusBorder.BorderBrush = p.BorderBrush;
            _statusLeftText.Foreground = p.TextMutedBrush;
            _statusRightText.Foreground = p.TextMutedBrush;

            _updateHeaderBtn.RefreshColors();
            _layoutBtn.RefreshColors();
            _settingsBtn.RefreshColors();

            foreach (NavRailButton btn in _navButtons)
            {
                btn.RefreshAppearance();
            }

            foreach (ThemedViewBase view in _views.Values)
            {
                view.ApplyTheme(p);
            }
        }
    }
}
