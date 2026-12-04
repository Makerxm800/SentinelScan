using System.Drawing;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Views
{
    public abstract class ThemedViewBase : UserControl
    {
        protected ThemedViewBase()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer,
                true);

            Dock = DockStyle.Fill;
            AutoScroll = true;
            BackColor = ThemeManager.Current.BgPrimary;
        }

        public abstract void ApplyTheme(ThemePalette palette);

        public virtual void OnNavigatedTo()
        {
        }
    }
}
