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
        private string _selectedThemeName;

        private readonly Border _sidebarBorder;
        private readonly Border _footerBorder;
        private readonly Border _pageHost;
        private readonly TextBlock _headerTitle;
        private readonly TextBlock _headerSub;

        private readonly List<NavRailButton> _catButtons = new List<NavRailButton>();
        private readonly List<ThemeSwatchCard> _themeCards = new List<ThemeSwatchCard>();
        private readonly List<Border> _infoCards = new List<Border>();
        private readonly List<TextBlock> _infoTexts = new List<TextBlock>();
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

        private readonly ComboBox _sensitivityCombo;
        private readonly ComboBox _maxFileSizeCombo;
        private readonly ListBox _exclusionsList;
        private TextBlock? _portableStatusText;
        private SettingToggleCard? _portableToggle;
        private TextBlock? _storagePathText;

        private readonly Control _protectionPage;
        private readonly Control _malwarebytesPage;
        private readonly Control _notificationsPage;
        private readonly Control _appearancePage;
        private readonly Control _scannerPage;
        private readonly Control _storagePage;
        private readonly Control _updatesPage;
        private readonly Control _aboutPage;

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

            _originalThemeName = ThemeManager.SelectedName;
            _selectedThemeName = ThemeManager.SelectedName;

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
                "Packed-looking executables staged in Temp are flagged for review. Entropy alone never flags a normal file.",
                SvgIcons.Scan,
                _store.Settings.DetectHighEntropyBinaries);

            _scanHiddenToggle = new SettingToggleCard(
                "Scan Hidden Files & Folders",
                "Include OS-hidden files and dot-directories during Quick, Deep, and Custom scans.",
                SvgIcons.Folder,
                _store.Settings.ScanHiddenFiles);

            // THE one update toggle in the whole app (Settings -> Updates).
            _checkUpdatesStartupToggle = new SettingToggleCard(
                "Check for updates on launch",
                "Check GitHub Releases silently at startup and tell you when a newer version is ready. This is the only update switch in SentinelScan.",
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

            _exclusionsList = new ListBox
            {
                Height = 145,
                CornerRadius = new CornerRadius(8)
            };

            _appearancePage = BuildAppearancePage();
            _protectionPage = BuildProtectionPage();
            _malwarebytesPage = BuildMalwarebytesPage();
            _scannerPage = BuildScannerPage();
            _notificationsPage = BuildNotificationsPage();
            _storagePage = BuildStoragePage();
            _updatesPage = BuildUpdatesPage();
            _aboutPage = BuildAboutPage();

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
                Text = "Appearance, protection, scanning, notifications, storage, updates, and about SentinelScan.",
                FontSize = 12
            };
            titleStack.Children.Add(_headerTitle);
            titleStack.Children.Add(_headerSub);
            Grid.SetColumn(titleStack, 1);

            var closeXBtn = new CloseButton(34);
            closeXBtn.Clicked += (_, _) => RevertPreviewAndCancel();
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
                ("Appearance", "Appearance", SvgIcons.LayoutSidebar),
                ("Protection", "Protection & Web", SvgIcons.ShieldCheck),
                ("AdvancedShields", "Advanced Shields", SvgIcons.ShieldAlert),
                ("Scanner", "Scanning", SvgIcons.Microscope),
                ("Notifications", "Notifications", SvgIcons.Bell),
                ("Storage", "Storage & Portable", SvgIcons.Folder),
                ("Updates", "Updates", SvgIcons.UpdateArrows),
                ("About", "About", SvgIcons.About)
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
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                Margin = new Thickness(20, 12, 20, 12)
            };

            var cancelBtn = new ActionButton("Cancel", null, ActionButtonStyle.Surface, 96, 36)
            {
                Margin = new Thickness(0, 0, 10, 0)
            };
            cancelBtn.Clicked += (_, _) => RevertPreviewAndCancel();
            _buttons.Add(cancelBtn);
            Grid.SetColumn(cancelBtn, 1);

            var saveBtn = new ActionButton("Save & Apply", SvgIcons.CheckCircle, ActionButtonStyle.PrimaryBlue, 142, 36);
            saveBtn.Clicked += (_, _) => SaveAndClose();
            _buttons.Add(saveBtn);
            Grid.SetColumn(saveBtn, 2);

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
            SelectCategory("Appearance");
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
            var stack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Appearance"));
            stack.Children.Add(MakeCaption("Simple themes that work whole-app. Pick one — it applies instantly as a preview, Save keeps it, Cancel puts the old one back. Device follows your system light/dark setting."));

            // The themes themselves are the picker: compact swatch grid,
            // exactly one card selected, Device is a card in the same grid.
            var grid = new UniformGrid { Columns = 3 };
            foreach (string name in ThemeManager.ThemeNames)
            {
                var card = new ThemeSwatchCard(name);
                card.Chosen += (_, chosen) =>
                {
                    _selectedThemeName = chosen;
                    ThemeManager.SetTheme(chosen);
                    RefreshThemeSelection();
                    ApplyModalTheme(ThemeManager.Current);
                };
                _themeCards.Add(card);
                grid.Children.Add(card);
            }
            stack.Children.Add(grid);
            RefreshThemeSelection();

            stack.Children.Add(MakeCaption("Navigation is one clear sidebar (icon + label). On a narrow window it collapses to an icon rail by itself — there is no second navigation to configure."));
            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private void RefreshThemeSelection()
        {
            foreach (ThemeSwatchCard card in _themeCards)
            {
                card.SetSelected(string.Equals(card.ThemeName, _selectedThemeName, StringComparison.OrdinalIgnoreCase));
            }
        }

        private Border MakeInfoCard(string title, string body, out TextBlock bodyBlock)
        {
            var titleBlock = new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeight.SemiBold };
            _headings.Add(titleBlock);
            bodyBlock = new TextBlock { Text = body, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
            _infoTexts.Add(bodyBlock);
            var card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12),
                Child = new StackPanel { Spacing = 5, Children = { titleBlock, bodyBlock } }
            };
            _infoCards.Add(card);
            return card;
        }

        private Control BuildStoragePage()
        {
            var stack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Storage & Portable Mode"));
            stack.Children.Add(MakeCaption("Everything SentinelScan stores — settings, history, quarantine, scan cache, logs, update staging — lives in one data folder."));

            string modeTitle = _store.IsPortable ? "Portable mode is ON" : "Official mode (installed, data in your profile)";
            string modeBody = _store.IsPortable
                ? $"Data folder: {_store.BaseDirectory}\nBeside the app, so you can carry SentinelScan on a USB drive. Your user profile is not touched. Updates stay portable."
                : $"Data folder: {_store.BaseDirectory}\nTurn portable mode on to keep everything in a {AppDataStore.PortableDirectoryName} folder beside the app instead (USB-friendly, profile untouched).";
            stack.Children.Add(MakeInfoCard(modeTitle, modeBody, out _storagePathText));

            // Official mode is the normal mode; portable is a Settings toggle (like Pinloom).
            var portableToggle = new SettingToggleCard(
                "Portable mode",
                "Off = official mode, data in your user profile. On = everything in SentinelScan-data beside the app (USB-friendly, profile untouched, updates stay portable). Applies on next launch.",
                SvgIcons.Folder,
                _store.IsPortable);
            bool portableBusy = false;
            portableToggle.Toggled += (_, on) =>
            {
                if (portableBusy) return;
                portableBusy = true;
                try
                {
                    (bool ok, string message) = on ? _store.EnablePortableMode() : _store.DisablePortableMode();
                    if (_portableStatusText != null) _portableStatusText.Text = message;
                    if (!ok) portableToggle.IsChecked = _store.IsPortable;
                }
                finally { portableBusy = false; }
            };
            _portableToggle = portableToggle;
            stack.Children.Add(portableToggle);

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };

            var openDataBtn = new ActionButton("Open data folder", null, ActionButtonStyle.Surface, 162, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            openDataBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(_store.BaseDirectory);
            _buttons.Add(openDataBtn);
            btnRow.Children.Add(openDataBtn);

            var clearCacheBtn = new ActionButton("Clear scan cache", null, ActionButtonStyle.Surface, 162, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            clearCacheBtn.Clicked += (_, _) =>
            {
                try
                {
                    string cacheFile = System.IO.Path.Combine(_store.CacheDirectory, "scan-cache.json");
                    if (System.IO.File.Exists(cacheFile))
                    {
                        System.IO.File.Delete(cacheFile);
                    }
                    if (_portableStatusText != null)
                    {
                        _portableStatusText.Text = "Scan cache cleared. The next scan re-inspects every file; after that, unchanged clean files are skipped again.";
                    }
                }
                catch (Exception ex)
                {
                    if (_portableStatusText != null)
                    {
                        _portableStatusText.Text = $"Could not clear the scan cache: {ex.Message}";
                    }
                }
            };
            _buttons.Add(clearCacheBtn);
            btnRow.Children.Add(clearCacheBtn);
            stack.Children.Add(btnRow);

            stack.Children.Add(MakeInfoCard("How switching works",
                "Switching copies your data merge-safe (existing files are never overwritten) and takes effect on the next launch. Nothing is deleted: turning portable off keeps the SentinelScan-data folder, just marked off. If the app folder is read-only, portable mode says so honestly and changes nothing.",
                out _portableStatusText));

            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildUpdatesPage()
        {
            var stack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("Updates"));
            stack.Children.Add(MakeCaption("One update switch, one place. SentinelScan updates itself from GitHub Releases — download, SHA-256 verify, silent install, restart."));

            stack.Children.Add(_checkUpdatesStartupToggle);

            string lastChecked = _store.Settings.LastUpdateCheckUtc.HasValue
                ? $"Last checked: {_store.Settings.LastUpdateCheckUtc.Value.ToLocalTime():yyyy-MM-dd HH:mm}"
                : "Not checked yet this install.";
            string modeNote = _store.IsPortable
                ? "Portable install: updates download the portable zip and swap only the app — your SentinelScan-data folder stays exactly as it is."
                : "Installed copy: updates replace the app in place and restart it.";
            stack.Children.Add(MakeInfoCard(
                $"SentinelScan v{UpdateCheckerService.CurrentVersionString}",
                $"{lastChecked}\n{modeNote}",
                out _));

            var btnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var checkBtn = new ActionButton("Check for Updates", SvgIcons.UpdateArrows, ActionButtonStyle.PrimaryBlue, 196, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            checkBtn.Clicked += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);
            _buttons.Add(checkBtn);
            btnRow.Children.Add(checkBtn);

            var releasesBtn = new ActionButton("View GitHub Releases", null, ActionButtonStyle.Surface, 196, 38)
            { Margin = new Thickness(0, 0, 10, 8) };
            releasesBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(UpdateCheckerService.ReleasesPageUrl);
            _buttons.Add(releasesBtn);
            btnRow.Children.Add(releasesBtn);
            stack.Children.Add(btnRow);

            return UiFactory.ApplySmoothScroll(new ScrollViewer { Content = stack });
        }

        private Control BuildAboutPage()
        {
            var stack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 8, 0) };
            stack.Children.Add(MakeHeading("About SentinelScan"));
            string osLabel = OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Desktop";
            string modeLabel = _store.IsPortable ? "Portable mode" : "Official mode";
            stack.Children.Add(MakeCaption($"Version {UpdateCheckerService.CurrentVersionString}  ·  {osLabel}  ·  {modeLabel}  ·  Free & open source (MIT)"));
            stack.Children.Add(MakeInfoCard("Private by design",
                "Zero telemetry. No data collection, no account, no tracking, no ads. Your files are inspected on this device only — nothing is uploaded. The only network calls are the ones you can see: update checks (Settings -> Updates) and Web Shield monitoring you control.", out _));
            stack.Children.Add(MakeInfoCard("Protection layers",
                "Heuristic file scanner (real threats only — strong/combined indicators, clean files stay clean), real-time folder shield, encrypted quarantine, live Web & IP shield, advanced ransomware/exploit/script/email/webcam shields, plus processes, startup, firewall, shredder, history and definitions tools.", out _));
            stack.Children.Add(MakeInfoCard($"What's new in v{UpdateCheckerService.CurrentVersionString}",
                "Dashboard protection hero and whole-app restyle, much faster Quick/Deep scans, exactly one update toggle, portable mode, simple whole-app themes, typed two-line X with remade window controls, new settings gear and CPU Processes icon — and this About section in Settings, not a tab.", out _));
            stack.Children.Add(MakeInfoCard("Where your data lives",
                $"{(_store.IsPortable ? "Portable mode is on" : "Official mode (installed)")}. Settings, history, quarantine, scan cache and logs live in:\n{_store.BaseDirectory}", out _));
            stack.Children.Add(MakeInfoCard("Honest limits",
                "Heuristic detection flags strong threat patterns; no scanner catches everything. SentinelScan works alongside Windows Defender / macOS XProtect, not instead of them. Builds are unsigned/unnotarized, so your OS may warn on first launch.", out _));
            var releasesBtn = new ActionButton("View GitHub Releases", null, ActionButtonStyle.Surface, 196, 38);
            releasesBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(UpdateCheckerService.ReleasesPageUrl);
            _buttons.Add(releasesBtn);
            stack.Children.Add(releasesBtn);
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

            var exclLbl = new TextBlock { Text = "Excluded scan folders", FontSize = 13, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) };
            _headings.Add(exclLbl);
            stack.Children.Add(exclLbl);
            stack.Children.Add(MakeCaption("Trusted large folders skipped during Quick, Deep, and Custom scans."));
            stack.Children.Add(_exclusionsList);

            var exclBtnRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var addBtn = new ActionButton("Add Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 138, 36) { Margin = new Thickness(0, 0, 8, 6) };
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

            var remBtn = new ActionButton("Remove Selected", SvgIcons.XMark, ActionButtonStyle.Surface, 158, 36) { Margin = new Thickness(0, 0, 8, 6) };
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
            exclBtnRow.Children.Add(addBtn);
            exclBtnRow.Children.Add(remBtn);
            stack.Children.Add(exclBtnRow);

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

        public void SelectCategory(string key)
        {
            foreach (NavRailButton btn in _catButtons)
            {
                btn.IsSelected = btn.PageKey == key;
            }

            _pageHost.Child = key switch
            {
                "Protection" => _protectionPage,
                "AdvancedShields" => _malwarebytesPage,
                "Scanner" => _scannerPage,
                "Notifications" => _notificationsPage,
                "Storage" => _storagePage,
                "Updates" => _updatesPage,
                "About" => _aboutPage,
                _ => _appearancePage
            };
        }

        private void LoadFromSettings()
        {
            AppSettings s = _store.Settings;
            _selectedThemeName = ThemeManager.SelectedName;
            RefreshThemeSelection();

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

        private void RevertPreviewAndCancel()
        {
            if (!string.Equals(ThemeManager.SelectedName, _originalThemeName, StringComparison.OrdinalIgnoreCase))
            {
                ThemeManager.SetTheme(_originalThemeName);
            }
            _closeModal(false);
        }

        private void SaveAndClose()
        {
            AppSettings s = _store.Settings;

            s.ThemeName = _selectedThemeName;
            ThemeManager.SetTheme(_selectedThemeName);
            s.Layout = LayoutMode.Sidebar; // one navigation now; migrate old choices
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
            s.NotificationUpdateEvents = s.CheckUpdatesOnStartup; // mirrored single switch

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
            foreach (ThemeSwatchCard tc in _themeCards) tc.ApplyTheme(p);
            foreach (Border card in _infoCards)
            {
                card.Background = p.SurfaceAltBrush;
                card.BorderBrush = p.BorderBrush;
            }
            foreach (TextBlock info in _infoTexts) info.Foreground = p.TextSecondaryBrush;
            foreach (ComboBox combo in new[] { _sensitivityCombo, _maxFileSizeCombo })
            {
                combo.Background = p.SurfaceAltBrush;
                combo.Foreground = p.TextPrimaryBrush;
                combo.BorderBrush = p.BorderBrush;
            }
            _exclusionsList.Background = p.SurfaceAltBrush;
            _exclusionsList.Foreground = p.TextPrimaryBrush;
            _exclusionsList.BorderBrush = p.BorderBrush;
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
            _portableToggle?.ApplyTheme(p);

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
        }

        /// <summary>
        /// One theme in the Appearance swatch grid. The card previews the
        /// theme's own background/surface/accent/border, so what you see is
        /// what the whole app becomes. Exactly one card is selected.
        /// </summary>
        private sealed class ThemeSwatchCard : Border
        {
            public string ThemeName { get; }
            private readonly Border _preview;
            private readonly Border _previewSurface;
            private readonly Border _previewAccent;
            private readonly TextBlock _name;
            private readonly TextBlock _kind;
            private readonly PathIcon _check;
            private bool _selected;
            private bool _hovered;

            public event EventHandler<string>? Chosen;

            public ThemeSwatchCard(string themeName)
            {
                ThemeName = themeName;
                Margin = new Thickness(0, 0, 10, 10);
                Padding = new Thickness(10);
                CornerRadius = new CornerRadius(10);
                BorderThickness = new Thickness(1.5);
                Cursor = new Cursor(StandardCursorType.Hand);
                Focusable = true;
                RenderTransformOrigin = RelativePoint.Center;
                RenderTransform = UiAnim.Identity;
                Transitions = UiAnim.CreateControlTransitions();

                ThemePalette preview = ThemeManager.GetPalette(themeName);
                _previewAccent = new Border
                {
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(8, 0, 8, 8),
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                _previewSurface = new Border
                {
                    Height = 22,
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(8, 8, 8, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                    BorderThickness = new Thickness(1)
                };
                var previewGrid = new Grid();
                previewGrid.Children.Add(_previewSurface);
                previewGrid.Children.Add(_previewAccent);
                _preview = new Border
                {
                    Height = 52,
                    CornerRadius = new CornerRadius(7),
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                    Child = previewGrid
                };

                _name = new TextBlock { Text = themeName, FontSize = 13, FontWeight = FontWeight.SemiBold };
                _kind = new TextBlock
                {
                    Text = string.Equals(themeName, "Device", StringComparison.OrdinalIgnoreCase)
                        ? "Follows system"
                        : (preview.IsLight ? "Light" : "Dark"),
                    FontSize = 11
                };
                _check = SvgIcons.Create(SvgIcons.CheckCircle, 16, Brushes.White);
                _check.IsVisible = false;

                var labelRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                var labelStack = new StackPanel { Spacing = 1, Children = { _name, _kind } };
                Grid.SetColumn(labelStack, 0);
                Grid.SetColumn(_check, 1);
                labelRow.Children.Add(labelStack);
                labelRow.Children.Add(_check);

                Child = new StackPanel { Spacing = 8, Children = { _preview, labelRow } };

                UiSafeClick.Attach(
                    this,
                    (hovered, pressed) =>
                    {
                        _hovered = hovered;
                        RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                        ApplyTheme(ThemeManager.Current);
                    },
                    _ => Chosen?.Invoke(this, ThemeName));
                KeyDown += (_, e) =>
                {
                    if (e.Key == Avalonia.Input.Key.Enter || e.Key == Avalonia.Input.Key.Space)
                    {
                        e.Handled = true;
                        Chosen?.Invoke(this, ThemeName);
                    }
                };

                ApplyTheme(ThemeManager.Current);
            }

            public void SetSelected(bool selected)
            {
                _selected = selected;
                ApplyTheme(ThemeManager.Current);
            }

            public void ApplyTheme(ThemePalette current)
            {
                ThemePalette preview = ThemeManager.GetPalette(ThemeName);
                _preview.Background = preview.BgPrimaryBrush;
                _preview.BorderBrush = preview.BorderBrush;
                _previewSurface.Background = preview.SurfaceBrush;
                _previewSurface.BorderBrush = preview.BorderBrush;
                _previewAccent.Background = preview.AccentBrush;

                if (_selected)
                {
                    Background = new SolidColorBrush(Color.FromArgb(36, current.Accent.R, current.Accent.G, current.Accent.B));
                    BorderBrush = current.AccentBrush;
                    _check.Foreground = current.AccentBrush;
                    _check.IsVisible = true;
                }
                else
                {
                    Background = _hovered ? current.SurfaceHoverBrush : current.SurfaceAltBrush;
                    BorderBrush = current.BorderBrush;
                    _check.IsVisible = false;
                }
                _name.Foreground = current.TextPrimaryBrush;
                _kind.Foreground = current.TextMutedBrush;
            }
        }
    }
}
