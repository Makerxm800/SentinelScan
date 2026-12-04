using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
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
        private readonly WebProtectionService _webProtection;
        private readonly ProcessInspectorService _processInspector;
        private readonly StartupInspectorService _startupInspector;
        private readonly FirewallInspectorService _firewallInspector;
        private readonly ShredderService _shredder;
        private readonly UpdateCheckerService _updateChecker;

        private readonly Border _headerBorder;
        private readonly Border _logoBadge;
        private readonly TextBlock _appTitleText;
        private readonly TextBlock _appSubtitleText;

        private readonly Border _shieldPill;
        private readonly Border _shieldDot;
        private readonly TextBlock _shieldPillText;
        private readonly ActionButton _updateHeaderBtn;
        private readonly ActionButton _settingsBtn;

        private readonly Border _topbarBorder;
        private readonly WrapPanel _topbarWrap;

        private readonly Border _sidebarBorder;
        private readonly StackPanel _sidebarStack;

        private readonly Border _bottomDockHost;
        private readonly Border _bottomDockPill;
        private readonly WrapPanel _bottomDockWrap;

        private readonly Border _contentHost;
        private readonly Border _animatedPageWrapper;
        private readonly Grid _modalOverlayHost;

        private readonly Border _statusBorder;
        private readonly TextBlock _statusLeftText;
        private readonly TextBlock _statusRightText;

        private readonly List<NavRailButton> _navButtons = new List<NavRailButton>();
        private readonly Dictionary<string, ThemedViewBase> _views = new Dictionary<string, ThemedViewBase>(StringComparer.OrdinalIgnoreCase);

        private readonly DashboardView _dashboardView;
        private readonly ScanView _scanView;
        private readonly WebShieldView _webShieldView;
        private readonly AboutView _aboutView;

        private string _activePageKey = string.Empty;

        public MainWindow()
        {
            UpdateCheckerService.CleanUpOldExecutableBackup();

            _store = new AppDataStore();
            ThemeManager.SetTheme(_store.Settings.ThemeName);

            _definitions = new DefinitionsService(_store);
            _quarantine = new QuarantineService(_store);
            _scanner = new HeuristicScannerService(_store, _definitions);
            _realtimeMonitor = new RealtimeMonitorService(_store, _scanner, _quarantine);
            _webProtection = new WebProtectionService(_store);
            _processInspector = new ProcessInspectorService();
            _startupInspector = new StartupInspectorService(_store);
            _firewallInspector = new FirewallInspectorService();
            _shredder = new ShredderService();
            _updateChecker = new UpdateCheckerService(_store);

            Title = $"SentinelScan v{UpdateCheckerService.CurrentVersionString}";
            Width = 1280;
            Height = 820;
            MinWidth = 1000;
            MinHeight = 650;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = AppIconLoader.GetWindowIcon();

            var shellGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("64,Auto,*,Auto,28")
            };

            // 1. Clean Top Header Bar (Theme & Layout moved strictly into Settings per user request!)
            var headerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                Margin = new Thickness(20, 0)
            };

            var brandRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            Bitmap? brandBitmap = AppIconLoader.GetBrandBitmap();
            if (brandBitmap != null)
            {
                _logoBadge = new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(10),
                    ClipToBounds = true,
                    Child = new Image
                    {
                        Source = brandBitmap,
                        Width = 40,
                        Height = 40,
                        Stretch = Stretch.UniformToFill
                    }
                };
            }
            else
            {
                _logoBadge = new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(10),
                    Child = SvgIcons.Create(SvgIcons.ShieldCheck, 21, Brushes.White)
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
                FontSize = 18.5,
                FontWeight = FontWeight.Bold
            };
            _appSubtitleText = new TextBlock
            {
                Text = $"v{UpdateCheckerService.CurrentVersionString} · file & web protection suite",
                FontSize = 11.5
            };
            brandTitles.Children.Add(_appTitleText);
            brandTitles.Children.Add(_appSubtitleText);

            brandRow.Children.Add(_logoBadge);
            brandRow.Children.Add(brandTitles);
            Grid.SetColumn(brandRow, 0);

            // Right Header: Live Protection Status Pill + Updates + Settings ONLY
            var rightHeaderControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center
            };

            _shieldDot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                VerticalAlignment = VerticalAlignment.Center
            };
            _shieldPillText = new TextBlock
            {
                Text = "File & Web Shield Active",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _shieldPill = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(17),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 0),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { _shieldDot, _shieldPillText }
                }
            };
            ToolTip.SetTip(_shieldPill, "Open Web & IP Shield");
            UiSafeClick.Attach(_shieldPill, (_, _) => { }, _ => NavigateTo("WebShield"));

            _updateHeaderBtn = new ActionButton("Updates", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 104, 36, 8);
            ToolTip.SetTip(_updateHeaderBtn, "Check & Install Updates");
            _updateHeaderBtn.Clicked += async (_, _) => await OpenInAppUpdateModalAsync();

            _settingsBtn = new ActionButton("Settings", SvgIcons.Gear, ActionButtonStyle.Surface, 108, 36, 8);
            ToolTip.SetTip(_settingsBtn, "Open Settings");
            _settingsBtn.Clicked += async (_, _) => await OpenInAppSettingsModalAsync();

            rightHeaderControls.Children.Add(_shieldPill);
            rightHeaderControls.Children.Add(_updateHeaderBtn);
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

            // 2. Optional Horizontal Topbar Navigation (chosen inside Settings -> Theme & Layout)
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

            // 3. Center Body Grid (Sidebar + Page Content)
            var bodyGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*")
            };

            _sidebarStack = new StackPanel
            {
                Margin = new Thickness(12, 12, 12, 12),
                Spacing = 3
            };
            var sidebarScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = _sidebarStack
            };
            _sidebarBorder = new Border
            {
                Width = 208,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Layoutable.WidthProperty,
                        Duration = TimeSpan.FromMilliseconds(180),
                        Easing = new CubicEaseOut()
                    }
                },
                Child = sidebarScroll
            };
            Grid.SetColumn(_sidebarBorder, 0);

            _animatedPageWrapper = new Border
            {
                Opacity = 1.0,
                RenderTransform = TransformOperations.Parse("translateY(0px)"),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(165),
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
                Child = _animatedPageWrapper
            };
            Grid.SetColumn(_contentHost, 1);

            bodyGrid.Children.Add(_sidebarBorder);
            bodyGrid.Children.Add(_contentHost);
            Grid.SetRow(bodyGrid, 2);

            // 4. Optional Bottom Floating Dock
            _bottomDockWrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _bottomDockPill = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6),
                Margin = new Thickness(18, 6, 18, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = _bottomDockWrap
            };
            _bottomDockHost = new Border
            {
                IsVisible = false,
                Child = _bottomDockPill
            };
            Grid.SetRow(_bottomDockHost, 3);

            // 5. Status Bar
            var statusGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(16, 0)
            };
            _statusLeftText = new TextBlock
            {
                Text = "Ready.",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusRightText = new TextBlock
            {
                Text = $"SentinelScan v{UpdateCheckerService.CurrentVersionString}",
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

            shellGrid.Children.Add(_headerBorder);
            shellGrid.Children.Add(_topbarBorder);
            shellGrid.Children.Add(bodyGrid);
            shellGrid.Children.Add(_bottomDockHost);
            shellGrid.Children.Add(_statusBorder);

            // Unified Single-Window Overlay Layer (renders Settings, Updates, Confirm & Info inside MainWindow!)
            _modalOverlayHost = new Grid { IsVisible = false };
            ModalDialog.AttachOverlayHost(_modalOverlayHost, this);

            var windowRootLayers = new Grid();
            windowRootLayers.Children.Add(shellGrid);
            windowRootLayers.Children.Add(_modalOverlayHost);

            Content = windowRootLayers;

            CreateNavigationButtons();

            // Views
            _dashboardView = new DashboardView(_store, _quarantine);
            _scanView = new ScanView(_store, _scanner, _quarantine, _definitions);
            _webShieldView = new WebShieldView(_store, _webProtection);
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
            _views["WebShield"] = _webShieldView;
            _views["Realtime"] = realtimeView;
            _views["Processes"] = processesView;
            _views["Quarantine"] = quarantineView;
            _views["Shredder"] = shredderView;
            _views["Startup"] = startupView;
            _views["Firewall"] = firewallView;
            _views["History"] = historyView;
            _views["Definitions"] = definitionsView;
            _views["About"] = _aboutView;

            // Cross-view events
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
            _dashboardView.CheckUpdatesRequested += async (_, _) => await OpenInAppUpdateModalAsync();

            _scanView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _scanView.LiveStatsUpdated += (_, stats) =>
                _dashboardView.UpdateStats(stats.Scanned, stats.Findings, stats.Critical);

            _webShieldView.StatusMessageChanged += (_, msg) =>
            {
                SetStatusText(msg);
                RefreshShieldHeaderPill();
            };
            _webShieldView.ScanProcessBinaryRequested += (_, exePath) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(exePath);
            };

            _webProtection.ThreatConnectionDetected += (_, entry) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    SetStatusText($"Web Shield alert: {entry.ProcessName} connected to suspicious endpoint {entry.RemoteIp}:{entry.RemotePort}");
                    RefreshShieldHeaderPill();
                });
            };

            realtimeView.StatusMessageChanged += (_, msg) =>
            {
                SetStatusText(msg);
                RefreshShieldHeaderPill();
            };
            _realtimeMonitor.StatusChanged += (_, _) => Dispatcher.UIThread.Post(RefreshShieldHeaderPill);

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
            _aboutView.OpenUpdateOverlayRequested += async (_, _) => await OpenInAppUpdateModalAsync();

            ThemeManager.ThemeChanged += OnGlobalThemeChanged;
            Opened += OnWindowOpened;
            Closed += OnWindowClosed;

            ApplyLayoutMode(_store.Settings.Layout);
            ApplyShellTheme(ThemeManager.Current);
            NavigateTo("Dashboard");
        }

        private async void OnWindowOpened(object? sender, EventArgs e)
        {
            if (_store.Settings.AutoStartRealtimeShield && !_realtimeMonitor.IsRunning)
            {
                _realtimeMonitor.Start();
            }

            if (_store.Settings.EnableWebProtection && !_webProtection.IsMonitoring)
            {
                _webProtection.StartMonitoring();
            }

            RefreshShieldHeaderPill();

            if (_realtimeMonitor.IsRunning || _webProtection.IsMonitoring)
            {
                SetStatusText("Active protection online — Folder Shield & Web IP Monitor running.");
            }

            if (_store.Settings.CheckUpdatesOnStartup)
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync();
                await _aboutView.ApplyUpdateResultAsync(res);
                if (res.State == UpdateState.UpdateAvailable)
                {
                    _updateHeaderBtn.LabelText = $"Update v{res.LatestVersion}";
                    _updateHeaderBtn.ButtonStyle = ActionButtonStyle.PrimaryBlue;
                    _updateHeaderBtn.RefreshColors();
                    SetStatusText($"Update v{res.LatestVersion} ready — click 'Update v{res.LatestVersion}' in the header to install.");
                }
            }
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            _realtimeMonitor.Dispose();
            _webProtection.Dispose();
            ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
        }

        private void CreateNavigationButtons()
        {
            (string Key, string Title, string IconSvg)[] specs =
            {
                ("Dashboard", "Dashboard", SvgIcons.Dashboard),
                ("Scan", "File Scan", SvgIcons.Scan),
                ("WebShield", "Web Shield", SvgIcons.Globe),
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
                _ = OpenInAppSettingsModalAsync();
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
                _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(6px)");
                _animatedPageWrapper.Child = view;

                Dispatcher.UIThread.Post(() =>
                {
                    _animatedPageWrapper.Opacity = 1.0;
                    _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(0px)");
                });
            }

            view.OnNavigatedTo();
        }

        private async Task OpenInAppSettingsModalAsync()
        {
            await ModalDialog.ShowCustomOverlayAsync<bool>(
                close =>
                {
                    var panel = new SettingsModalPanel(_store, _realtimeMonitor, _webProtection, close);
                    panel.SettingsApplied += (_, _) =>
                    {
                        ApplyLayoutMode(_store.Settings.Layout);
                        _webShieldView.UpdateToggleVisuals();
                        RefreshShieldHeaderPill();
                        SetStatusText("Settings saved and applied.");
                    };
                    panel.CheckUpdatesRequested += async (_, _) => await OpenInAppUpdateModalAsync();
                    return panel;
                },
                cancelDefault: false,
                closeOnBackdropClick: false);
        }

        private async Task OpenInAppUpdateModalAsync()
        {
            UpdateCheckResult? result = await ModalDialog.ShowCustomOverlayAsync<UpdateCheckResult?>(
                close => new UpdateModalPanel(_updateChecker, close),
                cancelDefault: null,
                closeOnBackdropClick: false);

            if (result != null)
            {
                await _aboutView.ApplyUpdateResultAsync(result);
            }
        }

        private void RefreshShieldHeaderPill()
        {
            ThemePalette p = ThemeManager.Current;
            bool fileOn = _realtimeMonitor.IsRunning;
            bool webOn = _webProtection.IsMonitoring;

            Color tone;
            string label;
            if (fileOn && webOn)
            {
                tone = p.Success;
                label = "File & Web Shield On";
            }
            else if (fileOn || webOn)
            {
                tone = p.Warning;
                label = fileOn ? "Folder Shield Only" : "Web Shield Only";
            }
            else
            {
                tone = p.Danger;
                label = "Shields Paused";
            }

            _shieldDot.Background = new SolidColorBrush(tone);
            _shieldPillText.Text = label;
            _shieldPillText.Foreground = p.TextPrimaryBrush;
            _shieldPill.Background = new SolidColorBrush(Color.FromArgb(28, tone.R, tone.G, tone.B));
            _shieldPill.BorderBrush = new SolidColorBrush(Color.FromArgb(110, tone.R, tone.G, tone.B));
        }

        private void ApplyLayoutMode(LayoutMode mode)
        {
            _sidebarStack.Children.Clear();
            _topbarWrap.Children.Clear();
            _bottomDockWrap.Children.Clear();

            _topbarBorder.IsVisible = false;
            _sidebarBorder.IsVisible = false;
            _bottomDockHost.IsVisible = false;

            switch (mode)
            {
                case LayoutMode.Topbar:
                    _topbarBorder.IsVisible = true;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = true;
                        btn.Margin = new Thickness(0, 0, 5, 4);
                        _topbarWrap.Children.Add(btn);
                    }
                    break;

                case LayoutMode.BottomDock:
                    _bottomDockHost.IsVisible = true;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = true;
                        btn.Margin = new Thickness(3, 2);
                        _bottomDockWrap.Children.Add(btn);
                    }
                    break;

                case LayoutMode.Compact:
                    _sidebarBorder.IsVisible = true;
                    _sidebarBorder.Width = 70;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsHorizontalBar = false;
                        btn.IsCompact = true;
                        btn.Margin = new Thickness(0);
                        _sidebarStack.Children.Add(btn);
                    }
                    break;

                default:
                    _sidebarBorder.IsVisible = true;
                    _sidebarBorder.Width = 208;
                    foreach (NavRailButton btn in _navButtons)
                    {
                        btn.IsCompact = false;
                        btn.IsHorizontalBar = false;
                        btn.Margin = new Thickness(0);
                        _sidebarStack.Children.Add(btn);
                    }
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

            RefreshShieldHeaderPill();
            _updateHeaderBtn.RefreshColors();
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
