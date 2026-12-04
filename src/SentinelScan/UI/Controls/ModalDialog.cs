using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public static class ModalDialog
    {
        public static async Task ShowInfoAsync(Window? owner, string title, string message)
        {
            await ShowCoreAsync(owner, title, message, confirmLabel: "OK", cancelLabel: null, isDanger: false);
        }

        public static async Task<bool> ShowConfirmAsync(
            Window? owner,
            string title,
            string message,
            string confirmLabel = "Confirm",
            bool isDanger = false)
        {
            return await ShowCoreAsync(owner, title, message, confirmLabel, "Cancel", isDanger);
        }

        private static async Task<bool> ShowCoreAsync(
            Window? owner,
            string title,
            string message,
            string confirmLabel,
            string? cancelLabel,
            bool isDanger)
        {
            ThemePalette p = ThemeManager.Current;
            bool result = false;

            var dialog = new Window
            {
                Title = title,
                Width = 460,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Background = p.SurfaceBrush
            };

            var outer = new Border
            {
                Padding = new Thickness(24),
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1)
            };

            var stack = new StackPanel { Spacing = 16 };

            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 17,
                FontWeight = FontWeight.Bold,
                Foreground = p.TextPrimaryBrush
            };

            var msgBlock = new TextBlock
            {
                Text = message,
                FontSize = 13,
                Foreground = p.TextSecondaryBrush,
                TextWrapping = TextWrapping.Wrap
            };

            var buttonsRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 6, 0, 0)
            };

            if (!string.IsNullOrEmpty(cancelLabel))
            {
                var cancelBtn = new ActionButton(cancelLabel, null, ActionButtonStyle.Surface, 98, 36, 7);
                cancelBtn.Clicked += (_, _) =>
                {
                    result = false;
                    dialog.Close();
                };
                buttonsRow.Children.Add(cancelBtn);
            }

            var okBtn = new ActionButton(
                confirmLabel,
                null,
                isDanger ? ActionButtonStyle.Danger : ActionButtonStyle.PrimaryBlue,
                118,
                36,
                7);
            okBtn.Clicked += (_, _) =>
            {
                result = true;
                dialog.Close();
            };
            buttonsRow.Children.Add(okBtn);

            stack.Children.Add(titleBlock);
            stack.Children.Add(msgBlock);
            stack.Children.Add(buttonsRow);

            outer.Child = stack;
            dialog.Content = outer;

            if (owner != null)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                dialog.Show();
            }

            return result;
        }
    }
}
