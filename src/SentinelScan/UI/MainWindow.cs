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
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
        private readonly NotificationService _notifications;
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
        private readonly Border _shieldPill;
        private readonly Border _shieldDot;
        private readonly TextBlock _shieldPillText;
        private readonly TextBlock _brandTitle;
        private readonly TextBlock _brandSub;
        private readonly CircleIconButton _infoBtn;
        private readonly CircleIconButton _settingsBtn;
        private readonly WindowControlButton _minBtn;
        private readonly WindowControlButton _maxBtn;
        private readonly WindowControlButton _closeBtn;

        private readonly Border _sidebarBorder;
        private readonly StackPanel _sidebarStack;
        private bool _sidebarCompact;

        private readonly Border _contentHost;
        private readonly Border _animatedPageWrapper;
        private readonly StackPanel _toastStackHost;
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

            _notifications = new NotificationService(_store);
            _definitions = new DefinitionsService(_store);
            _quarantine = new QuarantineService(_store);
            _scanner = new HeuristicScannerService(_store, _definitions, _quarantine);
            _realtimeMonitor = new RealtimeMonitorService(_store, _scanner, _quarantine, _notifications);
            _webProtection = new WebProtectionService(_store, _notifications);
            _processInspector = new ProcessInspectorService(_store);
            _startupInspector = new StartupInspectorService(_store);
            _firewallInspector = new FirewallInspectorService();
            _shredder = new ShredderService();
            _updateChecker = new UpdateCheckerService(_store, _notifications);

            _notifications.ToastDispatched += OnToastDispatched;

            Title = $"SentinelScan v{UpdateCheckerService.CurrentVersionString}";
            Width = 1280;
            Height = 820;
            MinWidth = 1000;
            MinHeight = 650;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = AppIconLoader.GetWindowIcon();
            // Custom window chrome: ONE set of remade − □ × controls in the
            // header, frame/titlebar follows theme, no native double set.
            // macOS keeps its native traffic lights (also one set only).
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = -1;
            ExtendClientAreaChromeHints = Avalonia.Platform.ExtendClientAreaChromeHints.NoChrome;

            var shellGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("56,*,28")
            };

            // 1. Header: brand left; shield status + Info + circular gear
            // (Settings) right. Updates live in Settings -> Updates only.
            var headerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                Margin = new Thickness(OperatingSystem.IsMacOS() ? 84 : 20, 0, 0, 0)
            };

            _brandTitle = new TextBlock
            {
                Text = "SentinelScan",
                FontSize = 16,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _brandSub = new TextBlock
            {
                Text = $"v{UpdateCheckerService.CurrentVersionString}" + (_store.IsPortable ? " · Portable" : string.Empty),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 2, 0, 0)
            };
            var brandRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { _brandTitle, _brandSub }
            };
            Grid.SetColumn(brandRow, 0);
            headerGrid.Children.Add(brandRow);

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
                Text = "File & Web Shield On",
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

            _infoBtn = new CircleIconButton(SvgIcons.About, "About SentinelScan — in Settings");
            _infoBtn.Clicked += async (_, _) => await OpenInAppSettingsModalAsync("About");

            _settingsBtn = new CircleIconButton(SvgIcons.Gear, "Settings", 36, rotateIconOnHover: true);
            _settingsBtn.Clicked += async (_, _) => await OpenInAppSettingsModalAsync();

            rightHeaderControls.Children.Add(_shieldPill);
            rightHeaderControls.Children.Add(_infoBtn);
            rightHeaderControls.Children.Add(_settingsBtn);
            rightHeaderControls.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(rightHeaderControls, 1);

            headerGrid.Children.Add(rightHeaderControls);

            // Remade window controls: − minimize, □ maximize/restore,
            // × typed two-line close. Flush top-right like Windows.
            _minBtn = new WindowControlButton(WindowGlyphKind.Minimize);
            _maxBtn = new WindowControlButton(WindowGlyphKind.Maximize);
            _closeBtn = new WindowControlButton(WindowGlyphKind.Close);
            _minBtn.Clicked += (_, _) => WindowState = WindowState.Minimized;
            _maxBtn.Clicked += (_, _) => ToggleMaximize();
            _closeBtn.Clicked += (_, _) => Close();
            var windowControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top,
                IsVisible = !OperatingSystem.IsMacOS(),
                Children = { _minBtn, _maxBtn, _closeBtn }
            };
            Grid.SetColumn(windowControls, 2);
            headerGrid.Children.Add(windowControls);

            _headerBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = headerGrid
            };
            Grid.SetRow(_headerBorder, 0);

            // 2. Body: ONE primary navigation (left sidebar) + page content.
            // The sidebar collapses to an icon rail on narrow windows only.
            var bodyGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*")
            };

            _sidebarStack = new StackPanel
            {
                Margin = new Thickness(12, 12, 12, 12),
                Spacing = 3
            };
            var sidebarScroll = UiFactory.ApplySmoothScroll(new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = _sidebarStack
            });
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
            Grid.SetRow(bodyGrid, 1);

            // 3. Status Bar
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
            Grid.SetRow(_statusBorder, 2);

            shellGrid.Children.Add(_headerBorder);
            shellGrid.Children.Add(bodyGrid);
            shellGrid.Children.Add(_statusBorder);

            // In-App Real-Time Notification Toast Stack (Bottom-Right non-blocking overlay)
            _toastStackHost = new StackPanel
            {
                Spacing = 10,
                Width = 370,
                Margin = new Thickness(0, 68, 22, 42),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = true
            };

            // Unified Single-Window Overlay Layer (renders Settings, Updates, Confirm & Info inside MainWindow!)
            _modalOverlayHost = new Grid { IsVisible = false };
            ModalDialog.AttachOverlayHost(_modalOverlayHost, this);

            var windowRootLayers = new Grid();
            windowRootLayers.Children.Add(shellGrid);
            windowRootLayers.Children.Add(_toastStackHost);
            windowRootLayers.Children.Add(_modalOverlayHost);

            Content = windowRootLayers;

            CreateNavigationButtons();

            // Views
            _dashboardView = new DashboardView(_store, _quarantine, _realtimeMonitor, _webProtection);
            _scanView = new ScanView(_store, _scanner, _quarantine, _definitions, _notifications);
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

            // Register all 12 views (About page is now Info)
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
            _views["Info"] = _aboutView;
            _views["About"] = _aboutView; // legacy key alias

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

            _scanView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _scanView.LiveStatsUpdated += (_, stats) =>
                _dashboardView.UpdateStats(stats.Scanned, stats.Findings, stats.Critical);

            _webShieldView.StatusMessageChanged += (_, msg) =>
            {
                SetStatusText(msg);
                RefreshShieldHeaderPill();
                _dashboardView.RefreshProtectionCards();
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
            _webProtection.SecurityAlertRaised += (_, alertMsg) =>
            {
                Dispatcher.UIThread.Post(() => SetStatusText(alertMsg));
            };

            realtimeView.StatusMessageChanged += (_, msg) =>
            {
                SetStatusText(msg);
                RefreshShieldHeaderPill();
                _dashboardView.RefreshProtectionCards();
            };
            _realtimeMonitor.StatusChanged += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                RefreshShieldHeaderPill();
                _dashboardView.RefreshProtectionCards();
            });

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

            _headerBorder.PointerPressed += OnHeaderPointerPressed;
            PropertyChanged += (_, e) =>
            {
                if (e.Property == WindowStateProperty)
                {
                    _maxBtn.SetKind(WindowState == WindowState.Maximized
                        ? WindowGlyphKind.Restore
                        : WindowGlyphKind.Maximize);
                }
            };
            ThemeManager.ThemeChanged += OnGlobalThemeChanged;
            SizeChanged += (_, e) =>
            {
                bool compact = e.NewSize.Width < 1080;
                if (compact != _sidebarCompact)
                {
                    _sidebarCompact = compact;
                    ApplyNavigation();
                }
            };
            Opened += OnWindowOpened;
            Closed += OnWindowClosed;

            ApplyNavigation();
            ApplyShellTheme(ThemeManager.Current);
            NavigateTo("Dashboard");
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }
            // Don't drag when pressing interactive header controls.
            Avalonia.Visual? v = e.Source as Avalonia.Visual;
            while (v != null && v != _headerBorder)
            {
                if (v is CircleIconButton || v is WindowControlButton || v is CloseButton)
                {
                    return;
                }
                if (v == _shieldPill)
                {
                    return;
                }
                v = v.GetVisualParent();
            }
            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                e.Handled = true;
                return;
            }
            if (WindowState != WindowState.Maximized)
            {
                BeginMoveDrag(e);
            }
        }

        private void OnToastDispatched(object? sender, NotificationPayload payload)
        {
            Dispatcher.UIThread.Post(async () =>
            {
                ThemePalette p = ThemeManager.Current;
                Color tone = payload.Tone switch
                {
                    NotificationTone.Danger => p.Danger,
                    NotificationTone.Warning => p.Warning,
                    NotificationTone.Success => p.Success,
                    _ => p.Accent
                };

                string iconSvg = payload.Tone switch
                {
                    NotificationTone.Danger => SvgIcons.ShieldAlert,
                    NotificationTone.Warning => SvgIcons.WarningTriangle,
                    NotificationTone.Success => SvgIcons.ShieldCheck,
                    _ => SvgIcons.Bell
                };

                var iconBadge = new Border
                {
                    Width = 34,
                    Height = 34,
                    CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(Color.FromArgb(44, tone.R, tone.G, tone.B)),
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 2, 11, 0),
                    Child = SvgIcons.Create(iconSvg, 17, new SolidColorBrush(tone))
                };

                var titleBlock = new TextBlock
                {
                    Text = payload.Title,
                    FontSize = 13,
                    FontWeight = FontWeight.Bold,
                    Foreground = p.TextPrimaryBrush,
                    TextWrapping = TextWrapping.Wrap
                };
                var msgBlock = new TextBlock
                {
                    Text = payload.Message,
                    FontSize = 11.5,
                    Foreground = p.TextSecondaryBrush,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 16
                };

                Border? toastCard = null;
                var dismissBtn = new CloseButton(28)
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(8, 0, 0, 0)
                };

                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
                };
                Grid.SetColumn(iconBadge, 0);
                var txtStack = new StackPanel { Spacing = 3, Children = { titleBlock, msgBlock } };
                Grid.SetColumn(txtStack, 1);
                Grid.SetColumn(dismissBtn, 2);
                row.Children.Add(iconBadge);
                row.Children.Add(txtStack);
                row.Children.Add(dismissBtn);

                toastCard = new Border
                {
                    Background = p.SurfaceBrush,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(140, tone.R, tone.G, tone.B)),
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(13, 11),
                    Opacity = 0,
                    RenderTransform = TransformOperations.Parse("translateX(24px)"),
                    BoxShadow = new BoxShadows(new BoxShadow
                    {
                        OffsetX = 0,
                        OffsetY = 8,
                        Blur = 24,
                        Color = Color.FromArgb(145, 0, 0, 0)
                    }),
                    Transitions = new Transitions
                    {
                        new DoubleTransition
                        {
                            Property = Visual.OpacityProperty,
                            Duration = TimeSpan.FromMilliseconds(180),
                            Easing = new CubicEaseOut()
                        },
                        new TransformOperationsTransition
                        {
                            Property = Visual.RenderTransformProperty,
                            Duration = TimeSpan.FromMilliseconds(200),
                            Easing = new CubicEaseOut()
                        }
                    },
                    Child = row
                };

                bool removed = false;
                void DismissToast()
                {
                    if (removed || toastCard == null) return;
                    removed = true;
                    _toastStackHost.Children.Remove(toastCard);
                }

                dismissBtn.Clicked += (_, _) => DismissToast();

                // Repeated notices replace the same toast instead of stacking.
                string toastKey = payload.Title + "\n" + payload.Message;
                toastCard.Tag = toastKey;
                for (int i = _toastStackHost.Children.Count - 1; i >= 0; i--)
                {
                    if (_toastStackHost.Children[i] is Border existing &&
                        string.Equals(existing.Tag as string, toastKey, StringComparison.Ordinal))
                    {
                        _toastStackHost.Children.RemoveAt(i);
                    }
                }
                while (_toastStackHost.Children.Count >= 3)
                {
                    _toastStackHost.Children.RemoveAt(0);
                }
                _toastStackHost.Children.Add(toastCard);

                await Task.Yield();
                toastCard.Opacity = 1.0;
                toastCard.RenderTransform = TransformOperations.Parse("translateX(0px)");

                await Task.Delay(5200);
                if (!removed && toastCard != null)
                {
                    toastCard.Opacity = 0;
                    toastCard.RenderTransform = TransformOperations.Parse("translateX(20px)");
                    await Task.Delay(200);
                    DismissToast();
                }
            });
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
            _dashboardView.RefreshProtectionCards();

            if (_realtimeMonitor.IsRunning || _webProtection.IsMonitoring)
            {
                SetStatusText("Active protection online — Folder Shield & Web IP Monitor running.");
            }

            ApplyProofHooks();

            if (_store.Settings.CheckUpdatesOnStartup)
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync();
                _aboutView.ApplyUpdateResult(res);
                if (res.State == UpdateState.UpdateAvailable)
                {
                    _settingsBtn.ShowBadge = true;
                    SetStatusText($"Update v{res.LatestVersion} ready — open Settings (gear) -> Updates to install.");
                }
            }
        }

        /// <summary>
        /// Screenshot/video proof hooks, active only when the
        /// SENTINELSCAN_PROOF_* env vars are set (never in normal use):
        /// PAGE=Scan|Info|..., SETTINGS=Appearance|Updates|Storage|...,
        /// SCAN=quick|deep with SCAN_TARGET=&lt;folder&gt;.
        /// </summary>
        private void ApplyProofHooks()
        {
            string? page = Environment.GetEnvironmentVariable("SENTINELSCAN_PROOF_PAGE");
            if (!string.IsNullOrWhiteSpace(page))
            {
                NavigateTo(page.Trim());
            }

            string? scan = Environment.GetEnvironmentVariable("SENTINELSCAN_PROOF_SCAN");
            string? scanTarget = Environment.GetEnvironmentVariable("SENTINELSCAN_PROOF_SCAN_TARGET");
            if (!string.IsNullOrWhiteSpace(scan) && !string.IsNullOrWhiteSpace(scanTarget))
            {
                NavigateTo("Scan");
                if (string.Equals(scan.Trim(), "deep", StringComparison.OrdinalIgnoreCase))
                {
                    _scanView.StartProofScan(ScanModeType.Deep, scanTarget.Trim());
                }
                else
                {
                    _scanView.StartProofScan(ScanModeType.Quick, scanTarget.Trim());
                }
            }

            string? hover = Environment.GetEnvironmentVariable("SENTINELSCAN_PROOF_HOVER");
            if (string.Equals(hover, "close", StringComparison.OrdinalIgnoreCase))
            {
                // Proof only: show window X mid line-animation, red hover.
                Dispatcher.UIThread.Post(async () =>
                {
                    await Task.Delay(600);
                    _closeBtn.SimulateHoverForProof();
                });
            }

            string? settings = Environment.GetEnvironmentVariable("SENTINELSCAN_PROOF_SETTINGS");
            if (!string.IsNullOrWhiteSpace(settings))
            {
                string section = settings.Trim();
                Dispatcher.UIThread.Post(async () =>
                {
                    await Task.Delay(350);
                    await OpenInAppSettingsModalAsync(section);
                });
            }
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            _notifications.ToastDispatched -= OnToastDispatched;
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
                ("Definitions", "Definitions", SvgIcons.Definitions)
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
            if (string.Equals(pageKey, "Info", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pageKey, "About", StringComparison.OrdinalIgnoreCase))
            {
                // About lives in Settings, not a tab.
                _ = OpenInAppSettingsModalAsync("About");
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
                // Slide-in only: never fade the page to invisible, so a
                // busy UI thread (running scan) can never leave a blank page.
                _animatedPageWrapper.Opacity = 1.0;
                _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(6px)");
                _animatedPageWrapper.Child = view;

                Dispatcher.UIThread.Post(() =>
                {
                    _animatedPageWrapper.RenderTransform = TransformOperations.Parse("translateY(0px)");
                }, DispatcherPriority.Render);
            }

            view.OnNavigatedTo();
        }

        private async Task OpenInAppSettingsModalAsync(string? initialSection = null)
        {
            await ModalDialog.ShowCustomOverlayAsync<bool>(
                close =>
                {
                    var panel = new SettingsModalPanel(_store, _realtimeMonitor, _webProtection, close, _notifications);
                    if (!string.IsNullOrWhiteSpace(initialSection))
                    {
                        panel.SelectCategory(initialSection);
                    }
                    panel.SettingsApplied += (_, _) =>
                    {
                        _webShieldView.UpdateToggleVisuals();
                        _dashboardView.RefreshProtectionCards();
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
                _aboutView.ApplyUpdateResult(result);
                if (result.State != UpdateState.UpdateAvailable)
                {
                    _settingsBtn.ShowBadge = false;
                }
            }
        }

        private void RefreshShieldHeaderPill()
        {
            ThemePalette p = ThemeManager.Current;
            bool fileOn = _realtimeMonitor.IsRunning;
            bool webOn = _webProtection.IsMonitoring;
            bool playMode = _store.Settings.ProtectionPlayMode;

            Color tone;
            string label;
            if (fileOn && webOn)
            {
                tone = p.Success;
                label = playMode ? "Shields On · Play Mode" : "File & Web Shield On";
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

        /// <summary>
        /// The ONE primary navigation: left sidebar with icon + label and an
        /// animated selected indicator. On narrow windows it collapses to a
        /// compact icon rail (same nav, not a second one). Views are kept
        /// alive, so state — including a running scan — survives switches.
        /// </summary>
        private void ApplyNavigation()
        {
            _sidebarStack.Children.Clear();
            _sidebarBorder.Width = _sidebarCompact ? 70 : 208;
            foreach (NavRailButton btn in _navButtons)
            {
                btn.IsCompact = _sidebarCompact;
                btn.Margin = new Thickness(0);
                _sidebarStack.Children.Add(btn);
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
                // Device theme follows the OS live; named themes pin the
                // variant so Fluent popups/menus match (no white flash).
                Application.Current.RequestedThemeVariant =
                    string.Equals(ThemeManager.SelectedName, "Device", StringComparison.OrdinalIgnoreCase)
                        ? ThemeVariant.Default
                        : (p.IsLight ? ThemeVariant.Light : ThemeVariant.Dark);
            }

            Background = p.BgPrimaryBrush;
            _headerBorder.Background = p.BgHeaderBrush;
            _headerBorder.BorderBrush = p.BorderBrush;

            _sidebarBorder.Background = p.BgSidebarBrush;
            _sidebarBorder.BorderBrush = p.BorderBrush;
            _contentHost.Background = p.BgPrimaryBrush;
            _brandTitle.Foreground = p.TextPrimaryBrush;
            _brandSub.Foreground = p.TextMutedBrush;

            _statusBorder.Background = p.BgStatusBrush;
            _statusBorder.BorderBrush = p.BorderBrush;
            _statusLeftText.Foreground = p.TextMutedBrush;
            _statusRightText.Foreground = p.TextMutedBrush;

            RefreshShieldHeaderPill();
            _infoBtn.RefreshColors();
            _settingsBtn.RefreshColors();
            _minBtn.RefreshColors();
            _maxBtn.RefreshColors();
            _closeBtn.RefreshColors();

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
