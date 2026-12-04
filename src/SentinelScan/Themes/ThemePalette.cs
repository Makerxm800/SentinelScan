using System.Drawing;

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
    }
}
