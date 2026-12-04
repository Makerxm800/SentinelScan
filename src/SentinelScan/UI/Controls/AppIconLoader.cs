using System;
using System.IO;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace SentinelScan.UI.Controls
{
    public static class AppIconLoader
    {
        private static WindowIcon? _cachedWindowIcon;
        private static Bitmap? _cachedBitmap;

        public static WindowIcon? GetWindowIcon()
        {
            if (_cachedWindowIcon != null)
            {
                return _cachedWindowIcon;
            }

            try
            {
                using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SentinelScan.Icon.png");
                if (stream != null)
                {
                    _cachedWindowIcon = new WindowIcon(stream);
                    return _cachedWindowIcon;
                }
            }
            catch
            {
                // Fallback safely if resource stream unavailable
            }

            return null;
        }

        public static Bitmap? GetBrandBitmap()
        {
            if (_cachedBitmap != null)
            {
                return _cachedBitmap;
            }

            try
            {
                using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SentinelScan.Icon.png");
                if (stream != null)
                {
                    _cachedBitmap = new Bitmap(stream);
                    return _cachedBitmap;
                }
            }
            catch
            {
                // Fallback safely
            }

            return null;
        }
    }
}
