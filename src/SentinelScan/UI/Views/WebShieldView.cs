using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class WebShieldView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly WebProtectionService _webService;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;
        private readonly ActionButton _toggleShieldBtn;
        private readonly ActionButton _refreshBtn;

        private readonly StatCardWidget _activeConnCard;
        private readonly StatCardWidget _httpsConnCard;
        private readonly StatCardWidget _suspiciousConnCard;
        private readonly StatCardWidget _blockedTargetsCard;

        private readonly TabPillButton _tabLive;
        private readonly TabPillButton _tabScanner;
        private readonly TabPillButton _tabBlocked;
        private string _activeTab = "Live";

        // Page 1: Live Connections + Inspector
        private readonly Grid _livePage;
        private readonly TextBox _filterBox;
        private readonly ModernTableWidget _connTable;
        private readonly Border _inspectorCard;
        private readonly Border _inspBanner;
        private readonly PathIcon _inspBannerIcon;
        private readonly TextBlock _inspBannerTitle;
        private readonly TextBlock _inspBannerSub;
        private readonly TextBlock _inspProcVal;
        private readonly TextBlock _inspDomainVal;
        private readonly TextBlock _inspEndpointVal;
        private readonly TextBlock _inspReasonVal;
        private readonly ActionButton _blockIpBtn;
        private readonly ActionButton _blockDomainBtn;
        private readonly ActionButton _trustTargetBtn;
        private readonly ActionButton _scanProcBtn;
        private readonly ActionButton _copyIpBtn;

        // Page 2: URL / Domain / IP Scanner
        private readonly Border _scannerPage;
        private readonly TextBox _urlInputBox;
        private readonly ActionButton _runSiteScanBtn;
        private readonly ActionButton _blockScannedBtn;
        private readonly Border _reportBanner;
        private readonly PathIcon _reportIcon;
        private readonly TextBlock _reportVerdictTitle;
        private readonly TextBlock _reportSummaryText;
        private readonly TextBlock _reportIpsVal;
        private readonly TextBlock _reportTlsVal;
        private readonly TextBlock _reportHttpVal;
        private readonly TextBlock _reportFlagsVal;
        private string _lastScannedHostOrIp = string.Empty;

        // Page 3: Blocked Sites & IPs
        private readonly Grid _blockedPage;
        private readonly TextBox _manualBlockBox;
        private readonly ActionButton _addBlockBtn;
        private readonly ActionButton _unblockBtn;
        private readonly ModernTableWidget _blockedTable;

        private readonly List<TextBlock> _metaLabels = new List<TextBlock>();
        private readonly List<Border> _innerBoxes = new List<Border>();
        private WebConnectionEntry? _selectedConnection;

        public event EventHandler<string>? StatusMessageChanged;
        public event EventHandler<string>? ScanProcessBinaryRequested;

        public WebShieldView(AppDataStore store, WebProtectionService webService)
        {
            _store = store;
            _webService = webService;

            var rootGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*"),
                Margin = new Thickness(26, 20, 26, 22)
            };

            // Row 0: Header + Controls
            var topGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 16)
            };

            var titleStack = new StackPanel { Spacing = 4 };
            _titleBlock = new TextBlock
            {
                Text = "Web & IP Shield",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Real-time outbound IP & domain monitor, live phishing/TLS site scanner, and active OS firewall & hosts blocker.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };
            titleStack.Children.Add(_titleBlock);
            titleStack.Children.Add(_subtitleBlock);
            Grid.SetColumn(titleStack, 0);

            var topBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center
            };
            _toggleShieldBtn = new ActionButton("Pause Web Shield", SvgIcons.Globe, ActionButtonStyle.PrimaryBlue, 158, 38);
            _toggleShieldBtn.Clicked += (_, _) => ToggleMonitoring();

            _refreshBtn = new ActionButton("Refresh", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 108, 38);
            _refreshBtn.Clicked += async (_, _) => await _webService.RefreshNowAsync();

            topBtns.Children.Add(_toggleShieldBtn);
            topBtns.Children.Add(_refreshBtn);
            Grid.SetColumn(topBtns, 1);

            topGrid.Children.Add(titleStack);
            topGrid.Children.Add(topBtns);
            Grid.SetRow(topGrid, 0);

            // Row 1: Responsive 4-column Stat Cards
            var statsGrid = new UniformGrid
            {
                Columns = 4,
                Margin = new Thickness(0, 0, 0, 16)
            };
            _activeConnCard = new StatCardWidget("Live Connections", "0", StatStripeKind.Blue) { Margin = new Thickness(0, 0, 10, 0) };
            _httpsConnCard = new StatCardWidget("Encrypted HTTPS", "0", StatStripeKind.Green) { Margin = new Thickness(4, 0, 6, 0) };
            _suspiciousConnCard = new StatCardWidget("Suspicious / Alerts", "0", StatStripeKind.Red) { Margin = new Thickness(6, 0, 4, 0) };
            _blockedTargetsCard = new StatCardWidget("Blocked Sites & IPs", "0", StatStripeKind.Amber) { Margin = new Thickness(10, 0, 0, 0) };

            statsGrid.Children.Add(_activeConnCard);
            statsGrid.Children.Add(_httpsConnCard);
            statsGrid.Children.Add(_suspiciousConnCard);
            statsGrid.Children.Add(_blockedTargetsCard);
            Grid.SetRow(statsGrid, 1);

            // Row 2: 3 Sub-Tabs + Search Filter
            var tabToolbar = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var tabsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            _tabLive = new TabPillButton("Live", "Live Connections", SvgIcons.Globe) { Margin = new Thickness(0, 0, 8, 6), IsSelected = true };
            _tabScanner = new TabPillButton("Scanner", "Website & IP Scanner", SvgIcons.Scan, Color.FromRgb(124, 92, 255)) { Margin = new Thickness(0, 0, 8, 6) };
            _tabBlocked = new TabPillButton("Blocked", "Blocked Sites & IPs", SvgIcons.Ban, Color.FromRgb(239, 83, 80)) { Margin = new Thickness(0, 0, 8, 6) };

            _tabLive.Selected += (_, k) => SwitchTab(k);
            _tabScanner.Selected += (_, k) => SwitchTab(k);
            _tabBlocked.Selected += (_, k) => SwitchTab(k);

            tabsWrap.Children.Add(_tabLive);
            tabsWrap.Children.Add(_tabScanner);
            tabsWrap.Children.Add(_tabBlocked);
            Grid.SetColumn(tabsWrap, 0);

            _filterBox = new TextBox
            {
                Width = 240,
                Height = 36,
                CornerRadius = new CornerRadius(8),
                Watermark = "Filter IP, domain, or app...",
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _filterBox.TextChanged += (_, _) => RenderLiveTable(_webService.GetCurrentConnections());
            Grid.SetColumn(_filterBox, 1);

            tabToolbar.Children.Add(tabsWrap);
            tabToolbar.Children.Add(_filterBox);
            Grid.SetRow(tabToolbar, 2);

            // Row 3: Multi-Page Content Host
            var pageHost = new Grid();

            // --- Page 1: Live Connections Split (Responsive 2.25* : 1*) ---
            _livePage = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("2.25*,12,1*")
            };

            _connTable = new ModernTableWidget(
                new TableColumnSpec("VERDICT", new GridLength(1.15, GridUnitType.Star)),
                new TableColumnSpec("APPLICATION", new GridLength(1.15, GridUnitType.Star)),
                new TableColumnSpec("SITE / HOSTNAME", new GridLength(1.55, GridUnitType.Star)),
                new TableColumnSpec("REMOTE IP : PORT", new GridLength(1.25, GridUnitType.Star)),
                new TableColumnSpec("PROTOCOL", new GridLength(95)))
            {
                EmptyMessage = "Scanning active outbound network connections...",
                EmptySubMessage = "Browsers and apps communicating with remote servers appear here automatically."
            };
            _connTable.SelectionChanged += (_, tag) =>
            {
                _selectedConnection = tag as WebConnectionEntry;
                UpdateConnectionInspector();
            };
            Grid.SetColumn(_connTable, 0);

            // Connection Inspector Card
            _inspBannerIcon = SvgIcons.Create(SvgIcons.Globe, 20, Brushes.White);
            _inspBannerTitle = new TextBlock { Text = "Select a Connection", FontSize = 14, FontWeight = FontWeight.Bold };
            _inspBannerSub = new TextBlock { Text = "Click any active row to inspect or block", FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

            var bannerRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var bannerIconWrap = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 10, 0),
                Child = _inspBannerIcon
            };
            _innerBoxes.Add(bannerIconWrap);
            var bannerTxt = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _inspBannerTitle, _inspBannerSub } };
            Grid.SetColumn(bannerIconWrap, 0);
            Grid.SetColumn(bannerTxt, 1);
            bannerRow.Children.Add(bannerIconWrap);
            bannerRow.Children.Add(bannerTxt);

            _inspBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10),
                Child = bannerRow
            };

            _inspProcVal = new TextBlock { Text = "—", FontSize = 12.5, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
            _inspDomainVal = new TextBlock { Text = "—", FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
            _inspEndpointVal = new TextBlock { Text = "—", FontSize = 12.5, FontFamily = new FontFamily("Consolas, Menlo, Monospace"), TextWrapping = TextWrapping.Wrap };
            _inspReasonVal = new TextBlock { Text = "Select any connection on the left to inspect its remote IP, resolved hostname, owning process, and threat assessment.", FontSize = 12, TextWrapping = TextWrapping.Wrap, LineHeight = 18 };

            var actionWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _blockIpBtn = new ActionButton("Block IP", SvgIcons.Ban, ActionButtonStyle.Danger, 0, 34, 7) { Margin = new Thickness(0, 0, 8, 8), IsActionEnabled = false };
            _blockDomainBtn = new ActionButton("Block Domain", SvgIcons.Ban, ActionButtonStyle.Surface, 0, 34, 7) { Margin = new Thickness(0, 0, 8, 8), IsActionEnabled = false };
            _trustTargetBtn = new ActionButton("Trust", SvgIcons.ShieldCheck, ActionButtonStyle.Surface, 0, 34, 7) { Margin = new Thickness(0, 0, 8, 8), IsActionEnabled = false };
            _scanProcBtn = new ActionButton("Scan App", SvgIcons.Scan, ActionButtonStyle.Surface, 0, 34, 7) { Margin = new Thickness(0, 0, 8, 8), IsActionEnabled = false };
            _copyIpBtn = new ActionButton("Copy IP", SvgIcons.Copy, ActionButtonStyle.Surface, 0, 34, 7) { Margin = new Thickness(0, 0, 8, 8), IsActionEnabled = false };

            _blockIpBtn.Clicked += async (_, _) => await BlockSelectedConnectionTargetAsync(blockIp: true);
            _blockDomainBtn.Clicked += async (_, _) => await BlockSelectedConnectionTargetAsync(blockIp: false);
            _trustTargetBtn.Clicked += (_, _) => TrustSelectedConnectionTarget();
            _scanProcBtn.Clicked += (_, _) =>
            {
                if (_selectedConnection != null && !string.IsNullOrWhiteSpace(_selectedConnection.ProcessPath))
                {
                    ScanProcessBinaryRequested?.Invoke(this, _selectedConnection.ProcessPath);
                }
            };
            _copyIpBtn.Clicked += async (_, _) =>
            {
                if (_selectedConnection == null) return;
                TopLevel? top = TopLevel.GetTopLevel(this);
                if (top?.Clipboard != null)
                {
                    await top.Clipboard.SetTextAsync(_selectedConnection.RemoteIp);
                    StatusMessageChanged?.Invoke(this, $"Copied remote IP {_selectedConnection.RemoteIp} to clipboard.");
                }
            };

            actionWrap.Children.Add(_blockIpBtn);
            actionWrap.Children.Add(_blockDomainBtn);
            actionWrap.Children.Add(_trustTargetBtn);
            actionWrap.Children.Add(_scanProcBtn);
            actionWrap.Children.Add(_copyIpBtn);

            var inspStack = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(16, 16, 22, 16),
                Children =
                {
                    _inspBanner,
                    MakeMetaLabel("OWNING APPLICATION"),
                    _inspProcVal,
                    MakeMetaLabel("RESOLVED DOMAIN / HOST"),
                    _inspDomainVal,
                    MakeMetaLabel("REMOTE IP & LOCAL SOCKET"),
                    _inspEndpointVal,
                    MakeMetaLabel("WEB SHIELD ASSESSMENT"),
                    _inspReasonVal,
                    MakeMetaLabel("PROTECTION ACTIONS"),
                    actionWrap
                }
            };

            _inspectorCard = new Border
            {
                MinWidth = 310,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Child = new ScrollViewer { Content = inspStack }
            };
            Grid.SetColumn(_inspectorCard, 2);

            _livePage.Children.Add(_connTable);
            _livePage.Children.Add(_inspectorCard);

            // --- Page 2: Live URL / Site & IP Reputation Scanner ---
            var urlBarGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,10,Auto,8,Auto"),
                Margin = new Thickness(0, 0, 0, 16)
            };

            _urlInputBox = new TextBox
            {
                Height = 40,
                CornerRadius = new CornerRadius(8),
                Watermark = "Enter any URL, domain, or IP (e.g. https://github.com, 1.1.1.1, suspicious-site.xyz)...",
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _urlInputBox.KeyDown += async (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    await RunLiveSiteScanAsync();
                }
            };
            Grid.SetColumn(_urlInputBox, 0);

            _runSiteScanBtn = new ActionButton("Inspect Site / IP", SvgIcons.Scan, ActionButtonStyle.PrimaryBlue, 160, 40);
            _runSiteScanBtn.Clicked += async (_, _) => await RunLiveSiteScanAsync();
            Grid.SetColumn(_runSiteScanBtn, 2);

            _blockScannedBtn = new ActionButton("Block Target", SvgIcons.Ban, ActionButtonStyle.Danger, 138, 40)
            {
                IsActionEnabled = false
            };
            _blockScannedBtn.Clicked += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(_lastScannedHostOrIp)) return;
                var res = await _webService.BlockTargetAsync(_lastScannedHostOrIp, "Blocked from Site & IP Scanner");
                RefreshBlockedTable();
                StatusMessageChanged?.Invoke(this, res.Message);
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Web Shield Blocklist", res.Message);
            };
            Grid.SetColumn(_blockScannedBtn, 4);

            urlBarGrid.Children.Add(_urlInputBox);
            urlBarGrid.Children.Add(_runSiteScanBtn);
            urlBarGrid.Children.Add(_blockScannedBtn);

            _reportIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 24, Brushes.White);
            _reportVerdictTitle = new TextBlock { Text = "Ready to Inspect Any Website or IP Address", FontSize = 16, FontWeight = FontWeight.Bold };
            _reportSummaryText = new TextBlock
            {
                Text = "Checks live DNS resolution, HTTPS/TLS X.509 certificate validity & expiration, sneaky cross-domain HTTP redirects, Punycode lookalike domains, and IP-logger tricks.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };

            var repHeadGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var repIconBox = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 14, 0),
                Child = _reportIcon
            };
            _innerBoxes.Add(repIconBox);
            var repTxtStack = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = { _reportVerdictTitle, _reportSummaryText } };
            Grid.SetColumn(repIconBox, 0);
            Grid.SetColumn(repTxtStack, 1);
            repHeadGrid.Children.Add(repIconBox);
            repHeadGrid.Children.Add(repTxtStack);

            _reportBanner = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14),
                Child = repHeadGrid
            };

            _reportIpsVal = new TextBlock { Text = "—", FontSize = 13, TextWrapping = TextWrapping.Wrap };
            _reportTlsVal = new TextBlock { Text = "—", FontSize = 13, TextWrapping = TextWrapping.Wrap };
            _reportHttpVal = new TextBlock { Text = "—", FontSize = 13, TextWrapping = TextWrapping.Wrap };
            _reportFlagsVal = new TextBlock { Text = "—", FontSize = 13, LineHeight = 21, TextWrapping = TextWrapping.Wrap };

            var detailsGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 4, 0, 4) };
            detailsGrid.Children.Add(BuildReportDetailBox("RESOLVED IP ADDRESSES", _reportIpsVal, new Thickness(0, 0, 8, 0)));
            detailsGrid.Children.Add(BuildReportDetailBox("TLS / SSL CERTIFICATE", _reportTlsVal, new Thickness(4, 0, 4, 0)));
            detailsGrid.Children.Add(BuildReportDetailBox("HTTP STATUS & REDIRECTS", _reportHttpVal, new Thickness(8, 0, 0, 0)));

            var scannerStack = new StackPanel
            {
                Spacing = 14,
                Margin = new Thickness(20, 18, 22, 18),
                Children =
                {
                    urlBarGrid,
                    _reportBanner,
                    detailsGrid,
                    MakeMetaLabel("SECURITY & PHISHING ANALYSIS"),
                    _reportFlagsVal
                }
            };

            _scannerPage = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                IsVisible = false,
                Child = new ScrollViewer { Content = scannerStack }
            };

            // --- Page 3: Blocked Sites & IPs Manager ---
            _blockedPage = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,*"),
                IsVisible = false
            };

            var addBlockRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,10,Auto,8,Auto"),
                Margin = new Thickness(0, 0, 0, 12)
            };
            _manualBlockBox = new TextBox
            {
                Height = 38,
                CornerRadius = new CornerRadius(8),
                Watermark = "Enter a malicious domain (e.g. bad-site.xyz) or IP (e.g. 198.51.100.25) to block...",
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_manualBlockBox, 0);

            _addBlockBtn = new ActionButton("Block Site / IP", SvgIcons.Ban, ActionButtonStyle.Danger, 150, 38);
            _addBlockBtn.Clicked += async (_, _) =>
            {
                string raw = _manualBlockBox.Text ?? string.Empty;
                var res = await _webService.BlockTargetAsync(raw, "Manually added in Web Shield");
                if (res.Saved)
                {
                    _manualBlockBox.Text = string.Empty;
                    RefreshBlockedTable();
                }
                StatusMessageChanged?.Invoke(this, res.Message);
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Web Shield Blocklist", res.Message);
            };
            Grid.SetColumn(_addBlockBtn, 2);

            _unblockBtn = new ActionButton("Unblock Selected", SvgIcons.CheckCircle, ActionButtonStyle.Surface, 152, 38);
            _unblockBtn.Clicked += async (_, _) =>
            {
                if (_blockedTable.SelectedTag is not BlockedWebTarget sel)
                {
                    await ModalDialog.ShowInfoAsync(OwnerWindow, "Web Shield", "Select a blocked domain or IP row first.");
                    return;
                }
                var res = await _webService.UnblockTargetAsync(sel.Target);
                RefreshBlockedTable();
                StatusMessageChanged?.Invoke(this, res.Message);
            };
            Grid.SetColumn(_unblockBtn, 4);

            addBlockRow.Children.Add(_manualBlockBox);
            addBlockRow.Children.Add(_addBlockBtn);
            addBlockRow.Children.Add(_unblockBtn);
            Grid.SetRow(addBlockRow, 0);

            _blockedTable = new ModernTableWidget(
                new TableColumnSpec("TYPE", new GridLength(105)),
                new TableColumnSpec("BLOCKED DOMAIN OR IP", new GridLength(1.6, GridUnitType.Star)),
                new TableColumnSpec("PROTECTION ENFORCEMENT", new GridLength(1.4, GridUnitType.Star)),
                new TableColumnSpec("REASON", new GridLength(1.6, GridUnitType.Star)),
                new TableColumnSpec("ADDED", new GridLength(145)))
            {
                EmptyMessage = "No blocked domains or IP addresses yet.",
                EmptySubMessage = "Block any suspicious IP or domain from Live Connections, Website Scanner, or the bar above."
            };
            Grid.SetRow(_blockedTable, 1);

            _blockedPage.Children.Add(addBlockRow);
            _blockedPage.Children.Add(_blockedTable);

            pageHost.Children.Add(_livePage);
            pageHost.Children.Add(_scannerPage);
            pageHost.Children.Add(_blockedPage);
            Grid.SetRow(pageHost, 3);

            rootGrid.Children.Add(topGrid);
            rootGrid.Children.Add(statsGrid);
            rootGrid.Children.Add(tabToolbar);
            rootGrid.Children.Add(pageHost);

            Content = rootGrid;

            _webService.ConnectionsUpdated += (_, snapshot) =>
            {
                Dispatcher.UIThread.Post(() => RenderLiveTable(snapshot));
            };

            UpdateToggleVisuals();
            RefreshBlockedTable();
            ApplyTheme(ThemeManager.Current);
        }

        private Border BuildReportDetailBox(string caption, TextBlock valueBlock, Thickness margin)
        {
            var box = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10),
                Margin = margin,
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children = { MakeMetaLabel(caption), valueBlock }
                }
            };
            _innerBoxes.Add(box);
            return box;
        }

        private TextBlock MakeMetaLabel(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontWeight = FontWeight.Bold
            };
            _metaLabels.Add(tb);
            return tb;
        }

        public override void OnNavigatedTo()
        {
            UpdateToggleVisuals();
            RefreshBlockedTable();
            _ = _webService.RefreshNowAsync();
        }

        private void SwitchTab(string key)
        {
            _activeTab = key;
            _tabLive.IsSelected = key == "Live";
            _tabScanner.IsSelected = key == "Scanner";
            _tabBlocked.IsSelected = key == "Blocked";

            _livePage.IsVisible = key == "Live";
            _scannerPage.IsVisible = key == "Scanner";
            _blockedPage.IsVisible = key == "Blocked";
            _filterBox.IsVisible = key == "Live";
        }

        private void ToggleMonitoring()
        {
            if (_webService.IsMonitoring)
            {
                _webService.StopMonitoring();
                _store.Settings.EnableWebProtection = false;
                StatusMessageChanged?.Invoke(this, "Web & IP Shield paused.");
            }
            else
            {
                _webService.StartMonitoring();
                _store.Settings.EnableWebProtection = true;
                StatusMessageChanged?.Invoke(this, "Web & IP Shield active — monitoring outbound connections.");
            }
            _store.SaveSettings();
            UpdateToggleVisuals();
        }

        public void UpdateToggleVisuals()
        {
            if (_webService.IsMonitoring)
            {
                _toggleShieldBtn.LabelText = "Pause Web Shield";
                _toggleShieldBtn.ButtonStyle = ActionButtonStyle.Surface;
            }
            else
            {
                _toggleShieldBtn.LabelText = "Enable Web Shield";
                _toggleShieldBtn.ButtonStyle = ActionButtonStyle.PrimaryBlue;
            }
            _toggleShieldBtn.RefreshColors();
        }

        private void RenderLiveTable(IReadOnlyList<WebConnectionEntry> all)
        {
            _activeConnCard.ValueText = all.Count.ToString("N0");
            _httpsConnCard.ValueText = all.Count(c => c.RemotePort == 443 || c.RemotePort == 8443).ToString("N0");
            _suspiciousConnCard.ValueText = all.Count(c => c.RiskLevel >= WebRiskLevel.Suspicious).ToString("N0");
            _blockedTargetsCard.ValueText = _store.Settings.BlockedWebTargets.Count.ToString("N0");

            _tabLive.SetCount(all.Count);
            _tabBlocked.SetCount(_store.Settings.BlockedWebTargets.Count);

            string filter = (_filterBox.Text ?? string.Empty).Trim();
            IEnumerable<WebConnectionEntry> filtered = all;
            if (!string.IsNullOrEmpty(filter))
            {
                filtered = all.Where(c =>
                    c.RemoteIp.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    c.Domain.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    c.ProcessName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    c.Protocol.Contains(filter, StringComparison.OrdinalIgnoreCase));
            }

            string? prevId = _selectedConnection?.Id;
            _connTable.ClearRows();

            ThemePalette p = ThemeManager.Current;
            WebConnectionEntry? restoredSelection = null;

            foreach (WebConnectionEntry c in filtered.Take(250))
            {
                (string icon, Color tone) = GetRiskVisuals(c.RiskLevel, p);
                string hostDisplay = string.IsNullOrWhiteSpace(c.Domain) ? "(Direct IP — No Hostname)" : c.Domain;

                _connTable.AddRichRow(
                    new Control[]
                    {
                        ModernTableWidget.CreateBadgeCell(c.VerdictLabel, icon, tone),
                        ModernTableWidget.CreateIconTextCell($"{c.ProcessName} ({c.Pid})", SvgIcons.FileExe, p.Accent, p.TextPrimaryBrush, bold: true),
                        ModernTableWidget.CreatePlainTextCell(hostDisplay, string.IsNullOrWhiteSpace(c.Domain) ? p.TextMutedBrush : p.TextSecondaryBrush),
                        ModernTableWidget.CreatePlainTextCell($"{c.RemoteIp}:{c.RemotePort}", p.TextPrimaryBrush),
                        ModernTableWidget.CreatePlainTextCell($"{c.Protocol} · {c.State}", p.TextMutedBrush, 11.5)
                    },
                    c);

                if (prevId != null && c.Id == prevId)
                {
                    restoredSelection = c;
                }
            }

            if (restoredSelection != null)
            {
                _selectedConnection = restoredSelection;
            }
            UpdateConnectionInspector();
        }

        private void UpdateConnectionInspector()
        {
            ThemePalette p = ThemeManager.Current;
            WebConnectionEntry? c = _selectedConnection;

            if (c == null)
            {
                _inspBanner.Background = p.SurfaceAltBrush;
                _inspBanner.BorderBrush = p.BorderBrush;
                _inspBannerIcon.Data = StreamGeometry.Parse(SvgIcons.Globe);
                _inspBannerIcon.Foreground = p.AccentBrush;
                _inspBannerTitle.Text = "Select a Connection";
                _inspBannerSub.Text = "Click any active row to inspect or block";
                _inspProcVal.Text = "—";
                _inspDomainVal.Text = "—";
                _inspEndpointVal.Text = "—";
                _inspReasonVal.Text = "Select any connection on the left to inspect its remote IP, resolved hostname, owning process, and threat assessment.";

                _blockIpBtn.IsActionEnabled = false;
                _blockDomainBtn.IsActionEnabled = false;
                _trustTargetBtn.IsActionEnabled = false;
                _scanProcBtn.IsActionEnabled = false;
                _copyIpBtn.IsActionEnabled = false;
                return;
            }

            (string icon, Color tone) = GetRiskVisuals(c.RiskLevel, p);
            _inspBanner.Background = new SolidColorBrush(Color.FromArgb(34, tone.R, tone.G, tone.B));
            _inspBanner.BorderBrush = new SolidColorBrush(Color.FromArgb(120, tone.R, tone.G, tone.B));
            _inspBannerIcon.Data = StreamGeometry.Parse(icon);
            _inspBannerIcon.Foreground = new SolidColorBrush(tone);
            _inspBannerTitle.Text = $"{c.VerdictLabel.ToUpperInvariant()} · {c.RiskScore}/100";
            _inspBannerSub.Text = $"{c.Protocol} ({c.State})";

            _inspProcVal.Text = string.IsNullOrWhiteSpace(c.ProcessPath)
                ? $"{c.ProcessName} (PID {c.Pid})"
                : $"{c.ProcessName} (PID {c.Pid})\n{c.ProcessPath}";
            _inspDomainVal.Text = string.IsNullOrWhiteSpace(c.Domain) ? "No DNS domain record (Direct IP connection)" : c.Domain;
            _inspEndpointVal.Text = $"Remote: {c.RemoteIp}:{c.RemotePort}\nLocal:  {c.LocalEndpoint}";
            _inspReasonVal.Text = c.Reason;

            _blockIpBtn.IsActionEnabled = true;
            _blockDomainBtn.IsActionEnabled = !string.IsNullOrWhiteSpace(c.Domain);
            _trustTargetBtn.IsActionEnabled = true;
            _scanProcBtn.IsActionEnabled = !string.IsNullOrWhiteSpace(c.ProcessPath);
            _copyIpBtn.IsActionEnabled = true;
        }

        private async Task BlockSelectedConnectionTargetAsync(bool blockIp)
        {
            if (_selectedConnection == null) return;
            string target = blockIp ? _selectedConnection.RemoteIp : _selectedConnection.Domain;
            if (string.IsNullOrWhiteSpace(target)) return;

            bool confirm = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                $"Block {(blockIp ? "IP Address" : "Domain")}",
                $"Block outbound traffic to '{target}'?\n\nSentinelScan will add this target to Web Shield and apply an OS network block rule.",
                "Block Now",
                dangerConfirm: true);

            if (!confirm) return;

            var res = await _webService.BlockTargetAsync(target, $"Blocked from live process {_selectedConnection.ProcessName}");
            RefreshBlockedTable();
            StatusMessageChanged?.Invoke(this, res.Message);
            await ModalDialog.ShowInfoAsync(OwnerWindow, "Web Shield", res.Message);
        }

        private void TrustSelectedConnectionTarget()
        {
            if (_selectedConnection == null) return;
            string target = !string.IsNullOrWhiteSpace(_selectedConnection.Domain)
                ? _selectedConnection.Domain
                : _selectedConnection.RemoteIp;

            if (!_store.Settings.TrustedWebTargets.Contains(target, StringComparer.OrdinalIgnoreCase))
            {
                _store.Settings.TrustedWebTargets.Add(target);
                _store.SaveSettings();
                _ = _webService.RefreshNowAsync();
                StatusMessageChanged?.Invoke(this, $"Trusted {target} in Web Shield.");
            }
        }

        private async Task RunLiveSiteScanAsync()
        {
            string input = (_urlInputBox.Text ?? string.Empty).Trim();
            _runSiteScanBtn.IsActionEnabled = false;
            _runSiteScanBtn.LabelText = "Inspecting...";
            StatusMessageChanged?.Invoke(this, $"Inspecting {input}...");

            try
            {
                SiteCheckReport rep = await _webService.AnalyzeSiteOrIpAsync(input);
                ThemePalette p = ThemeManager.Current;
                (string icon, Color tone) = GetRiskVisuals(rep.RiskLevel, p);

                _reportBanner.Background = new SolidColorBrush(Color.FromArgb(34, tone.R, tone.G, tone.B));
                _reportBanner.BorderBrush = new SolidColorBrush(Color.FromArgb(125, tone.R, tone.G, tone.B));
                _reportIcon.Data = StreamGeometry.Parse(icon);
                _reportIcon.Foreground = new SolidColorBrush(tone);
                _reportVerdictTitle.Text = $"{rep.VerdictTitle}  ·  Risk {rep.RiskScore}/100";
                _reportSummaryText.Text = rep.Summary;

                _reportIpsVal.Text = rep.ResolvedIps.Count > 0
                    ? string.Join("\n", rep.ResolvedIps)
                    : "No A/AAAA records resolved";

                if (!string.IsNullOrWhiteSpace(rep.CertificateSubject))
                {
                    string status = rep.CertificateValid ? "Valid" : "Invalid / Untrusted";
                    string exp = rep.CertificateExpiresLocal.HasValue ? rep.CertificateExpiresLocal.Value.ToString("yyyy-MM-dd") : "Unknown";
                    _reportTlsVal.Text = $"{status} · Issuer: {rep.CertificateIssuer}\nSubject: {rep.CertificateSubject}\nExpires: {exp}";
                }
                else
                {
                    _reportTlsVal.Text = rep.IsHttps ? "No TLS certificate presented" : "Plain HTTP (No TLS)";
                }

                if (rep.HttpStatusCode > 0)
                {
                    _reportHttpVal.Text = string.IsNullOrWhiteSpace(rep.RedirectTarget)
                        ? $"HTTP {rep.HttpStatusCode} (Direct response)"
                        : $"HTTP {rep.HttpStatusCode}\nRedirects to: {rep.RedirectTarget}";
                }
                else
                {
                    _reportHttpVal.Text = "No HTTP response on target port";
                }

                _reportFlagsVal.Text = rep.Flags.Count > 0
                    ? "• " + string.Join("\n• ", rep.Flags)
                    : "• Clean inspection — zero security warnings.";

                _lastScannedHostOrIp = rep.NormalizedHost;
                _blockScannedBtn.IsActionEnabled = !string.IsNullOrWhiteSpace(_lastScannedHostOrIp);
                _tabScanner.SetCount(rep.RiskScore >= 30 ? rep.Flags.Count : 0);

                StatusMessageChanged?.Invoke(this, $"Inspection complete for {rep.NormalizedHost}: {rep.VerdictTitle}");
            }
            finally
            {
                _runSiteScanBtn.IsActionEnabled = true;
                _runSiteScanBtn.LabelText = "Inspect Site / IP";
            }
        }

        private void RefreshBlockedTable()
        {
            _blockedTable.ClearRows();
            ThemePalette p = ThemeManager.Current;

            foreach (BlockedWebTarget b in _store.Settings.BlockedWebTargets)
            {
                string enforceLabel = b.EnforcedInOs
                    ? (b.TargetType == "IP" ? "Active OS Firewall Rule" : "Active OS Hosts Sinkhole")
                    : "Web Shield Alert Active";
                Color enforceColor = b.EnforcedInOs ? p.Success : p.Warning;

                _blockedTable.AddRichRow(
                    new Control[]
                    {
                        ModernTableWidget.CreateBadgeCell(b.TargetType, SvgIcons.Ban, p.Danger),
                        ModernTableWidget.CreatePlainTextCell(b.Target, p.TextPrimaryBrush, 13, bold: true),
                        ModernTableWidget.CreateBadgeCell(enforceLabel, SvgIcons.ShieldCheck, enforceColor),
                        ModernTableWidget.CreatePlainTextCell(b.Reason, p.TextSecondaryBrush),
                        ModernTableWidget.CreatePlainTextCell(b.AddedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), p.TextMutedBrush, 12)
                    },
                    b);
            }

            _blockedTargetsCard.ValueText = _store.Settings.BlockedWebTargets.Count.ToString("N0");
            _tabBlocked.SetCount(_store.Settings.BlockedWebTargets.Count);
        }

        private static (string Icon, Color Tone) GetRiskVisuals(WebRiskLevel level, ThemePalette p)
        {
            return level switch
            {
                WebRiskLevel.Blocked => (SvgIcons.Ban, p.Danger),
                WebRiskLevel.Suspicious => (SvgIcons.ShieldAlert, p.Danger),
                WebRiskLevel.Caution => (SvgIcons.WarningTriangle, p.Warning),
                _ => (SvgIcons.ShieldCheck, p.Success)
            };
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;

            _activeConnCard.ApplyTheme(p);
            _httpsConnCard.ApplyTheme(p);
            _suspiciousConnCard.ApplyTheme(p);
            _blockedTargetsCard.ApplyTheme(p);

            _tabLive.RefreshAppearance();
            _tabScanner.RefreshAppearance();
            _tabBlocked.RefreshAppearance();

            _connTable.ApplyTheme(p);
            _blockedTable.ApplyTheme(p);

            _inspectorCard.Background = p.SurfaceBrush;
            _inspectorCard.BorderBrush = p.BorderBrush;
            _inspBannerTitle.Foreground = p.TextPrimaryBrush;
            _inspBannerSub.Foreground = p.TextSecondaryBrush;
            _inspProcVal.Foreground = p.TextPrimaryBrush;
            _inspDomainVal.Foreground = p.TextSecondaryBrush;
            _inspEndpointVal.Foreground = p.TextPrimaryBrush;
            _inspReasonVal.Foreground = p.TextSecondaryBrush;

            _scannerPage.Background = p.SurfaceBrush;
            _scannerPage.BorderBrush = p.BorderBrush;
            _reportBanner.Background = p.SurfaceAltBrush;
            _reportBanner.BorderBrush = p.BorderBrush;
            _reportVerdictTitle.Foreground = p.TextPrimaryBrush;
            _reportSummaryText.Foreground = p.TextSecondaryBrush;
            _reportIpsVal.Foreground = p.TextPrimaryBrush;
            _reportTlsVal.Foreground = p.TextPrimaryBrush;
            _reportHttpVal.Foreground = p.TextPrimaryBrush;
            _reportFlagsVal.Foreground = p.TextSecondaryBrush;

            foreach (TextBlock lbl in _metaLabels)
            {
                lbl.Foreground = p.TextMutedBrush;
            }
            foreach (Border box in _innerBoxes)
            {
                box.Background = p.SurfaceAltBrush;
                box.BorderBrush = p.BorderBrush;
            }

            _toggleShieldBtn.RefreshColors();
            _refreshBtn.RefreshColors();
            _blockIpBtn.RefreshColors();
            _blockDomainBtn.RefreshColors();
            _trustTargetBtn.RefreshColors();
            _scanProcBtn.RefreshColors();
            _copyIpBtn.RefreshColors();
            _runSiteScanBtn.RefreshColors();
            _blockScannedBtn.RefreshColors();
            _addBlockBtn.RefreshColors();
            _unblockBtn.RefreshColors();

            UpdateConnectionInspector();
        }
    }
}
