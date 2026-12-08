using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    /// <summary>
    /// Unified single-window in-app modal overlay manager.
    /// Renders Settings, Self-Updater, Confirm, and Info dialogs directly inside MainWindow
    /// so Windows/macOS never spawn extra taskbar windows or duplicate OS titlebars.
    /// </summary>
    public static class ModalDialog
    {
        private static Grid? _overlayRoot;
        private static readonly List<ActiveLayer> _stack = new List<ActiveLayer>();

        private sealed class ActiveLayer
        {
            public Grid LayerGrid { get; }
            public Action? OnEscapeCancel { get; }

            public ActiveLayer(Grid layerGrid, Action? onEscapeCancel)
            {
                LayerGrid = layerGrid;
                OnEscapeCancel = onEscapeCancel;
            }
        }

        public static void AttachOverlayHost(Grid overlayHost, Window hostWindow)
        {
            _overlayRoot = overlayHost;
            _overlayRoot.IsVisible = false;

            hostWindow.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && _stack.Count > 0)
                {
                    ActiveLayer top = _stack[_stack.Count - 1];
                    if (top.OnEscapeCancel != null)
                    {
                        e.Handled = true;
                        top.OnEscapeCancel();
                    }
                }
            };
        }

        public static Task<T> ShowCustomOverlayAsync<T>(
            Func<Action<T>, Control> contentFactory,
            T cancelDefault,
            bool closeOnBackdropClick = false)
        {
            var tcs = new TaskCompletionSource<T>();

            if (_overlayRoot == null)
            {
                tcs.TrySetResult(cancelDefault);
                return tcs.Task;
            }

            bool closed = false;
            ActiveLayer? layerEntry = null;

            void CompleteAndClose(T result)
            {
                if (closed) return;
                closed = true;

                if (layerEntry != null && _overlayRoot != null)
                {
                    _stack.Remove(layerEntry);
                    _overlayRoot.Children.Remove(layerEntry.LayerGrid);
                    _overlayRoot.IsVisible = _stack.Count > 0;
                }

                tcs.TrySetResult(result);
            }

            var backdrop = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(186, 6, 9, 18)),
                Opacity = 0,
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(150),
                        Easing = new CubicEaseOut()
                    }
                }
            };

            if (closeOnBackdropClick)
            {
                UiSafeClick.Attach(backdrop, (_, _) => { }, _ => CompleteAndClose(cancelDefault));
            }
            else
            {
                // Swallow pointer events so clicks cannot pass through to underlying main window views
                backdrop.PointerPressed += (_, e) => e.Handled = true;
            }

            Control modalCard = contentFactory(CompleteAndClose);
            var animatedWrapper = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(28),
                Opacity = 0,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = TransformOperations.Parse("scale(0.96, 0.96)"),
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(165),
                        Easing = new CubicEaseOut()
                    },
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(165),
                        Easing = new CubicEaseOut()
                    }
                },
                Child = modalCard
            };

            var layerGrid = new Grid();
            layerGrid.Children.Add(backdrop);
            layerGrid.Children.Add(animatedWrapper);

            layerEntry = new ActiveLayer(layerGrid, () => CompleteAndClose(cancelDefault));
            _stack.Add(layerEntry);

            _overlayRoot.Children.Add(layerGrid);
            _overlayRoot.IsVisible = true;

            Dispatcher.UIThread.Post(() =>
            {
                backdrop.Opacity = 1.0;
                animatedWrapper.Opacity = 1.0;
                animatedWrapper.RenderTransform = TransformOperations.Parse("scale(1, 1)");
            });

            return tcs.Task;
        }

        public static Task ShowInfoAsync(Window? owner, string title, string message, string buttonLabel = "OK")
        {
            return ShowCustomOverlayAsync<bool>(
                close => BuildStandardCard(title, message, buttonLabel, null, false, close),
                cancelDefault: false,
                closeOnBackdropClick: true);
        }

        public static Task<bool> ShowConfirmAsync(
            Window? owner,
            string title,
            string message,
            string confirmLabel = "Confirm",
            bool isDanger = false)
        {
            return ShowCustomOverlayAsync<bool>(
                close => BuildStandardCard(title, message, confirmLabel, "Cancel", isDanger, close),
                cancelDefault: false,
                closeOnBackdropClick: false);
        }

        private static Control BuildStandardCard(
            string title,
            string message,
            string primaryLabel,
            string? cancelLabel,
            bool dangerPrimary,
            Action<bool> close)
        {
            ThemePalette p = ThemeManager.Current;

            string iconSvg = dangerPrimary ? SvgIcons.WarningTriangle : SvgIcons.ShieldCheck;
            Color tone = dangerPrimary ? p.Danger : p.Accent;

            var iconBox = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(40, tone.R, tone.G, tone.B)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
                Child = SvgIcons.Create(iconSvg, 19, new SolidColorBrush(tone))
            };

            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 16.5,
                FontWeight = FontWeight.Bold,
                Foreground = p.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };

            var closeBtn = new ActionButton(string.Empty, SvgIcons.XMark, ActionButtonStyle.Surface, 32, 32, 8);
            closeBtn.Clicked += (_, _) => close(false);

            var topRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };
            Grid.SetColumn(iconBox, 0);
            Grid.SetColumn(titleBlock, 1);
            Grid.SetColumn(closeBtn, 2);
            topRow.Children.Add(iconBox);
            topRow.Children.Add(titleBlock);
            topRow.Children.Add(closeBtn);

            var msgText = new TextBlock
            {
                Text = message,
                FontSize = 13.5,
                LineHeight = 20,
                Foreground = p.TextSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 460
            };

            var msgScroll = UiFactory.ApplySmoothScroll(new ScrollViewer
            {
                MaxHeight = 250,
                Content = msgText
            });

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 6, 0, 0)
            };

            if (!string.IsNullOrEmpty(cancelLabel))
            {
                var cancelBtn = new ActionButton(cancelLabel, null, ActionButtonStyle.Surface, 96, 36, 8);
                cancelBtn.Clicked += (_, _) => close(false);
                btnRow.Children.Add(cancelBtn);
            }

            var okBtn = new ActionButton(
                primaryLabel,
                null,
                dangerPrimary ? ActionButtonStyle.Danger : ActionButtonStyle.PrimaryBlue,
                114,
                36,
                8);
            okBtn.Clicked += (_, _) => close(true);
            btnRow.Children.Add(okBtn);

            var stack = new StackPanel
            {
                Spacing = 16,
                Children = { topRow, msgScroll, btnRow }
            };

            return new Border
            {
                MinWidth = 410,
                MaxWidth = 520,
                Background = p.SurfaceBrush,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(22, 20),
                BoxShadow = new BoxShadows(new BoxShadow
                {
                    OffsetX = 0,
                    OffsetY = 14,
                    Blur = 38,
                    Color = Color.FromArgb(150, 0, 0, 0)
                }),
                Child = stack
            };
        }
    }
}
