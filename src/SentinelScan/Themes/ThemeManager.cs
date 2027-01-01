using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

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
                BgPrimary = Color.FromRgb(10, 13, 20),          // #0a0d14
                BgSidebar = Color.FromRgb(10, 13, 20),          // #0a0d14
                BgHeader = Color.FromRgb(10, 13, 20),           // #0a0d14
                BgStatus = Color.FromRgb(10, 13, 20),           // #0a0d14
                Surface = Color.FromRgb(19, 23, 34),            // #131722
                SurfaceAlt = Color.FromRgb(27, 33, 48),         // #1b2130
                SurfaceHover = Color.FromRgb(35, 43, 62),       // #232b3e
                Border = Color.FromRgb(42, 50, 69),             // #2a3245
                TextPrimary = Color.FromRgb(242, 245, 252),     // #f2f5fc
                TextSecondary = Color.FromRgb(200, 209, 226),
                TextMuted = Color.FromRgb(138, 148, 168),       // #8a94a8
                Accent = Color.FromRgb(91, 141, 255),           // #5b8dff
                AccentHover = Color.FromRgb(112, 158, 255),
                AccentSecondary = Color.FromRgb(139, 109, 255), // #8b6dff
                AccentSecondaryHover = Color.FromRgb(155, 129, 255),
                Success = Color.FromRgb(61, 220, 151),          // #3ddc97
                Warning = Color.FromRgb(255, 181, 71),          // #ffb547
                Danger = Color.FromRgb(255, 58, 94)             // #ff3a5e
            },
            ["Carbon"] = new ThemePalette
            {
                Name = "Carbon",
                IsLight = false,
                BgPrimary = Color.FromRgb(14, 14, 16),
                BgSidebar = Color.FromRgb(18, 18, 21),
                BgHeader = Color.FromRgb(16, 16, 19),
                BgStatus = Color.FromRgb(12, 12, 14),
                Surface = Color.FromRgb(24, 24, 28),
                SurfaceAlt = Color.FromRgb(34, 34, 40),
                SurfaceHover = Color.FromRgb(44, 44, 52),
                Border = Color.FromRgb(52, 52, 60),
                TextPrimary = Color.FromRgb(244, 244, 246),
                TextSecondary = Color.FromRgb(206, 206, 214),
                TextMuted = Color.FromRgb(145, 145, 158),
                Accent = Color.FromRgb(62, 166, 255),
                AccentHover = Color.FromRgb(88, 180, 255),
                AccentSecondary = Color.FromRgb(156, 112, 255),
                AccentSecondaryHover = Color.FromRgb(174, 136, 255),
                Success = Color.FromRgb(52, 211, 153),
                Warning = Color.FromRgb(251, 191, 36),
                Danger = Color.FromRgb(248, 81, 73)
            },
            ["Nord"] = new ThemePalette
            {
                Name = "Nord",
                IsLight = false,
                BgPrimary = Color.FromRgb(36, 41, 51),
                BgSidebar = Color.FromRgb(46, 52, 64),
                BgHeader = Color.FromRgb(43, 49, 61),
                BgStatus = Color.FromRgb(32, 37, 46),
                Surface = Color.FromRgb(59, 66, 82),
                SurfaceAlt = Color.FromRgb(67, 76, 94),
                SurfaceHover = Color.FromRgb(76, 86, 106),
                Border = Color.FromRgb(84, 95, 118),
                TextPrimary = Color.FromRgb(236, 239, 244),
                TextSecondary = Color.FromRgb(216, 222, 233),
                TextMuted = Color.FromRgb(159, 171, 191),
                Accent = Color.FromRgb(136, 192, 208),
                AccentHover = Color.FromRgb(143, 188, 187),
                AccentSecondary = Color.FromRgb(180, 142, 173),
                AccentSecondaryHover = Color.FromRgb(196, 162, 190),
                Success = Color.FromRgb(163, 190, 140),
                Warning = Color.FromRgb(235, 203, 139),
                Danger = Color.FromRgb(191, 97, 106)
            },
            ["Solar"] = new ThemePalette
            {
                Name = "Solar",
                IsLight = false,
                BgPrimary = Color.FromRgb(0, 33, 43),
                BgSidebar = Color.FromRgb(0, 43, 54),
                BgHeader = Color.FromRgb(0, 39, 50),
                BgStatus = Color.FromRgb(0, 28, 37),
                Surface = Color.FromRgb(7, 54, 66),
                SurfaceAlt = Color.FromRgb(14, 68, 82),
                SurfaceHover = Color.FromRgb(22, 82, 98),
                Border = Color.FromRgb(34, 96, 112),
                TextPrimary = Color.FromRgb(253, 246, 227),
                TextSecondary = Color.FromRgb(238, 232, 213),
                TextMuted = Color.FromRgb(147, 161, 161),
                Accent = Color.FromRgb(38, 139, 210),
                AccentHover = Color.FromRgb(62, 158, 224),
                AccentSecondary = Color.FromRgb(108, 113, 196),
                AccentSecondaryHover = Color.FromRgb(128, 133, 212),
                Success = Color.FromRgb(133, 153, 0),
                Warning = Color.FromRgb(181, 137, 0),
                Danger = Color.FromRgb(220, 50, 47)
            },
            ["Violet"] = new ThemePalette
            {
                Name = "Violet",
                IsLight = false,
                BgPrimary = Color.FromRgb(15, 11, 26),
                BgSidebar = Color.FromRgb(19, 14, 33),
                BgHeader = Color.FromRgb(18, 13, 31),
                BgStatus = Color.FromRgb(12, 9, 21),
                Surface = Color.FromRgb(27, 20, 46),
                SurfaceAlt = Color.FromRgb(38, 29, 64),
                SurfaceHover = Color.FromRgb(50, 38, 82),
                Border = Color.FromRgb(64, 49, 102),
                TextPrimary = Color.FromRgb(245, 242, 255),
                TextSecondary = Color.FromRgb(212, 204, 238),
                TextMuted = Color.FromRgb(154, 142, 189),
                Accent = Color.FromRgb(148, 102, 255),
                AccentHover = Color.FromRgb(166, 126, 255),
                AccentSecondary = Color.FromRgb(217, 98, 255),
                AccentSecondaryHover = Color.FromRgb(226, 126, 255),
                Success = Color.FromRgb(56, 224, 160),
                Warning = Color.FromRgb(255, 184, 77),
                Danger = Color.FromRgb(255, 77, 115)
            },
            ["Daylight"] = new ThemePalette
            {
                Name = "Daylight",
                IsLight = true,
                BgPrimary = Color.FromRgb(244, 246, 251),
                BgSidebar = Color.FromRgb(255, 255, 255),
                BgHeader = Color.FromRgb(255, 255, 255),
                BgStatus = Color.FromRgb(236, 240, 248),
                Surface = Color.FromRgb(255, 255, 255),
                SurfaceAlt = Color.FromRgb(237, 241, 249),
                SurfaceHover = Color.FromRgb(226, 232, 244),
                Border = Color.FromRgb(212, 220, 235),
                TextPrimary = Color.FromRgb(20, 26, 41),
                TextSecondary = Color.FromRgb(55, 65, 88),
                TextMuted = Color.FromRgb(104, 116, 142),
                Accent = Color.FromRgb(59, 118, 246),
                AccentHover = Color.FromRgb(42, 102, 232),
                AccentSecondary = Color.FromRgb(118, 82, 238),
                AccentSecondaryHover = Color.FromRgb(102, 66, 224),
                Success = Color.FromRgb(22, 163, 106),
                Warning = Color.FromRgb(217, 130, 15),
                Danger = Color.FromRgb(220, 38, 68)
            }
        };

        // Simple, curated set: Device (follows the OS) + 5 dark + 1 light.
        // The themes themselves are the picker (Settings swatch grid,
        // exactly one card selected) — no separate Dark/Light control.
        public static readonly string[] ThemeNames = new[]
        {
            "Device",
            "Midnight",
            "Carbon",
            "Nord",
            "Solar",
            "Violet",
            "Daylight"
        };

        /// <summary>What the user picked ("Device" stays "Device").</summary>
        public static string SelectedName { get; private set; } = "Midnight";

        /// <summary>The palette actually in use (Device resolved).</summary>
        public static ThemePalette Current { get; private set; } = Palettes["Midnight"];

        public static event EventHandler? ThemeChanged;

        private static bool _deviceHooked;

        public static ThemePalette GetPalette(string? name)
        {
            if (string.Equals(name, "Device", StringComparison.OrdinalIgnoreCase))
            {
                return ResolveDevicePalette();
            }

            if (!string.IsNullOrWhiteSpace(name) && Palettes.TryGetValue(name, out ThemePalette? palette))
            {
                return palette;
            }
            return Palettes["Midnight"];
        }

        private static ThemePalette ResolveDevicePalette()
        {
            try
            {
                ThemeVariant? actual = Application.Current?.ActualThemeVariant;
                if (actual == ThemeVariant.Light)
                {
                    return Palettes["Daylight"];
                }
            }
            catch
            {
                // No app yet (tests/headless): fall through to dark default
            }
            return Palettes["Midnight"];
        }

        public static void SetTheme(string? name)
        {
            string selected = string.IsNullOrWhiteSpace(name) ? "Midnight" : name.Trim();
            if (!string.Equals(selected, "Device", StringComparison.OrdinalIgnoreCase) &&
                !Palettes.ContainsKey(selected))
            {
                selected = "Midnight"; // migrate any removed/unknown saved theme
            }
            else if (Palettes.TryGetValue(selected, out ThemePalette? known))
            {
                selected = known.Name;
            }
            else
            {
                selected = "Device";
            }

            ThemePalette next = GetPalette(selected);
            bool changed = !string.Equals(SelectedName, selected, StringComparison.OrdinalIgnoreCase) ||
                           !string.Equals(Current.Name, next.Name, StringComparison.OrdinalIgnoreCase);
            SelectedName = selected;
            Current = next;
            HookDeviceVariantChanges();
            if (changed)
            {
                ThemeChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        private static void HookDeviceVariantChanges()
        {
            if (_deviceHooked || Application.Current == null)
            {
                return;
            }

            _deviceHooked = true;
            Application.Current.ActualThemeVariantChanged += (_, _) =>
            {
                if (!string.Equals(SelectedName, "Device", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                ThemePalette next = ResolveDevicePalette();
                if (!string.Equals(Current.Name, next.Name, StringComparison.OrdinalIgnoreCase))
                {
                    Current = next;
                    ThemeChanged?.Invoke(null, EventArgs.Empty);
                }
            };
        }
    }
}
