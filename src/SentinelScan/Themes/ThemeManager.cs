using System;
using System.Collections.Generic;
using System.Drawing;

namespace SentinelScan.Themes
{
    public static class ThemeManager
    {
        private static readonly Dictionary<string, ThemePalette> Palettes = new Dictionary<string, ThemePalette>(StringComparer.OrdinalIgnoreCase)
        {
            ["Midnight"] = new ThemePalette
            {
                Name = "Midnight",
                IsLight = false,
                BgPrimary = Color.FromArgb(10, 13, 20),       // #0a0d14
                BgSidebar = Color.FromArgb(10, 13, 20),       // #0a0d14
                BgHeader = Color.FromArgb(10, 13, 20),        // #0a0d14
                BgStatus = Color.FromArgb(10, 13, 20),        // #0a0d14
                Surface = Color.FromArgb(19, 23, 34),         // #131722
                SurfaceAlt = Color.FromArgb(27, 33, 48),      // #1b2130
                SurfaceHover = Color.FromArgb(35, 43, 62),    // #232b3e
                Border = Color.FromArgb(42, 50, 69),          // #2a3245
                TextPrimary = Color.FromArgb(242, 245, 252),  // #f2f5fc
                TextSecondary = Color.FromArgb(200, 209, 226),
                TextMuted = Color.FromArgb(138, 148, 168),    // #8a94a8
                Accent = Color.FromArgb(91, 141, 255),        // #5b8dff
                AccentHover = Color.FromArgb(112, 158, 255),
                AccentSecondary = Color.FromArgb(139, 109, 255), // #8b6dff
                AccentSecondaryHover = Color.FromArgb(155, 129, 255),
                Success = Color.FromArgb(61, 220, 151),       // #3ddc97
                Warning = Color.FromArgb(255, 181, 71),       // #ffb547
                Danger = Color.FromArgb(255, 58, 94)          // #ff3a5e
            },
            ["Carbon"] = new ThemePalette
            {
                Name = "Carbon",
                IsLight = false,
                BgPrimary = Color.FromArgb(14, 14, 16),
                BgSidebar = Color.FromArgb(18, 18, 21),
                BgHeader = Color.FromArgb(16, 16, 19),
                BgStatus = Color.FromArgb(12, 12, 14),
                Surface = Color.FromArgb(24, 24, 28),
                SurfaceAlt = Color.FromArgb(34, 34, 40),
                SurfaceHover = Color.FromArgb(44, 44, 52),
                Border = Color.FromArgb(52, 52, 60),
                TextPrimary = Color.FromArgb(244, 244, 246),
                TextSecondary = Color.FromArgb(206, 206, 214),
                TextMuted = Color.FromArgb(145, 145, 158),
                Accent = Color.FromArgb(62, 166, 255),
                AccentHover = Color.FromArgb(88, 180, 255),
                AccentSecondary = Color.FromArgb(156, 112, 255),
                AccentSecondaryHover = Color.FromArgb(174, 136, 255),
                Success = Color.FromArgb(52, 211, 153),
                Warning = Color.FromArgb(251, 191, 36),
                Danger = Color.FromArgb(248, 81, 73)
            },
            ["Nord"] = new ThemePalette
            {
                Name = "Nord",
                IsLight = false,
                BgPrimary = Color.FromArgb(36, 41, 51),
                BgSidebar = Color.FromArgb(46, 52, 64),
                BgHeader = Color.FromArgb(43, 49, 61),
                BgStatus = Color.FromArgb(32, 37, 46),
                Surface = Color.FromArgb(59, 66, 82),
                SurfaceAlt = Color.FromArgb(67, 76, 94),
                SurfaceHover = Color.FromArgb(76, 86, 106),
                Border = Color.FromArgb(84, 95, 118),
                TextPrimary = Color.FromArgb(236, 239, 244),
                TextSecondary = Color.FromArgb(216, 222, 233),
                TextMuted = Color.FromArgb(159, 171, 191),
                Accent = Color.FromArgb(136, 192, 208),
                AccentHover = Color.FromArgb(143, 188, 187),
                AccentSecondary = Color.FromArgb(180, 142, 173),
                AccentSecondaryHover = Color.FromArgb(196, 162, 190),
                Success = Color.FromArgb(163, 190, 140),
                Warning = Color.FromArgb(235, 203, 139),
                Danger = Color.FromArgb(191, 97, 106)
            },
            ["Solar"] = new ThemePalette
            {
                Name = "Solar",
                IsLight = false,
                BgPrimary = Color.FromArgb(0, 33, 43),
                BgSidebar = Color.FromArgb(0, 43, 54),
                BgHeader = Color.FromArgb(0, 39, 50),
                BgStatus = Color.FromArgb(0, 28, 37),
                Surface = Color.FromArgb(7, 54, 66),
                SurfaceAlt = Color.FromArgb(14, 68, 82),
                SurfaceHover = Color.FromArgb(22, 82, 98),
                Border = Color.FromArgb(34, 96, 112),
                TextPrimary = Color.FromArgb(253, 246, 227),
                TextSecondary = Color.FromArgb(238, 232, 213),
                TextMuted = Color.FromArgb(147, 161, 161),
                Accent = Color.FromArgb(38, 139, 210),
                AccentHover = Color.FromArgb(62, 158, 224),
                AccentSecondary = Color.FromArgb(108, 113, 196),
                AccentSecondaryHover = Color.FromArgb(128, 133, 212),
                Success = Color.FromArgb(133, 153, 0),
                Warning = Color.FromArgb(181, 137, 0),
                Danger = Color.FromArgb(220, 50, 47)
            },
            ["Violet"] = new ThemePalette
            {
                Name = "Violet",
                IsLight = false,
                BgPrimary = Color.FromArgb(15, 11, 26),
                BgSidebar = Color.FromArgb(19, 14, 33),
                BgHeader = Color.FromArgb(18, 13, 31),
                BgStatus = Color.FromArgb(12, 9, 21),
                Surface = Color.FromArgb(27, 20, 46),
                SurfaceAlt = Color.FromArgb(38, 29, 64),
                SurfaceHover = Color.FromArgb(50, 38, 82),
                Border = Color.FromArgb(64, 49, 102),
                TextPrimary = Color.FromArgb(245, 242, 255),
                TextSecondary = Color.FromArgb(212, 204, 238),
                TextMuted = Color.FromArgb(154, 142, 189),
                Accent = Color.FromArgb(148, 102, 255),
                AccentHover = Color.FromArgb(166, 126, 255),
                AccentSecondary = Color.FromArgb(217, 98, 255),
                AccentSecondaryHover = Color.FromArgb(226, 126, 255),
                Success = Color.FromArgb(56, 224, 160),
                Warning = Color.FromArgb(255, 184, 77),
                Danger = Color.FromArgb(255, 77, 115)
            },
            ["Daylight"] = new ThemePalette
            {
                Name = "Daylight",
                IsLight = true,
                BgPrimary = Color.FromArgb(244, 246, 251),
                BgSidebar = Color.FromArgb(255, 255, 255),
                BgHeader = Color.FromArgb(255, 255, 255),
                BgStatus = Color.FromArgb(236, 240, 248),
                Surface = Color.FromArgb(255, 255, 255),
                SurfaceAlt = Color.FromArgb(237, 241, 249),
                SurfaceHover = Color.FromArgb(226, 232, 244),
                Border = Color.FromArgb(212, 220, 235),
                TextPrimary = Color.FromArgb(20, 26, 41),
                TextSecondary = Color.FromArgb(55, 65, 88),
                TextMuted = Color.FromArgb(104, 116, 142),
                Accent = Color.FromArgb(59, 118, 246),
                AccentHover = Color.FromArgb(42, 102, 232),
                AccentSecondary = Color.FromArgb(118, 82, 238),
                AccentSecondaryHover = Color.FromArgb(102, 66, 224),
                Success = Color.FromArgb(22, 163, 106),
                Warning = Color.FromArgb(217, 130, 15),
                Danger = Color.FromArgb(220, 38, 68)
            }
        };

        public static readonly string[] ThemeNames = new[]
        {
            "Midnight",
            "Carbon",
            "Nord",
            "Solar",
            "Violet",
            "Daylight"
        };

        public static ThemePalette Current { get; private set; } = Palettes["Midnight"];

        public static event EventHandler? ThemeChanged;

        public static ThemePalette GetPalette(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name) && Palettes.TryGetValue(name, out ThemePalette? palette))
            {
                return palette;
            }
            return Palettes["Midnight"];
        }

        public static void SetTheme(string? name)
        {
            ThemePalette next = GetPalette(name);
            if (!string.Equals(Current.Name, next.Name, StringComparison.OrdinalIgnoreCase))
            {
                Current = next;
                ThemeChanged?.Invoke(null, EventArgs.Empty);
            }
        }
    }
}
