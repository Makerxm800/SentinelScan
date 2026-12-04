using Avalonia.Controls;
using SentinelScan.Themes;

namespace SentinelScan.UI.Views
{
    public abstract class ThemedViewBase : UserControl
    {
        protected Window? OwnerWindow => TopLevel.GetTopLevel(this) as Window;

        public abstract void ApplyTheme(ThemePalette palette);

        public virtual void OnNavigatedTo()
        {
        }
    }
}
