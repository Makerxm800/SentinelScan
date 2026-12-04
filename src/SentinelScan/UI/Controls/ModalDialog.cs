using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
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
                Icon = AppIconLoader.GetWindowIcon(),
                Width = 470,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Background = p.SurfaceBrush
            };

            var outer = new Border
            {
                Padding = new Thickness(24),
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1),
                Opacity = 0.0,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = TransformOperations.Parse("scale(0.96, 0.96)"),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(170),
                        Easing = new CubicEaseOut()
                    },
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(180),
                        Easing = new CubicEaseOut()
                    }
                }
            };

            var stack = new StackPanel { Spacing = 16 };

            var headerRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            Color iconColor = isDanger ? p.Danger : p.Accent;
            var iconBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(40, iconColor.R, iconColor.G, iconColor.B)),
                Child = SvgIcons.Create(
                    isDanger ? SvgIcons.ShieldAlert : SvgIcons.ShieldCheck,
                    18,
                    new SolidColorBrush(iconColor))
            };

            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 17,
                FontWeight = FontWeight.Bold,
                Foreground = p.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            headerRow.Children.Add(iconBadge);
            headerRow.Children.Add(titleBlock);

            var msgBlock = new TextBlock
            {
                Text = message,
                FontSize = 13,
                Foreground = p.TextSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20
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
                var cancelBtn = new ActionButton(cancelLabel, null, ActionButtonStyle.Surface, 102, 36, 8);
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
                122,
                36,
                8);
            okBtn.Clicked += (_, _) =>
            {
                result = true;
                dialog.Close();
            };
            buttonsRow.Children.Add(okBtn);

            stack.Children.Add(headerRow);
            stack.Children.Add(msgBlock);
            stack.Children.Add(buttonsRow);

            outer.Child = stack;
            dialog.Content = outer;

            dialog.Opened += (_, _) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    outer.Opacity = 1.0;
                    outer.RenderTransform = TransformOperations.Parse("scale(1, 1)");
                });
            };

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
