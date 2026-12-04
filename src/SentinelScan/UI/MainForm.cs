using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;
using SentinelScan.UI.Views;

namespace SentinelScan.UI
{
    public sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DwmwaUseImmersiveDarkMode = 20;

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

        private readonly Panel _headerPanel;
        private readonly ThemeDropdownControl _themeDropdown;
        private readonly ModernButton _updateHeaderBtn;
        private readonly ModernButton _layoutBtn;
        private readonly ModernButton _settingsBtn;

        private readonly Panel _sidebarPanel;
        private readonly Panel _topbarNavPanel;
        private readonly Panel _statusPanel;
        private readonly Label _statusLeftLabel;
        private readonly Label _statusRightLabel;
        private readonly Panel _contentHost;
        private readonly ToolTip _toolTip;

        private readonly List<SidebarNavButton> _navButtons = new List<SidebarNavButton>();
        private readonly Dictionary<string, ThemedViewBase> _views = new Dictionary<string, ThemedViewBase>(StringComparer.OrdinalIgnoreCase);

        private readonly DashboardView _dashboardView;
        private readonly ScanView _scanView;
        private readonly AboutView _aboutView;
        private readonly SettingsView _settingsView;

        private string _activePageKey = "Dashboard";
        private Icon? _windowIcon;

        public MainForm()
        {
            _store = new AppDataStore();
            _definitions = new DefinitionsService(_store);
            _quarantine = new QuarantineService(_store);
            _scanner = new HeuristicScannerService(_store, _definitions);
            _realtimeMonitor = new RealtimeMonitorService(_store, _scanner, _quarantine);
            _processInspector = new ProcessInspectorService();
            _startupInspector = new StartupInspectorService(_store);
            _firewallInspector = new FirewallInspectorService();
            _shredder = new ShredderService();
            _updateChecker = new UpdateCheckerService(_store);

            ThemeManager.SetTheme(_store.Settings.ThemeName);

            Text = "SentinelScan v6.1.0";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1292, 825);
            MinimumSize = new Size(1060, 700);
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            _toolTip = new ToolTip();

            // Header bar
            _headerPanel = new BufferedPanel
            {
                Dock = DockStyle.Top,
                Height = 68
            };
            _headerPanel.Paint += OnHeaderPaint;

            _themeDropdown = new ThemeDropdownControl
            {
                SelectedTheme = ThemeManager.Current.Name,
                Size = new Size(148, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _themeDropdown.SelectedThemeChanged += (_, themeName) =>
            {
                _store.Settings.ThemeName = themeName;
                _store.SaveSettings();
                ThemeManager.SetTheme(themeName);
            };

            _updateHeaderBtn = new ModernButton
            {
                Text = string.Empty,
                Icon = UiIcon.UpdateArrows,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Size = new Size(38, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _toolTip.SetToolTip(_updateHeaderBtn, "Check for Updates");
            _updateHeaderBtn.Click += async (_, _) => await TriggerInteractiveUpdateCheckAsync();

            _layoutBtn = new ModernButton
            {
                Text = string.Empty,
                Icon = UiIcon.Hamburger,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Size = new Size(38, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _toolTip.SetToolTip(_layoutBtn, "Switch navigation layout (Sidebar / Compact / Topbar)");
            _layoutBtn.Click += (_, _) => CycleLayoutMode();

            _settingsBtn = new ModernButton
            {
                Text = string.Empty,
                Icon = UiIcon.Gear,
                Variant = ButtonVariant.Surface,
                CornerRadius = 7f,
                Size = new Size(38, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _toolTip.SetToolTip(_settingsBtn, "Settings");
            _settingsBtn.Click += (_, _) => NavigateTo("Settings");

            _headerPanel.Controls.Add(_themeDropdown);
            _headerPanel.Controls.Add(_updateHeaderBtn);
            _headerPanel.Controls.Add(_layoutBtn);
            _headerPanel.Controls.Add(_settingsBtn);
            _headerPanel.Resize += (_, _) => PositionHeaderRightControls();

            // Bottom status bar
            _statusPanel = new BufferedPanel
            {
                Dock = DockStyle.Bottom,
                Height = 28
            };
            _statusPanel.Paint += OnStatusPaint;

            _statusLeftLabel = new Label
            {
                Text = "Ready.",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(12, 6)
            };

            _statusRightLabel = new Label
            {
                Text = "Layout: sidebar",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Size = new Size(180, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            _statusPanel.Controls.Add(_statusLeftLabel);
            _statusPanel.Controls.Add(_statusRightLabel);
            _statusPanel.Resize += (_, _) =>
            {
                _statusRightLabel.Location = new Point(_statusPanel.ClientSize.Width - _statusRightLabel.Width - 12, 4);
            };

            // Left sidebar & optional horizontal topbar
            _sidebarPanel = new BufferedPanel
            {
                Dock = DockStyle.Left,
                Width = 212
            };

            _topbarNavPanel = new BufferedPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                Visible = false
            };
            _topbarNavPanel.Paint += OnTopbarNavPaint;

            // Content host
            _contentHost = new BufferedPanel
            {
                Dock = DockStyle.Fill
            };

            // Create navigation buttons matching screenshot order
            CreateNavItems();

            // Instantiate views
            _dashboardView = new DashboardView(_store, _quarantine);
            _scanView = new ScanView(_store, _scanner, _quarantine, _definitions);
            var realtimeView = new RealtimeView(_store, _realtimeMonitor);
            var processesView = new ProcessesView(_processInspector);
            var quarantineView = new QuarantineView(_quarantine);
            var shredderView = new ShredderView(_shredder);
            var startupView = new StartupView(_startupInspector);
            var firewallView = new FirewallView(_firewallInspector);
            var historyView = new HistoryView(_store);
            var definitionsView = new DefinitionsView(_definitions);
            _aboutView = new AboutView(_store, _updateChecker);
            _settingsView = new SettingsView(_store);

            RegisterView("Dashboard", _dashboardView);
            RegisterView("Scan", _scanView);
            RegisterView("Realtime", realtimeView);
            RegisterView("Processes", processesView);
            RegisterView("Quarantine", quarantineView);
            RegisterView("Shredder", shredderView);
            RegisterView("Startup", startupView);
            RegisterView("Firewall", firewallView);
            RegisterView("History", historyView);
            RegisterView("Definitions", definitionsView);
            RegisterView("About", _aboutView);
            RegisterView("Settings", _settingsView);

            // Wire cross-view actions
            _dashboardView.StartScanModeRequested += (_, mode) =>
            {
                NavigateTo("Scan");
                _scanView.StartModeScan(mode);
            };
            _dashboardView.StartPathScanRequested += (_, targetPath) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(targetPath);
            };
            _dashboardView.NavigateRequested += (_, pageKey) => NavigateTo(pageKey);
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
            startupView.ScanTargetRequested += (_, targetPath) =>
            {
                NavigateTo("Scan");
                _scanView.StartCustomScan(targetPath);
            };

            firewallView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            historyView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            definitionsView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _aboutView.StatusMessageChanged += (_, msg) => SetStatusText(msg);

            _settingsView.StatusMessageChanged += (_, msg) => SetStatusText(msg);
            _settingsView.CheckUpdatesRequested += async (_, _) => await TriggerInteractiveUpdateCheckAsync();
            _settingsView.SettingsApplied += (_, _) =>
            {
                _themeDropdown.SelectedTheme = ThemeManager.Current.Name;
                ApplyLayoutMode(_store.Settings.Layout);
            };

            // Add root layout panels in proper WinForms z-order (Fill first, then Topbar/Sidebar, then Header/Status)
            Controls.Add(_contentHost);
            Controls.Add(_topbarNavPanel);
            Controls.Add(_sidebarPanel);
            Controls.Add(_statusPanel);
            Controls.Add(_headerPanel);

            PositionHeaderRightControls();
            _statusRightLabel.Location = new Point(_statusPanel.ClientSize.Width - _statusRightLabel.Width - 12, 4);

            ThemeManager.ThemeChanged += OnGlobalThemeChanged;

            ApplyThemeToShell(ThemeManager.Current);
            ApplyLayoutMode(_store.Settings.Layout);
            NavigateTo("Dashboard");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateNativeTitleBarDarkMode(!ThemeManager.Current.IsLight);
            RefreshWindowIcon();
        }

        private void UpdateNativeTitleBarDarkMode(bool dark)
        {
            try
            {
                if (IsHandleCreated)
                {
                    int flag = dark ? 1 : 0;
                    DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref flag, sizeof(int));
                }
            }
            catch
            {
                // Safely ignore on older Windows builds without DWM immersive dark mode
            }
        }

        private void RefreshWindowIcon()
        {
            try
            {
                Icon? prev = _windowIcon;
                _windowIcon = IconRenderer.CreateAppWindowIcon(ThemeManager.Current.Accent);
                Icon = _windowIcon;
                prev?.Dispose();
            }
            catch
            {
                // Ignore icon generation failure
            }
        }

        private void CreateNavItems()
        {
            (string Key, string Title, UiIcon Icon)[] items =
            {
                ("Dashboard", "Dashboard", UiIcon.Dashboard),
                ("Scan", "Scan", UiIcon.Scan),
                ("Realtime", "Real-time", UiIcon.Realtime),
                ("Processes", "Processes", UiIcon.Processes),
                ("Quarantine", "Quarantine", UiIcon.Quarantine),
                ("Shredder", "Shredder", UiIcon.Shredder),
                ("Startup", "Startup", UiIcon.Startup),
                ("Firewall", "Firewall", UiIcon.Firewall),
                ("History", "History", UiIcon.History),
                ("Definitions", "Definitions", UiIcon.Definitions),
                ("About", "About", UiIcon.About)
            };

            foreach (var spec in items)
            {
                string capturedKey = spec.Key;
                var btn = new SidebarNavButton(spec.Key, spec.Title, spec.Icon);
                btn.Click += (_, _) => NavigateTo(capturedKey);
                _toolTip.SetToolTip(btn, spec.Title);
                _navButtons.Add(btn);
            }
        }

        private void RegisterView(string key, ThemedViewBase view)
        {
            _views[key] = view;
        }

        public void NavigateTo(string pageKey)
        {
            if (!_views.TryGetValue(pageKey, out ThemedViewBase? nextView))
            {
                return;
            }

            foreach (SidebarNavButton btn in _navButtons)
            {
                btn.IsSelected = string.Equals(btn.PageKey, pageKey, StringComparison.OrdinalIgnoreCase);
            }

            if (!string.Equals(_activePageKey, pageKey, StringComparison.OrdinalIgnoreCase) || _contentHost.Controls.Count == 0)
            {
                _activePageKey = pageKey;
                _contentHost.SuspendLayout();
                _contentHost.Controls.Clear();
                _contentHost.Controls.Add(nextView);
                _contentHost.ResumeLayout();
            }

            nextView.OnNavigatedTo();
        }

        private void CycleLayoutMode()
        {
            LayoutMode next = _store.Settings.Layout switch
            {
                LayoutMode.Sidebar => LayoutMode.Compact,
                LayoutMode.Compact => LayoutMode.Topbar,
                _ => LayoutMode.Sidebar
            };

            _store.Settings.Layout = next;
            _store.SaveSettings();
            ApplyLayoutMode(next);
        }

        private void ApplyLayoutMode(LayoutMode mode)
        {
            _sidebarPanel.SuspendLayout();
            _topbarNavPanel.SuspendLayout();

            _sidebarPanel.Controls.Clear();
            _topbarNavPanel.Controls.Clear();

            if (mode == LayoutMode.Topbar)
            {
                _sidebarPanel.Visible = false;
                _topbarNavPanel.Visible = true;

                int x = 16;
                foreach (SidebarNavButton btn in _navButtons)
                {
                    btn.CompactMode = false;
                    btn.Bounds = new Rectangle(x, 6, 108, 35);
                    _topbarNavPanel.Controls.Add(btn);
                    x += 112;
                }

                _statusRightLabel.Text = "Layout: topbar";
            }
            else if (mode == LayoutMode.Compact)
            {
                _topbarNavPanel.Visible = false;
                _sidebarPanel.Visible = true;
                _sidebarPanel.Width = 66;

                int y = 16;
                foreach (SidebarNavButton btn in _navButtons)
                {
                    btn.CompactMode = true;
                    btn.Bounds = new Rectangle(11, y, 44, 40);
                    _sidebarPanel.Controls.Add(btn);
                    y += 45;
                }

                _statusRightLabel.Text = "Layout: compact";
            }
            else
            {
                _topbarNavPanel.Visible = false;
                _sidebarPanel.Visible = true;
                _sidebarPanel.Width = 212;

                int y = 16;
                foreach (SidebarNavButton btn in _navButtons)
                {
                    btn.CompactMode = false;
                    btn.Bounds = new Rectangle(10, y, 192, 40);
                    _sidebarPanel.Controls.Add(btn);
                    y += 45;
                }

                _statusRightLabel.Text = "Layout: sidebar";
            }

            _sidebarPanel.ResumeLayout();
            _topbarNavPanel.ResumeLayout();
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_store.Settings.CheckUpdatesOnStartup)
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync();
                _aboutView.ApplyUpdateResult(res, showPopup: false);
                if (res.State == UpdateState.UpdateAvailable)
                {
                    SetStatusText($"Update available: v{res.LatestVersion} — open About to view release.");
                }
            }
        }

        private async System.Threading.Tasks.Task TriggerInteractiveUpdateCheckAsync()
        {
            NavigateTo("About");
            await _aboutView.RunUpdateCheckAsync(showPopupOnResult: true);
        }

        private void PositionHeaderRightControls()
        {
            int rightEdge = _headerPanel.ClientSize.Width - 18;
            int topY = (_headerPanel.ClientSize.Height - 36) / 2;

            _settingsBtn.Location = new Point(rightEdge - _settingsBtn.Width, topY);
            _layoutBtn.Location = new Point(_settingsBtn.Left - 8 - _layoutBtn.Width, topY);
            _updateHeaderBtn.Location = new Point(_layoutBtn.Left - 8 - _updateHeaderBtn.Width, topY);
            _themeDropdown.Location = new Point(_updateHeaderBtn.Left - 10 - _themeDropdown.Width, topY);
        }

        private void SetStatusText(string message)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetStatusText(message)));
                return;
            }

            _statusLeftLabel.Text = string.IsNullOrWhiteSpace(message) ? "Ready." : message;
        }

        private void OnGlobalThemeChanged(object? sender, EventArgs e)
        {
            ApplyThemeToShell(ThemeManager.Current);
        }

        private void ApplyThemeToShell(ThemePalette p)
        {
            BackColor = p.BgPrimary;
            _headerPanel.BackColor = p.BgHeader;
            _sidebarPanel.BackColor = p.BgSidebar;
            _topbarNavPanel.BackColor = p.BgSidebar;
            _statusPanel.BackColor = p.BgStatus;
            _contentHost.BackColor = p.BgPrimary;

            _statusLeftLabel.ForeColor = p.TextMuted;
            _statusRightLabel.ForeColor = p.TextMuted;
            _themeDropdown.SelectedTheme = p.Name;

            UpdateNativeTitleBarDarkMode(!p.IsLight);
            RefreshWindowIcon();

            foreach (ThemedViewBase view in _views.Values)
            {
                view.ApplyTheme(p);
            }

            Invalidate(true);
        }

        private void OnHeaderPaint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;

            // Blue rounded shield badge on left (matching screenshot)
            var badgeRect = new RectangleF(20f, 13f, 41f, 41f);
            using (var badgeBrush = new SolidBrush(p.Accent))
            {
                g.FillRoundedRectangle(badgeBrush, badgeRect, 10f);
            }
            IconRenderer.DrawIcon(g, UiIcon.AppShield, new RectangleF(30.5f, 22.5f, 20f, 22f), Color.White, 1.8f);

            // Title & subtitle
            using var titleFont = new Font("Segoe UI", 15f, FontStyle.Bold);
            using var titleBrush = new SolidBrush(p.TextPrimary);
            g.DrawString("SentinelScan", titleFont, titleBrush, new PointF(73f, 11f));

            using var subFont = new Font("Segoe UI", 8.75f, FontStyle.Regular);
            using var subBrush = new SolidBrush(p.TextMuted);
            g.DrawString("v6.1.0 · offline heuristic scanner", subFont, subBrush, new PointF(75f, 39f));

            // Bottom 1px divider
            using var linePen = new Pen(p.Border, 1f);
            g.DrawLine(linePen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        }

        private void OnTopbarNavPaint(object? sender, PaintEventArgs e)
        {
            using var linePen = new Pen(ThemeManager.Current.Border, 1f);
            e.Graphics.DrawLine(linePen, 0, _topbarNavPanel.Height - 1, _topbarNavPanel.Width, _topbarNavPanel.Height - 1);
        }

        private void OnStatusPaint(object? sender, PaintEventArgs e)
        {
            using var linePen = new Pen(ThemeManager.Current.Border, 1f);
            e.Graphics.DrawLine(linePen, 0, 0, _statusPanel.Width, 0);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _realtimeMonitor.Dispose();
            _windowIcon?.Dispose();
            ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
            base.OnFormClosing(e);
        }

        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.OptimizedDoubleBuffer,
                    true);
                DoubleBuffered = true;
            }
        }
    }
}
