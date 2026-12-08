using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    /// <summary>
    /// Sleek single-window in-app Settings modal overlay card.
    /// Renders directly inside MainWindow's overlay layer (zero second taskbar windows or OS titlebar chrome).
    /// </summary>
    public sealed class SettingsModalPanel : Border
    {
        private readonly AppDataStore _store;
        private readonly RealtimeMonitorService _realtimeMonitor;
        private readonly WebProtectionService _webProtection;
        private readonly NotificationService? _notifications;
        private readonly Action<bool> _closeModal;

        private readonly string _originalThemeName;
        private LayoutMode _selectedLayout;

        private readonly Border _sidebarBorder;
        private readonly Border _footerBorder;
        private readonly Border _pageHost;
        private readonly TextBlock _headerTitle;
        private readonly TextBlock _headerSub;

        private readonly List<NavRailButton> _catButtons = new List<NavRailButton>();
        private readonly List<LayoutChoiceCard> _layoutCards = new List<LayoutChoiceCard>();
        private readonly List<ActionButton> _buttons = new List<ActionButton>();
        private readonly List<TextBlock> _headings = new List<TextBlock>();
        private readonly List<TextBlock> _captions = new List<TextBlock>();

        // Core Toggles
        private readonly SettingToggleCard _realtimeShieldToggle;
        private readonly SettingToggleCard _webShieldToggle;
        private readonly SettingToggleCard _autoQuarantineToggle;
        private readonly SettingToggleCard _cacheFilterToggle;
        private readonly SettingToggleCard _inspectHeadersToggle;
        private readonly SettingToggleCard _detectSpoofingToggle;
        private readonly SettingToggleCard _detectPackedToggle;
        private readonly SettingToggleCard _scanHiddenToggle;
        private readonly SettingToggleCard _checkUpdatesStartupToggle;

        // Malwarebytes-style Advanced Protections
        private readonly SettingToggleCard _bruteForceToggle;
        private readonly SettingToggleCard _tamperToggle;
        private readonly SettingToggleCard _malwarePupToggle;
        private readonly SettingToggleCard _advancedScriptToggle;
        private readonly SettingToggleCard _ransomwareToggle;
        private readonly SettingToggleCard _exploitToggle;
        private readonly SettingToggleCard _emailAttachmentsToggle;
        private readonly SettingToggleCard _protectedAppsToggle;
        private readonly SettingToggleCard _advancedSettingsToggle;
        private readonly SettingToggleCard _playModeToggle;
        private readonly SettingToggleCard _webcamToggle;

        // Real Notifications
        private readonly SettingToggleCard _realNotificationsToggle;
        private readonly SettingToggleCard _virusThreatNotificationsToggle;
        private readonly SettingToggleCard _scanNotificationsToggle;
        private readonly SettingToggleCard _updateNotificationsToggle;

        private readonly ComboBox _sensitivityCombo;
        private readonly ComboBox _maxFileSizeCombo;
        private readonly ComboBox _themeCombo;
        private readonly ListBox _exclusionsList;

        private readonly Control _protectionPage;
        private readonly Control _malwarebytesPage;
        private readonly Control _notificationsPage;
        private readonly Control _appearancePage;
        private readonly Control _scannerPage;
        private readonly Control _exclusionsPage;

        public event EventHandler? SettingsApplied;
        public event EventHandler? CheckUpdatesRequested;

        public SettingsModalPanel(
            AppDataStore store,
            RealtimeMonitorService realtimeMonitor,
            WebProtectionService webProtection,
            Action<bool> closeModal,
            NotificationService? notifications = null)
        {
            _store = store;
            _realtimeMonitor = realtimeMonitor;
            _webProtection = webProtection;
            _closeModal = closeModal;
            _notifications = notifications;

            _originalThemeName = _store.Settings.ThemeName;
            _selectedLayout = _store.Settings.Layout;

            Width = 880;
            Height = 610;
            MaxWidth = 940;
            MaxHeight = 660;
            CornerRadius = new CornerRadius(14);
            BorderThickness = new Thickness(1);
            ClipToBounds = true;
            BoxShadow = new BoxShadows(new BoxShadow
            {
                OffsetX = 0,
                OffsetY = 16,
                Blur = 44,
                Color = Color.FromArgb(165, 0, 0, 0)
            });

            // Initialize Core Toggles
            _realtimeShieldToggle = new SettingToggleCard(
                "Real-Time Folder Shield",
                "Monitor Downloads, Desktop, and watched folders continuously for newly dropped threats.",
                SvgIcons.Realtime,
                _store.Settings.AutoStartRealtimeShield);

            _webShieldToggle = new SettingToggleCard(
                "Live Web & IP Threat Protection",
                "Monitor active outbound IP & domain connections for C2 ports, script network calls, and blocked hosts.",
                SvgIcons.Globe,
                _store.Settings.EnableWebProtection);

            _autoQuarantineToggle = new SettingToggleCard(
                "Auto-Quarantine Critical Threats",
                "Automatically isolate critical malware & ransomware detections inside encrypted .qvault storage.",
                SvgIcons.Quarantine,
                _store.Settings.AutoQuarantineCriticalRealtime);

            _cacheFilterToggle = new SettingToggleCard(
                "Smart Cache & Temp Churn Filter",
                "Ignore harmless app cache and lock files (.tmp, .sp0, .etl) so your real-time feed stays clean.",
                SvgIcons.ShieldCheck,
                _store.Settings.FilterHarmlessCacheNoise);

            _inspectHeadersToggle = new SettingToggleCard(
                "Executable Header Verification (PE & Mach-O)",
                "Verify binary magic headers inside every file to catch programs disguised as documents or photos.",
                SvgIcons.Microscope,
                _store.Settings.InspectExecutableHeaders);

            _detectSpoofingToggle = new SettingToggleCard(
                "Extension Masquerade & Filename Spoofing Shield",
                "Block deceptive double extensions (e.g. invoice.pdf.exe) and hidden Unicode filename tricks.",
                SvgIcons.ShieldAlert,
                _store.Settings.DetectExtensionSpoofing);

            _detectPackedToggle = new SettingToggleCard(
                "Packed & Obfuscated Executable Detection",
                "Flag heavily encrypted or obfuscated executables commonly used to conceal malware payloads.",
                SvgIcons.Scan,
                _store.Settings.DetectHighEntropyBinaries);

            _scanHiddenToggle = new SettingToggleCard(
                "Scan Hidden Files & Folders",
                "Include OS-hidden files and dot-directories during Quick, Deep, and Custom scans.",
                SvgIcons.Folder,
                _store.Settings.ScanHiddenFiles);

            _checkUpdatesStartupToggle = new SettingToggleCard(
                "Automatic Update Check on Launch",
                "Check GitHub Releases silently at startup and alert you when a newer standalone version is ready.",
                SvgIcons.UpdateArrows,
                _store.Settings.CheckUpdatesOnStartup);

            // Malwarebytes-style Advanced Protections
            _bruteForceToggle = new SettingToggleCard(
                "Brute Force Protection",
                "Detect and alert on rapid remote-admin connection bursts across RDP, SSH, SMB, and database ports.",
                SvgIcons.ShieldAlert,
                _store.Settings.ProtectionBruteForce);

            _tamperToggle = new SettingToggleCard(
                "Tamper Protection",
                "Prevent unauthorized termination or modification of SentinelScan security processes and vault data.",
                SvgIcons.ShieldCheck,
                _store.Settings.ProtectionTamper);

            _malwarePupToggle = new SettingToggleCard(
                "Malware & PUP Protection",
                "Enhanced heuristic detection for malware, Potentially Unwanted Programs (PUPs), coin-miners, and bundlers.",
                SvgIcons.Shield,
                _store.Settings.ProtectionMalwareAndPup);

            _advancedScriptToggle = new SettingToggleCard(
                "Advanced Script & Fileless Protection",
                "Inspect PowerShell, WSH, VBScript, and shell stagers for encoded cradles and living-off-the-land network calls.",
                SvgIcons.Microscope,
                _store.Settings.ProtectionAdvancedScriptAndFileless);

            _ransomwareToggle = new SettingToggleCard(
                "Ransomware Protection",
                "Flag ransomware extortion notes and scripts attempting to wipe Volume Shadow Copies or boot recovery.",
                SvgIcons.ShieldAlert,
                _store.Settings.ProtectionRansomware);

            _exploitToggle = new SettingToggleCard(
                "Exploit Protection",
                "Guard browsers and office applications against anomalous outbound C2/shellcode connections.",
                SvgIcons.ShieldCheck,
                _store.Settings.ProtectionExploit);

            _emailAttachmentsToggle = new SettingToggleCard(
                "Block Potentially Malicious Email Attachments",
                "Inspect downloaded .eml and .msg email containers for embedded executable and script attachments.",
                SvgIcons.Mail,
                _store.Settings.ProtectionBlockMaliciousEmailAttachments);

            _protectedAppsToggle = new SettingToggleCard(
                "Configure Protected Applications",
                "Enforce exploit-shield socket monitoring across browsers, PDF readers, and office suites.",
                SvgIcons.ShieldCheck,
                _store.Settings.ProtectionConfigureProtectedApplications);

            _advancedSettingsToggle = new SettingToggleCard(
                "Advanced Heuristic Engine Settings",
                "Enable deep header, entropy, and multi-rule correlation parameters across scan engines.",
                SvgIcons.Gear,
                _store.Settings.ProtectionAdvancedSettings);

            _playModeToggle = new SettingToggleCard(
                "Play Mode (Silent Gaming / Fullscreen)",
                "Suppress non-critical background toast popups and OS notifications during gaming or presentations.",
                SvgIcons.Play,
                _store.Settings.ProtectionPlayMode);

            _webcamToggle = new SettingToggleCard(
                "Webcam Access Monitoring",
                "Monitor active OS camera usage and alert you when an application activates your webcam.",
                SvgIcons.Camera,
                _store.Settings.ProtectionWebcamMonitoring);

            // Real Notifications
            _realNotificationsToggle = new SettingToggleCard(
                "Enable Real In-App & OS Notifications",
                "Show animated in-app toast banners and native Windows/macOS desktop notifications for security events.",
                SvgIcons.Bell,
                _store.Settings.EnableRealNotifications);

            _virusThreatNotificationsToggle = new SettingToggleCard(
                "Virus, Web & Threat Alerts",
                "Notify immediately when Real-Time Shield, Web Shield, Brute Force, or Webcam Monitor flags a threat.",
                SvgIcons.ShieldAlert,
                _store.Settings.NotificationVirusThreatEvents);

            _scanNotificationsToggle = new SettingToggleCard(
                "Scan Completion Events",
                "Notify when Quick, Deep, or Custom scans finish with clean verification or detected risks.",
                SvgIcons.Scan,
                _store.Settings.NotificationScanEvents);

            _updateNotificationsToggle = new SettingToggleCard(
                "Software Update Events",
                "Notify when a new standalone SentinelScan release is available on GitHub Releases.",
                SvgIcons.UpdateArrows,
                _store.Settings.NotificationUpdateEvents);

            _sensitivityCombo = new ComboBox
            {
                MinWidth = 260,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[]
                {
                    "Strict (Maximum caution)",
                    "Balanced (Recommended)",
                    "Standard (Fewer false alarms)"
                }
            };

            _maxFileSizeCombo = new ComboBox
            {
                MinWidth = 230,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[]
                {
                    "32 MB (Fastest)",
                    "64 MB (Standard)",
                    "128 MB (Recommended)",
                    "256 MB (Large installers)",
                    "512 MB (Deep archives)"
                }
            };

            _themeCombo = new ComboBox
            {
                MinWidth = 230,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = ThemeManager.ThemeNames
            };
            _themeCombo.SelectionChanged += (_, _) =>
            {
                if (_themeCombo.SelectedItem is string tName)
                {
                    ThemeManager.SetTheme(tName);
                    ApplyModalTheme(ThemeManager.Current);
                }
            };

            _exclusionsList = new ListBox
            {
                Height = 145,
                CornerRadius = new CornerRadius(8)
            };

            _protectionPage = BuildProtectionPage();
            _malwarebytesPage = BuildMalwarebytesPage();
            _notificationsPage = BuildNotificationsPage();
            _appearancePage = BuildAppearancePage();
            _scannerPage = BuildScannerPage();
            _exclusionsPage = BuildExclusionsPage();

            var mainGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*,Auto")
            };

            // Top In-App Modal Header (NO OS window chrome!)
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
                Background = ThemeManager.Current.AccentBrush,
                Margin = new Thickness(0, 0, 12, 0),
                Child = SvgIcons.Create(SvgIcons.Gear, 19, Brushes.White)
            };
            Grid.SetColumn(gearBadge, 0);

            var titleStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            _headerTitle = new TextBlock
            {
                Text = "Settings",
                FontSize = 18.5,
                FontWeight = FontWeight.Bold
            };
            _headerSub = new TextBlock
            {
                Text = "Real-time shields, Malwarebytes-style advanced protections, notifications, theme & layout, and exclusions.",
                FontSize = 12
            };
            titleStack.Children.Add(_headerTitle);
            titleStack.Children.Add(_headerSub);
            Grid.SetColumn(titleStack, 1);

            var closeXBtn = new ActionButton(string.Empty, SvgIcons.XMark, ActionButtonStyle.Surface, 34, 34, 8);
            closeXBtn.Clicked += (_, _) => RevertPreviewAndCancel();
            _buttons.Add(closeXBtn);
            Grid.SetColumn(closeXBtn, 2);

            topBar.Children.Add(gearBadge);
            topBar.Children.Add(titleStack);
            topBar.Children.Add(closeXBtn);
            Grid.SetRow(topBar, 0);

            // Center Split: Left Category Rail + Right Content
            var bodyGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("220,*")
            };

            var navStack = new StackPanel
            {
                Margin = new Thickness(12, 8, 12, 12),
                Spacing = 5
            };

            (string Key, string Label, string Icon)[] tabs =
            {
                ("Protection", "Protection & Web", SvgIcons.ShieldCheck),
                ("AdvancedShields", "Advanced Shields", SvgIcons.ShieldAlert),
                ("Notifications", "Notifications", SvgIcons.Bell),
                ("Appearance", "Theme & Layout", SvgIcons.LayoutSidebar),
                ("Scanner", "Detection Engine", SvgIcons.Microscope),
                ("Exclusions", "Exclusions & Data", SvgIcons.Folder)
            };

            foreach (var t in tabs)
            {
                var btn = new NavRailButton(t.Key, t.Label, t.Icon);
                btn.Selected += (_, key) => SelectCategory(key);
                _catButtons.Add(btn);
                navStack.Children.Add(btn);
            }

            _sidebarBorder = new Border
            {
                BorderThickness = new Thickness(0, 1, 1, 0),
                Child = UiFactory.ApplySmoothScroll(new ScrollViewer { Content = navStack })
            };
            Grid.SetColumn(_sidebarBorder, 0);

            _pageHost = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 18, 22, 14)
            };
            Grid.SetColumn(_pageHost, 1);

            bodyGrid.Children.Add(_sidebarBorder);
            bodyGrid.Children.Add(_pageHost);
            Grid.SetRow(bodyGrid, 1);

            // Bottom Footer Bar
            var footerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                Margin = new Thickness(20, 12, 20, 12)
            };

            var checkUpdBtn = new ActionButton("Check for Updates", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 165, 36);
            checkUpdBtn.Clicked += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);
            _buttons.Add(checkUpdBtn);
            Grid.SetColumn(checkUpdBtn, 0);

            var cancelBtn = new ActionButton("Cancel", null, ActionButtonStyle.Surface, 96, 36)
            {
                Margin = new Thickness(0, 0, 10, 0)
            };
            cancelBtn.Clicked += (_, _) => RevertPreviewAndCancel();
            _buttons.Add(cancelBtn);
            Grid.SetColumn(cancelBtn, 2);

            var saveBtn = new ActionButton("Save & Apply", SvgIcons.CheckCircle, ActionButtonStyle.PrimaryBlue, 142, 36);
            saveBtn.Clicked += (_, _) => SaveAndClose();
            _buttons.Add(saveBtn);
            Grid.SetColumn(saveBtn, 3);

            footerGrid.Children.Add(checkUpdBtn);
            footerGrid.Children.Add(cancelBtn);
            footerGrid.Children.Add(saveBtn);

            _footerBorder = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = footerGrid
            };
            Grid.SetRow(_footerBorder, 2);

            mainGrid.Children.Add(topBar);
            mainGrid.Children.Add(bodyGrid);
            mainGrid.Children.Add(_footerBorder);

            Child = mainGrid;

            LoadFromSettings();
            SelectCategory("Protection");
            ApplyModalTheme(ThemeManager.Current);
        }

        private Control BuildProtectionPage()
        {
            var stack = new StackPanel { Spacing = 11, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Real-Time File & Web Protection"));
            stack.Children.Add(MakeCaption("Enable or pause active folder monitoring, live outbound Web/IP protection, and noise filtering."));
            stack.Children.Add(_realtimeShieldToggle);
            stack.Children.Add(_webShieldToggle);
            stack.Children.Add(_autoQuarantineToggle);
            stack.Children.Add(_cacheFilterToggle);
            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildMalwarebytesPage()
        {
            var stack = new StackPanel { Spacing = 11, Margin = new Thickness(0, 0, 8, 8) };
            stack.Children.Add(MakeHeading("Advanced Multi-Layer Protections"));
            stack.Children.Add(MakeCaption("Configure ransomware, brute-force, exploit, script/fileless, email attachment, tamper, play mode, and webcam shields."));
            stack.Children.Add(_malwarePupToggle);
            stack.Children.Add(_ransomwareToggle);
            stack.Children.Add(_exploitToggle);
            stack.Children.Add(_bruteForceToggle);
            stack.Children.Add(_advancedScriptToggle);
            stack.Children.Add(_emailAttachmentsToggle);
            stack.Children.Add(_tamperToggle);
            stack.Children.Add(_webcamToggle);
            stack.Children.Add(_playModeToggle);
            stack.Children.Add(_protectedAppsToggle);
            stack.Children.Add(_advancedSettingsToggle);
            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildNotificationsPage()
        {
            var stack = new StackPanel { Spacing = 11, Margin = new Thickness(0, 0, 8, 8) };
            stack.Children.Add(MakeHeading("Real In-App & Desktop Notifications"));
            stack.Children.Add(MakeCaption("Control animated in-app security toasts and native OS notifications across Windows and macOS."));
            stack.Children.Add(_realNotificationsToggle);
            stack.Children.Add(_virusThreatNotificationsToggle);
            stack.Children.Add(_scanNotificationsToggle);
            stack.Children.Add(_updateNotificationsToggle);

            var testBtn = new ActionButton("Send Test Notification", SvgIcons.Bell, ActionButtonStyle.Surface, 198, 36)
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0)
            };
            testBtn.Clicked += (_, _) =>
            {
                _store.Settings.EnableRealNotifications = _realNotificationsToggle.IsChecked;
                _notifications?.Notify(
                    "Notifications Active",
                    "SentinelScan real-time security alerts are working properly.",
                    NotificationCategory.General,
                    NotificationTone.Success);
            };
            _buttons.Add(testBtn);
            stack.Children.Add(testBtn);

            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildAppearancePage()
        {
            var stack = new StackPanel { Spacing = 14, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Color Theme & Navigation Layout"));
            stack.Children.Add(MakeCaption("Customize SentinelScan's color palette and navigation bar position here in Settings."));

            var themeBox = new StackPanel { Spacing = 6 };
            var themeLbl = new TextBlock { Text = "Color Theme (Live Preview)", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _headings.Add(themeLbl);
            themeBox.Children.Add(themeLbl);
            themeBox.Children.Add(_themeCombo);
            stack.Children.Add(themeBox);

            var layoutLbl = new TextBlock { Text = "Navigation Bar Layout", FontSize = 13, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 4, 0, 0) };
            _headings.Add(layoutLbl);
            stack.Children.Add(layoutLbl);

            var layoutGrid = new UniformGrid { Columns = 2 };
            (LayoutMode Mode, string Name, string Desc, string Icon)[] layouts =
            {
                (LayoutMode.Sidebar, "Left Sidebar", "Full icon + label rail on the left", SvgIcons.LayoutSidebar),
                (LayoutMode.Compact, "Compact Rail", "Slim icon-only rail for maximum space", SvgIcons.LayoutCompact),
                (LayoutMode.Topbar, "Top Tab Bar", "Horizontal navigation bar under header", SvgIcons.LayoutTopbar),
                (LayoutMode.BottomDock, "Bottom Dock", "Centered floating pill bar at bottom", SvgIcons.LayoutBottomDock)
            };

            foreach (var l in layouts)
            {
                var card = new LayoutChoiceCard(l.Mode, l.Name, l.Desc, l.Icon);
                card.Chosen += (_, mode) =>
                {
                    _selectedLayout = mode;
                    RefreshLayoutSelection();
                };
                _layoutCards.Add(card);
                layoutGrid.Children.Add(card);
            }

            stack.Children.Add(layoutGrid);
            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildScannerPage()
        {
            var stack = new StackPanel { Spacing = 11, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Heuristic Detection Engine"));
            stack.Children.Add(MakeCaption("Control how deeply SentinelScan inspects executable headers, disguised extensions, and obfuscated binaries."));
            stack.Children.Add(_inspectHeadersToggle);
            stack.Children.Add(_detectSpoofingToggle);
            stack.Children.Add(_detectPackedToggle);
            stack.Children.Add(_scanHiddenToggle);

            var combosRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };

            var sensStack = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 18, 8) };
            var sensLbl = new TextBlock { Text = "Detection Sensitivity", FontSize = 12.5, FontWeight = FontWeight.SemiBold };
            _headings.Add(sensLbl);
            sensStack.Children.Add(sensLbl);
            sensStack.Children.Add(_sensitivityCombo);

            var sizeStack = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 0, 8) };
            var sizeLbl = new TextBlock { Text = "Maximum Inspected File Size", FontSize = 12.5, FontWeight = FontWeight.SemiBold };
            _headings.Add(sizeLbl);
            sizeStack.Children.Add(sizeLbl);
            sizeStack.Children.Add(_maxFileSizeCombo);

            combosRow.Children.Add(sensStack);
            combosRow.Children.Add(sizeStack);
            stack.Children.Add(combosRow);

            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildExclusionsPage()
        {
            var stack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Excluded Folders & Updates"));
            stack.Children.Add(MakeCaption("Skip trusted large directories during scans and manage startup update checks."));
            stack.Children.Add(_checkUpdatesStartupToggle);

            var exclLbl = new TextBlock { Text = "Excluded Scan Folders", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _headings.Add(exclLbl);
            stack.Children.Add(exclLbl);
            stack.Children.Add(_exclusionsList);

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var addBtn = new ActionButton("Add Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 138, 34) { Margin = new Thickness(0, 0, 8, 6) };
            addBtn.Clicked += async (_, _) =>
            {
                TopLevel? top = TopLevel.GetTopLevel(this);
                if (top == null) return;
                IReadOnlyList<IStorageFolder> folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = "Select a folder to exclude from SentinelScan",
                    AllowMultiple = false
                });
                if (folders.Count > 0)
                {
                    string? path = folders[0].TryGetLocalPath();
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        var items = _exclusionsList.ItemsSource?.Cast<string>().ToList() ?? new List<string>();
                        if (!items.Contains(path, StringComparer.OrdinalIgnoreCase))
                        {
                            items.Add(path);
                            _exclusionsList.ItemsSource = items;
                        }
                    }
                }
            };
            _buttons.Add(addBtn);

            var remBtn = new ActionButton("Remove Selected", SvgIcons.XMark, ActionButtonStyle.Surface, 148, 34) { Margin = new Thickness(0, 0, 8, 6) };
            remBtn.Clicked += (_, _) =>
            {
                if (_exclusionsList.SelectedItem is string sel)
                {
                    var items = _exclusionsList.ItemsSource?.Cast<string>().ToList() ?? new List<string>();
                    items.Remove(sel);
                    _exclusionsList.ItemsSource = items;
                }
            };
            _buttons.Add(remBtn);

            var dataBtn = new ActionButton("Open App Data Folder", null, ActionButtonStyle.Surface, 172, 34) { Margin = new Thickness(0, 0, 8, 6) };
            dataBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_store.BaseDirectory);
            _buttons.Add(dataBtn);

            btnRow.Children.Add(addBtn);
            btnRow.Children.Add(remBtn);
            btnRow.Children.Add(dataBtn);
            stack.Children.Add(btnRow);

            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private TextBlock MakeHeading(string text)
        {
            var tb = new TextBlock { Text = text, FontSize = 15.5, FontWeight = FontWeight.Bold };
            _headings.Add(tb);
            return tb;
        }

        private TextBlock MakeCaption(string text)
        {
            var tb = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -4, 0, 2) };
            _captions.Add(tb);
            return tb;
        }

        private void SelectCategory(string key)
        {
            foreach (NavRailButton btn in _catButtons)
            {
                btn.IsSelected = btn.PageKey == key;
            }

            _pageHost.Child = key switch
            {
                "AdvancedShields" => _malwarebytesPage,
                "Notifications" => _notificationsPage,
                "Appearance" => _appearancePage,
                "Scanner" => _scannerPage,
                "Exclusions" => _exclusionsPage,
                _ => _protectionPage
            };
        }

        private void LoadFromSettings()
        {
            AppSettings s = _store.Settings;
            _themeCombo.SelectedItem = s.ThemeName;
            _selectedLayout = s.Layout;
            RefreshLayoutSelection();

            _sensitivityCombo.SelectedIndex = s.HighEntropyThreshold <= 7.05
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

            _exclusionsList.ItemsSource = new List<string>(s.ExcludedDirectories);
        }

        private void RefreshLayoutSelection()
        {
            foreach (LayoutChoiceCard c in _layoutCards)
            {
                c.SetSelected(c.Mode == _selectedLayout);
            }
        }

        private void RevertPreviewAndCancel()
        {
            if (!string.Equals(ThemeManager.Current.Name, _originalThemeName, StringComparison.OrdinalIgnoreCase))
            {
                ThemeManager.SetTheme(_originalThemeName);
            }
            _closeModal(false);
        }

        private void SaveAndClose()
        {
            AppSettings s = _store.Settings;

            if (_themeCombo.SelectedItem is string theme)
            {
                s.ThemeName = theme;
                ThemeManager.SetTheme(theme);
            }

            s.Layout = _selectedLayout;
            s.AutoStartRealtimeShield = _realtimeShieldToggle.IsChecked;
            s.EnableWebProtection = _webShieldToggle.IsChecked;
            s.AutoQuarantineCriticalRealtime = _autoQuarantineToggle.IsChecked;
            s.FilterHarmlessCacheNoise = _cacheFilterToggle.IsChecked;
            s.InspectExecutableHeaders = _inspectHeadersToggle.IsChecked;
            s.DetectExtensionSpoofing = _detectSpoofingToggle.IsChecked;
            s.DetectHighEntropyBinaries = _detectPackedToggle.IsChecked;
            s.ScanHiddenFiles = _scanHiddenToggle.IsChecked;
            s.CheckUpdatesOnStartup = _checkUpdatesStartupToggle.IsChecked;

            // Malwarebytes-style Advanced Protections
            s.ProtectionBruteForce = _bruteForceToggle.IsChecked;
            s.ProtectionTamper = _tamperToggle.IsChecked;
            s.ProtectionMalwareAndPup = _malwarePupToggle.IsChecked;
            s.ProtectionAdvancedScriptAndFileless = _advancedScriptToggle.IsChecked;
            s.ProtectionRansomware = _ransomwareToggle.IsChecked;
            s.ProtectionExploit = _exploitToggle.IsChecked;
            s.ProtectionBlockMaliciousEmailAttachments = _emailAttachmentsToggle.IsChecked;
            s.ProtectionConfigureProtectedApplications = _protectedAppsToggle.IsChecked;
            s.ProtectionAdvancedSettings = _advancedSettingsToggle.IsChecked;
            s.ProtectionPlayMode = _playModeToggle.IsChecked;
            s.ProtectionWebcamMonitoring = _webcamToggle.IsChecked;

            // Real Notifications
            s.EnableRealNotifications = _realNotificationsToggle.IsChecked;
            s.NotificationVirusThreatEvents = _virusThreatNotificationsToggle.IsChecked;
            s.NotificationScanEvents = _scanNotificationsToggle.IsChecked;
            s.NotificationUpdateEvents = _updateNotificationsToggle.IsChecked;

            s.HighEntropyThreshold = _sensitivityCombo.SelectedIndex switch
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

            s.ExcludedDirectories = _exclusionsList.ItemsSource?.Cast<string>().ToList() ?? new List<string>();
            _store.SaveSettings();

            if (s.AutoStartRealtimeShield && !_realtimeMonitor.IsRunning)
            {
                _realtimeMonitor.Start();
            }
            else if (!s.AutoStartRealtimeShield && _realtimeMonitor.IsRunning)
            {
                _realtimeMonitor.Stop();
            }

            if (s.EnableWebProtection && !_webProtection.IsMonitoring)
            {
                _webProtection.StartMonitoring();
            }
            else if (!s.EnableWebProtection && _webProtection.IsMonitoring)
            {
                _webProtection.StopMonitoring();
            }

            SettingsApplied?.Invoke(this, EventArgs.Empty);
            _closeModal(true);
        }

        public void ApplyModalTheme(ThemePalette p)
        {
            Background = p.BgPrimaryBrush;
            BorderBrush = p.BorderBrush;
            _headerTitle.Foreground = p.TextPrimaryBrush;
            _headerSub.Foreground = p.TextMutedBrush;

            _sidebarBorder.Background = p.BgSidebarBrush;
            _sidebarBorder.BorderBrush = p.BorderBrush;
            _pageHost.Background = p.BgPrimaryBrush;
            _pageHost.BorderBrush = p.BorderBrush;
            _footerBorder.Background = p.BgHeaderBrush;
            _footerBorder.BorderBrush = p.BorderBrush;

            foreach (NavRailButton b in _catButtons) b.RefreshAppearance();
            foreach (LayoutChoiceCard lc in _layoutCards) lc.ApplyTheme(p);
            foreach (ActionButton btn in _buttons) btn.RefreshColors();
            foreach (TextBlock h in _headings) h.Foreground = p.TextPrimaryBrush;
            foreach (TextBlock c in _captions) c.Foreground = p.TextMutedBrush;

            _realtimeShieldToggle.ApplyTheme(p);
            _webShieldToggle.ApplyTheme(p);
            _autoQuarantineToggle.ApplyTheme(p);
            _cacheFilterToggle.ApplyTheme(p);
            _inspectHeadersToggle.ApplyTheme(p);
            _detectSpoofingToggle.ApplyTheme(p);
            _detectPackedToggle.ApplyTheme(p);
            _scanHiddenToggle.ApplyTheme(p);
            _checkUpdatesStartupToggle.ApplyTheme(p);

            _bruteForceToggle.ApplyTheme(p);
            _tamperToggle.ApplyTheme(p);
            _malwarePupToggle.ApplyTheme(p);
            _advancedScriptToggle.ApplyTheme(p);
            _ransomwareToggle.ApplyTheme(p);
            _exploitToggle.ApplyTheme(p);
            _emailAttachmentsToggle.ApplyTheme(p);
            _protectedAppsToggle.ApplyTheme(p);
            _advancedSettingsToggle.ApplyTheme(p);
            _playModeToggle.ApplyTheme(p);
            _webcamToggle.ApplyTheme(p);

            _realNotificationsToggle.ApplyTheme(p);
            _virusThreatNotificationsToggle.ApplyTheme(p);
            _scanNotificationsToggle.ApplyTheme(p);
            _updateNotificationsToggle.ApplyTheme(p);
        }

        private sealed class LayoutChoiceCard : Border
        {
            public LayoutMode Mode { get; }
            private readonly PathIcon _icon;
            private readonly TextBlock _title;
            private readonly TextBlock _desc;
            private bool _selected;
            private bool _hovered;

            public event EventHandler<LayoutMode>? Chosen;

            public LayoutChoiceCard(LayoutMode mode, string title, string desc, string iconSvg)
            {
                Mode = mode;
                Margin = new Thickness(0, 0, 10, 10);
                Padding = new Thickness(13, 11);
                CornerRadius = new CornerRadius(10);
                BorderThickness = new Thickness(1.5);
                Cursor = new Cursor(StandardCursorType.Hand);
                RenderTransformOrigin = RelativePoint.Center;
                RenderTransform = UiAnim.Identity;
                Transitions = UiAnim.CreateControlTransitions();

                _icon = SvgIcons.Create(iconSvg, 20, Brushes.White);
                _title = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold };
                _desc = new TextBlock { Text = desc, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
                var iconWrap = new Border { Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center, Child = _icon };
                var txt = new StackPanel { Spacing = 2, Children = { _title, _desc } };
                Grid.SetColumn(iconWrap, 0);
                Grid.SetColumn(txt, 1);
                row.Children.Add(iconWrap);
                row.Children.Add(txt);
                Child = row;

                UiSafeClick.Attach(
                    this,
                    (hovered, pressed) =>
                    {
                        _hovered = hovered;
                        RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                        ApplyTheme(ThemeManager.Current);
                    },
                    _ => Chosen?.Invoke(this, Mode));

                ApplyTheme(ThemeManager.Current);
            }

            public void SetSelected(bool sel)
            {
                _selected = sel;
                ApplyTheme(ThemeManager.Current);
            }

            public void ApplyTheme(ThemePalette p)
            {
                if (_selected)
                {
                    Background = new SolidColorBrush(Color.FromArgb(42, p.Accent.R, p.Accent.G, p.Accent.B));
                    BorderBrush = p.AccentBrush;
                    _icon.Foreground = p.AccentBrush;
                }
                else
                {
                    Background = _hovered ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
                    BorderBrush = p.BorderBrush;
                    _icon.Foreground = p.TextSecondaryBrush;
                }
                _title.Foreground = p.TextPrimaryBrush;
                _desc.Foreground = p.TextMutedBrush;
            }
        }
    }
}
