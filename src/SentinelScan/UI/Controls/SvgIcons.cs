using Avalonia.Controls;
using Avalonia.Media;

namespace SentinelScan.UI.Controls
{
    public static class SvgIcons
    {
        public const string Shield = "M12 2L4 5.4V11.2C4 16.5 7.4 21.3 12 22.8C16.6 21.3 20 16.5 20 11.2V5.4L12 2Z";
        public const string ShieldCheck = "M12 2L4 5.4V11.2C4 16.5 7.4 21.3 12 22.8C16.6 21.3 20 16.5 20 11.2V5.4L12 2ZM10.4 16.2L7.1 12.9L8.5 11.5L10.4 13.4L15.5 8.3L16.9 9.7L10.4 16.2Z";
        public const string ShieldAlert = "M12 2L4 5.4V11.2C4 16.5 7.4 21.3 12 22.8C16.6 21.3 20 16.5 20 11.2V5.4L12 2ZM13 14H11V7.5H13V14ZM13 17.5H11V15.5H13V17.5Z";
        public const string WarningTriangle = "M1 21H23L12 2L1 21ZM13 18H11V16H13V18ZM13 14H11V10H13V14Z";
        public const string CheckCircle = "M12 2A10 10 0 1 0 22 12A10 10 0 0 0 12 2ZM10.3 16.6L6.4 12.7L7.8 11.3L10.3 13.8L16.2 7.9L17.6 9.3L10.3 16.6Z";
        public const string XMark = "M18.3 5.71L12 12L5.71 5.71L4.29 7.12L10.59 13.41L4.29 19.71L5.71 21.12L12 14.83L18.3 21.12L19.71 19.71L13.41 13.41L19.71 7.12L18.3 5.71Z";
        public const string Copy = "M16 1H4A2 2 0 0 0 2 3V17H4V3H16V1ZM19 5H8A2 2 0 0 0 6 7V21A2 2 0 0 0 8 23H19A2 2 0 0 0 21 21V7A2 2 0 0 0 19 5ZM19 21H8V7H19V21Z";

        public const string Dashboard = "M3 10.5L12 3L21 10.5V20C21 20.6 20.6 21 20 21H14.5V14.5H9.5V21H4C3.4 21 3 20.6 3 20V10.5Z";
        public const string Scan = "M10.5 3A7.5 7.5 0 1 0 15.3 16.3L20.3 21.3L21.7 19.9L16.7 14.9A7.5 7.5 0 0 0 10.5 3ZM10.5 5A5.5 5.5 0 1 1 5 10.5A5.5 5.5 0 0 1 10.5 5Z";
        public const string Realtime = "M12 10A2 2 0 1 0 14 12A2 2 0 0 0 12 10ZM7.05 7.05L5.64 5.64A9 9 0 0 0 5.64 18.36L7.05 16.95A7 7 0 0 1 7.05 7.05ZM18.36 5.64L16.95 7.05A7 7 0 0 1 16.95 16.95L18.36 18.36A9 9 0 0 0 18.36 5.64ZM9.88 9.88L8.46 8.46A5 5 0 0 0 8.46 15.54L9.88 14.12A3 3 0 0 1 9.88 9.88ZM15.54 8.46L14.12 9.88A3 3 0 0 1 14.12 14.12L15.54 15.54A5 5 0 0 0 15.54 8.46Z";
        // Processes: CPU chip with pins + activity core — distinct from the settings gear.
        public const string Processes = "M9 2V5H7V2H5V5H2V7H5V9H2V11H5V13H2V15H5V17H2V19H5V22H7V19H9V22H11V19H13V22H15V19H17V22H19V19H22V17H19V15H22V13H19V11H22V9H19V7H22V5H19V2H17V5H15V2H13V5H11V2H9ZM8 8H16V16H8V8ZM10.5 10.5H13.5V13.5H10.5V10.5Z";
        public const string Quarantine = "M17 9H16V7A4 4 0 0 0 8 7V9H7A2 2 0 0 0 5 11V19A2 2 0 0 0 7 21H17A2 2 0 0 0 19 19V11A2 2 0 0 0 17 9ZM10 7A2 2 0 0 1 14 7V9H10V7ZM12 16.5A1.5 1.5 0 1 1 13.5 15A1.5 1.5 0 0 1 12 16.5Z";
        public const string Shredder = "M9 3V4H4V6H5V19A2 2 0 0 0 7 21H17A2 2 0 0 0 19 19V6H20V4H15V3H9ZM7 6H17V19H7V6ZM9 8V17H11V8H9ZM13 8V17H15V8H13Z";
        public const string Startup = "M13 2L4 14H11L10 22L20 10H13L13 2Z";
        public const string Firewall = "M12 2L4 5.4V11.2C4 16.5 7.4 21.3 12 22.8C16.6 21.3 20 16.5 20 11.2V5.4L12 2ZM12 4.2V20.6C8.6 19.2 6 15.4 6 11.2V6.8L12 4.2Z";
        public const string History = "M5 3A2 2 0 0 0 3 5V19A2 2 0 0 0 5 21H19A2 2 0 0 0 21 19V5A2 2 0 0 0 19 3H5ZM7 17V12H9V17H7ZM11 17V7H13V17H11ZM15 17V10H17V17H15Z";
        public const string Definitions = "M4 4A2 2 0 0 0 2 6V18A2 2 0 0 0 4 20H11V4H4ZM13 4V20H20A2 2 0 0 0 22 18V6A2 2 0 0 0 20 4H13Z";
        public const string About = "M12 2A10 10 0 1 0 22 12A10 10 0 0 0 12 2ZM13 17H11V11H13V17ZM13 9H11V7H13V9Z";
        public const string Microscope = "M9.5 3H12.5V9H9.5V3ZM7 9H15V11H7V9ZM14.5 11A4.5 4.5 0 0 1 14.5 20H5V18H14.5A2.5 2.5 0 0 0 14.5 13H13V11H14.5ZM6 14H12V16H6V14Z";
        public const string Folder = "M10 4L12 6H20A2 2 0 0 1 22 8V18A2 2 0 0 1 20 20H4A2 2 0 0 1 2 18V6A2 2 0 0 1 4 4H10Z";
        public const string FloppyDisk = "M5 3A2 2 0 0 0 3 5V19A2 2 0 0 0 5 21H19A2 2 0 0 0 21 19V7.5L16.5 3H5ZM7 5H15V9H7V5ZM7 13H17V19H7V13Z";
        public const string Play = "M8 5V19L19 12L8 5Z";
        public const string Tools = "M22.7 19L13.6 9.9C14.5 7.6 14 4.9 12.1 3C10.1 1 7.1 0.6 4.7 1.7L9 6L6 9L1.6 4.7C0.4 7.1 0.9 10.1 2.9 12.1C4.8 14 7.5 14.5 9.8 13.6L18.9 22.7C19.3 23.1 19.9 23.1 20.3 22.7L22.6 20.4C23.1 20 23.1 19.3 22.7 19Z";
        public const string Hamburger = "M3 6H21V8H3V6ZM3 11H21V13H3V11ZM3 16H21V18H3V16Z";
        // Original SentinelScan settings gear: 8 rounded teeth + centre hole,
        // drawn for this app (not the Processes icon, not a default/emoji).
        public const string Gear = "M19.55 9.67L19.80 10.74L22.14 10.88L22.14 13.12L19.80 13.26L19.55 14.33L18.99 15.69L18.40 16.62L19.96 18.38L18.38 19.96L16.62 18.40L15.69 18.99L14.33 19.55L13.26 19.80L13.12 22.14L10.88 22.14L10.74 19.80L9.67 19.55L8.31 18.99L7.38 18.40L5.62 19.96L4.04 18.38L5.60 16.62L5.01 15.69L4.45 14.33L4.20 13.26L1.86 13.12L1.86 10.88L4.20 10.74L4.45 9.67L5.01 8.31L5.60 7.38L4.04 5.62L5.62 4.04L7.38 5.60L8.31 5.01L9.67 4.45L10.74 4.20L10.88 1.86L13.12 1.86L13.26 4.20L14.33 4.45L15.69 5.01L16.62 5.60L18.38 4.04L19.96 5.62L18.40 7.38L18.99 8.31ZM8.6 12A3.4 3.4 0 1 0 15.4 12A3.4 3.4 0 1 0 8.6 12Z";
        public const string UpdateArrows = "M17.65 6.35A7.95 7.95 0 0 0 12 4A8 8 0 0 0 4.07 11H6.1A6 6 0 0 1 16.24 7.76L13 11H20V4L17.65 6.35ZM17.9 13A6 6 0 0 1 7.76 16.24L11 13H4V20L6.35 17.65A7.95 7.95 0 0 0 12 20A8 8 0 0 0 19.93 13H17.9Z";
        public const string Globe = "M12 2A10 10 0 1 0 22 12A10 10 0 0 0 12 2ZM19.9 11H16.9A15.6 15.6 0 0 0 15.5 5.1A8.03 8.03 0 0 1 19.9 11ZM12 4.04C12.8 5.2 13.5 6.6 13.9 8H10.1C10.5 6.6 11.2 5.2 12 4.04ZM4.26 14A7.9 7.9 0 0 1 4.1 11H7.1A16.5 16.5 0 0 0 7.1 14H4.26ZM4.1 13H7.1A15.6 15.6 0 0 0 8.5 18.9A8.03 8.03 0 0 1 4.1 13ZM7.1 11H4.1A8.03 8.03 0 0 1 8.5 5.1A15.6 15.6 0 0 0 7.1 11ZM12 19.96C11.2 18.8 10.5 17.4 10.1 16H13.9C13.5 17.4 12.8 18.8 12 19.96ZM14.3 14H9.7A14.5 14.5 0 0 1 9.7 10H14.3A14.5 14.5 0 0 1 14.3 14ZM15.5 18.9A15.6 15.6 0 0 0 16.9 13H19.9A8.03 8.03 0 0 1 15.5 18.9Z";
        public const string Ban = "M12 2A10 10 0 1 0 22 12A10 10 0 0 0 12 2ZM4 12A8 8 0 0 1 16.9 5.7L5.7 16.9A7.96 7.96 0 0 1 4 12ZM12 20A7.96 7.96 0 0 1 7.1 18.3L18.3 7.1A8 8 0 0 1 12 20Z";
        public const string Download = "M5 20H19V18H5V20ZM19 9H15V3H9V9H5L12 16L19 9Z";
        public const string Bell = "M12 22A2 2 0 0 0 14 20H10A2 2 0 0 0 12 22ZM18 16V11C18 7.93 16.36 5.36 13.5 4.68V4A1.5 1.5 0 0 0 10.5 4V4.68C7.63 5.36 6 7.92 6 11V16L4 18V19H20V18L18 16Z";
        public const string Camera = "M17 10.5V7A1 1 0 0 0 16 6H4A1 1 0 0 0 3 7V17A1 1 0 0 0 4 18H16A1 1 0 0 0 17 17V13.5L21 17.5V6.5L17 10.5Z";
        public const string Mail = "M20 4H4A2 2 0 0 0 2 6V18A2 2 0 0 0 4 20H20A2 2 0 0 0 22 18V6A2 2 0 0 0 20 4ZM20 8L12 13L4 8V6L12 11L20 6V8Z";

        // File Category Icons
        public const string FileExe = "M4 4A2 2 0 0 1 6 2H14L20 8V20A2 2 0 0 1 18 22H6A2 2 0 0 1 4 20V4ZM13 3.5V9H18.5L13 3.5ZM8.5 13L11 15.5L8.5 18L7.1 16.6L8.2 15.5L7.1 14.4L8.5 13ZM12 17H16V18.5H12V17Z";
        public const string FileDoc = "M6 2A2 2 0 0 0 4 4V20A2 2 0 0 0 6 22H18A2 2 0 0 0 20 20V8L14 2H6ZM13 3.5L18.5 9H13V3.5ZM8 12H16V13.6H8V12ZM8 15.5H16V17.1H8V15.5Z";
        public const string FileArchive = "M6 2A2 2 0 0 0 4 4V20A2 2 0 0 0 6 22H18A2 2 0 0 0 20 20V4A2 2 0 0 0 18 2H6ZM11 4H13V6H11V4ZM9 6H11V8H9V6ZM11 8H13V10H11V8ZM9 10H11V12H9V10ZM10 14H14V19H10V14Z";
        public const string FileMedia = "M19 3H5A2 2 0 0 0 3 5V19A2 2 0 0 0 5 21H19A2 2 0 0 0 21 19V5A2 2 0 0 0 19 3ZM8.5 10A1.5 1.5 0 1 1 10 8.5A1.5 1.5 0 0 1 8.5 10ZM5 18L9.5 12L12.8 16L15.2 13L19 18H5Z";

        // Layout Mode Icons
        public const string LayoutSidebar = "M3 4A2 2 0 0 1 5 2H19A2 2 0 0 1 21 4V20A2 2 0 0 1 19 22H5A2 2 0 0 1 3 20V4ZM5 4V20H9.5V4H5ZM11.5 4V20H19V4H11.5Z";

        public static string GetIconForCategory(string category)
        {
            return category switch
            {
                "Executable" or "macOS Binary" or "System Library" or "Script" => FileExe,
                "Archive" => FileArchive,
                "Media" => FileMedia,
                _ => FileDoc
            };
        }

        public static PathIcon Create(string pathData, double size, IBrush foreground)
        {
            return new PathIcon
            {
                Data = StreamGeometry.Parse(pathData),
                Width = size,
                Height = size,
                Foreground = foreground
            };
        }
    }
}
