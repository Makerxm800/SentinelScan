using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class FirewallView : ThemedViewBase
    {
        private readonly FirewallInspectorService _firewallService;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly StatCardWidget _profile1Card;
        private readonly StatCardWidget _profile2Card;
        private readonly StatCardWidget _profile3Card;

        private readonly TextBox _filterBox;
        private readonly ActionButton _refreshBtn;
        private readonly ActionButton _osFirewallBtn;

        private readonly ModernTableWidget _connectionsTable;
        private List<NetworkConnectionEntry> _allConnections = new List<NetworkConnectionEntry>();

        public event EventHandler<string>? StatusMessageChanged;

        public FirewallView(FirewallInspectorService firewallService)
        {
            _firewallService = firewallService;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Firewall & Network Monitor",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Read-only inspection of OS firewall profiles and active local TCP/UDP sockets and listening ports.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var cardsWrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 14)
            };
            _profile1Card = new StatCardWidget("Domain Profile", "Active", StatStripeKind.Green, 224) { Margin = new Thickness(0, 0, 14, 10) };
            _profile2Card = new StatCardWidget("Private Profile", "Active", StatStripeKind.Green, 224) { Margin = new Thickness(0, 0, 14, 10) };
            _profile3Card = new StatCardWidget("Public Profile", "Active", StatStripeKind.Green, 224) { Margin = new Thickness(0, 0, 14, 10) };
            cardsWrap.Children.Add(_profile1Card);
            cardsWrap.Children.Add(_profile2Card);
            cardsWrap.Children.Add(_profile3Card);
            Grid.SetRow(cardsWrap, 1);

            var toolbar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 14)
            };
            _filterBox = new TextBox
            {
                Watermark = "Filter by port, IP address, or state...",
                Width = 260,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 8)
            };
            _filterBox.TextChanged += (_, _) => PopulateFiltered();

            _refreshBtn = new ActionButton("Refresh Sockets", null, ActionButtonStyle.PrimaryBlue, 148, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _refreshBtn.Clicked += (_, _) => RefreshData();

            _osFirewallBtn = new ActionButton("OS Firewall Settings", SvgIcons.Firewall, ActionButtonStyle.Surface, 184, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _osFirewallBtn.Clicked += (_, _) => PlatformShellHelper.OpenSystemFirewallSettings();

            toolbar.Children.Add(_filterBox);
            toolbar.Children.Add(_refreshBtn);
            toolbar.Children.Add(_osFirewallBtn);
            Grid.SetRow(toolbar, 2);

            _connectionsTable = new ModernTableWidget(
                new TableColumnSpec("Protocol", new GridLength(95)),
                new TableColumnSpec("Local Endpoint", new GridLength(1.6, GridUnitType.Star)),
                new TableColumnSpec("Remote Endpoint", new GridLength(1.6, GridUnitType.Star)),
                new TableColumnSpec("State", new GridLength(130)),
                new TableColumnSpec("Scope", new GridLength(150)));
            Grid.SetRow(_connectionsTable, 3);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(cardsWrap);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_connectionsTable);

            Content = rootGrid;
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshData()
        {
            List<FirewallProfileStatus> profiles = _firewallService.GetFirewallProfiles();
            if (profiles.Count >= 3)
            {
                UpdateCard(_profile1Card, profiles[0]);
                UpdateCard(_profile2Card, profiles[1]);
                UpdateCard(_profile3Card, profiles[2]);
            }

            _allConnections = _firewallService.GetActiveNetworkConnections();
            PopulateFiltered();
            StatusMessageChanged?.Invoke(this, $"Enumerated {_allConnections.Count} active TCP/UDP endpoints.");
        }

        private static void UpdateCard(StatCardWidget card, FirewallProfileStatus s)
        {
            card.TitleText = $"{s.ProfileName} ({s.DefaultInboundAction})";
            card.ValueText = s.Enabled ? "Active" : "Off";
            card.StripeKind = s.Enabled ? StatStripeKind.Green : StatStripeKind.Red;
        }

        private void PopulateFiltered()
        {
            string q = (_filterBox.Text ?? string.Empty).Trim();
            ThemePalette p = ThemeManager.Current;
            _connectionsTable.ClearRows();

            foreach (NetworkConnectionEntry c in _allConnections)
            {
                if (!string.IsNullOrEmpty(q) &&
                    !c.LocalEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !c.RemoteEndpoint.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !c.State.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !c.Protocol.Contains(q, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Color badge = string.Equals(c.Protocol, "TCP", StringComparison.OrdinalIgnoreCase) ? p.Accent : p.AccentSecondary;
                _connectionsTable.AddRow(
                    c,
                    new[] { c.Protocol, c.LocalEndpoint, c.RemoteEndpoint, c.State, c.Scope },
                    badge);
            }
        }

        public override void OnNavigatedTo()
        {
            RefreshData();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _profile1Card.ApplyTheme(p);
            _profile2Card.ApplyTheme(p);
            _profile3Card.ApplyTheme(p);

            _filterBox.Background = p.SurfaceAltBrush;
            _filterBox.BorderBrush = p.BorderBrush;
            _filterBox.Foreground = p.TextPrimaryBrush;

            _refreshBtn.RefreshColors();
            _osFirewallBtn.RefreshColors();
            _connectionsTable.ApplyTheme(p);
        }
    }
}
