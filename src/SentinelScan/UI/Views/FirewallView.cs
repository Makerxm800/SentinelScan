using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class FirewallView : ThemedViewBase
    {
        private readonly FirewallInspectorService _firewallService;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;

        private readonly StatCardControl _domainCard;
        private readonly StatCardControl _privateCard;
        private readonly StatCardControl _publicCard;

        private readonly ModernButton _refreshBtn;
        private readonly ModernButton _openWindowsFirewallBtn;
        private readonly TextBox _filterBox;

        private readonly DataGridView _connectionsGrid;
        private List<NetworkConnectionEntry> _allConnections = new List<NetworkConnectionEntry>();

        public event EventHandler<string>? StatusMessageChanged;

        public FirewallView(FirewallInspectorService firewallService)
        {
            _firewallService = firewallService;

            _titleLabel = new Label
            {
                Text = "Firewall & Network Monitor",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Read-only inspection of Windows Firewall profile states and active local TCP/UDP network endpoints.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _domainCard = new StatCardControl("Domain Profile", "ON", StatAccentKind.Green)
            {
                Location = new Point(28, 98),
                Size = new Size(210, 90)
            };

            _privateCard = new StatCardControl("Private Profile", "ON", StatAccentKind.Green)
            {
                Location = new Point(252, 98),
                Size = new Size(210, 90)
            };

            _publicCard = new StatCardControl("Public Profile", "ON", StatAccentKind.Green)
            {
                Location = new Point(476, 98),
                Size = new Size(210, 90)
            };

            _filterBox = new TextBox
            {
                PlaceholderText = "Filter by port, IP address, or state...",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(28, 208),
                Size = new Size(270, 30)
            };
            _filterBox.TextChanged += (_, _) => PopulateFilteredConnections();

            _refreshBtn = new ModernButton
            {
                Text = "Refresh Sockets",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(310, 204),
                Size = new Size(146, 36)
            };
            _refreshBtn.Click += (_, _) => RefreshFirewallData();

            _openWindowsFirewallBtn = new ModernButton
            {
                Text = "Windows Firewall...",
                Icon = UiIcon.Firewall,
                Variant = ButtonVariant.Surface,
                Location = new Point(468, 204),
                Size = new Size(172, 36)
            };
            _openWindowsFirewallBtn.Click += (_, _) => OpenWindowsFirewallControlPanel();

            _connectionsGrid = StyledGridHelper.CreateThemedGrid();
            _connectionsGrid.Location = new Point(28, 254);
            _connectionsGrid.Size = new Size(920, 370);
            _connectionsGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _connectionsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Protocol", FillWeight = 11 });
            _connectionsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Local Endpoint", FillWeight = 28 });
            _connectionsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Remote Endpoint", FillWeight = 28 });
            _connectionsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "State", FillWeight = 15 });
            _connectionsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Scope", FillWeight = 18 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_domainCard);
            Controls.Add(_privateCard);
            Controls.Add(_publicCard);
            Controls.Add(_filterBox);
            Controls.Add(_refreshBtn);
            Controls.Add(_openWindowsFirewallBtn);
            Controls.Add(_connectionsGrid);

            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshFirewallData()
        {
            List<FirewallProfileStatus> profiles = _firewallService.GetFirewallProfiles();
            if (profiles.Count >= 3)
            {
                UpdateProfileCard(_domainCard, profiles[0]);
                UpdateProfileCard(_privateCard, profiles[1]);
                UpdateProfileCard(_publicCard, profiles[2]);
            }

            _allConnections = _firewallService.GetActiveNetworkConnections();
            PopulateFilteredConnections();
            StatusMessageChanged?.Invoke(this, $"Enumerated {_allConnections.Count} active TCP/UDP endpoints.");
        }

        private static void UpdateProfileCard(StatCardControl card, FirewallProfileStatus status)
        {
            card.LabelText = $"{status.ProfileName} ({status.DefaultInboundAction} In)";
            card.ValueText = status.Enabled ? "Active" : "Disabled";
            card.AccentKind = status.Enabled ? StatAccentKind.Green : StatAccentKind.Red;
        }

        private void PopulateFilteredConnections()
        {
            string q = _filterBox.Text.Trim();
            _connectionsGrid.SuspendLayout();
            _connectionsGrid.Rows.Clear();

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

                _connectionsGrid.Rows.Add(c.Protocol, c.LocalEndpoint, c.RemoteEndpoint, c.State, c.Scope);
            }

            _connectionsGrid.ResumeLayout();
        }

        private static void OpenWindowsFirewallControlPanel()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "control.exe",
                    Arguments = "firewall.cpl",
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore if unavailable
            }
        }

        public override void OnNavigatedTo()
        {
            RefreshFirewallData();
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;
            _filterBox.BackColor = palette.SurfaceAlt;
            _filterBox.ForeColor = palette.TextPrimary;

            StyledGridHelper.ApplyTheme(_connectionsGrid, palette);
            Invalidate(true);
        }
    }
}
