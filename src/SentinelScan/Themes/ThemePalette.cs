using Avalonia.Media;

namespace SentinelScan.Themes
{
    public sealed class ThemePalette
    {
        public string Name { get; set; } = "Midnight";
        public bool IsLight { get; set; }

        public Color BgPrimary { get; set; }
        public Color BgSidebar { get; set; }
        public Color BgHeader { get; set; }
        public Color BgStatus { get; set; }

        public Color Surface { get; set; }
        public Color SurfaceAlt { get; set; }
        public Color SurfaceHover { get; set; }
        public Color Border { get; set; }

        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TextMuted { get; set; }

        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentSecondary { get; set; }
        public Color AccentSecondaryHover { get; set; }

        public Color Success { get; set; }
        public Color Warning { get; set; }
        public Color Danger { get; set; }

        public ISolidColorBrush BgPrimaryBrush => new SolidColorBrush(BgPrimary);
        public ISolidColorBrush BgSidebarBrush => new SolidColorBrush(BgSidebar);
        public ISolidColorBrush BgHeaderBrush => new SolidColorBrush(BgHeader);
        public ISolidColorBrush BgStatusBrush => new SolidColorBrush(BgStatus);
        public ISolidColorBrush SurfaceBrush => new SolidColorBrush(Surface);
        public ISolidColorBrush SurfaceAltBrush => new SolidColorBrush(SurfaceAlt);
        public ISolidColorBrush SurfaceHoverBrush => new SolidColorBrush(SurfaceHover);
        public ISolidColorBrush BorderBrush => new SolidColorBrush(Border);
        public ISolidColorBrush TextPrimaryBrush => new SolidColorBrush(TextPrimary);
        public ISolidColorBrush TextSecondaryBrush => new SolidColorBrush(TextSecondary);
        public ISolidColorBrush TextMutedBrush => new SolidColorBrush(TextMuted);
        public ISolidColorBrush AccentBrush => new SolidColorBrush(Accent);
        public ISolidColorBrush AccentHoverBrush => new SolidColorBrush(AccentHover);
        public ISolidColorBrush AccentSecondaryBrush => new SolidColorBrush(AccentSecondary);
        public ISolidColorBrush AccentSecondaryHoverBrush => new SolidColorBrush(AccentSecondaryHover);
        public ISolidColorBrush SuccessBrush => new SolidColorBrush(Success);
        public ISolidColorBrush WarningBrush => new SolidColorBrush(Warning);
        public ISolidColorBrush DangerBrush => new SolidColorBrush(Danger);
    }
}
