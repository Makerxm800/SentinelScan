using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SentinelScan.Models;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public static class LayoutPickerPopup
    {
        public static Flyout Create(
            Func<LayoutMode> getCurrentMode,
            Action<LayoutMode> onModeSelected)
        {
            var flyout = new Flyout
            {
                Placement = PlacementMode.BottomEdgeAlignedRight
            };

            var cards = new List<LayoutChoiceCard>();

            var headerTitle = new TextBlock
            {
                Text = "Navigation Menu Layout",
                FontSize = 14,
                FontWeight = FontWeight.Bold
            };
            var headerSub = new TextBlock
            {
                Text = "Choose where SentinelScan places its navigation menu:",
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };

            (LayoutMode Mode, string Title, string Desc, string Icon)[] specs =
            {
                (LayoutMode.Sidebar, "Left Sidebar (Full)", "Full vertical rail on the left with icons & labels", SvgIcons.LayoutSidebar),
                (LayoutMode.Compact, "Compact Rail (Icons)", "Slim left icon rail for maximum workspace width", SvgIcons.LayoutCompact),
                (LayoutMode.Topbar, "Top Tab Bar", "Horizontal tab strip directly under the top header", SvgIcons.LayoutTopbar),
                (LayoutMode.BottomDock, "Bottom Floating Dock", "Centered floating pill dock above the status bar", SvgIcons.LayoutBottomDock)
            };

            var stack = new StackPanel
            {
                Width = 332,
                Spacing = 7
            };
            stack.Children.Add(headerTitle);
            stack.Children.Add(headerSub);

            foreach (var s in specs)
            {
                var card = new LayoutChoiceCard(s.Mode, s.Title, s.Desc, s.Icon);
                card.Selected += (_, chosen) =>
                {
                    onModeSelected(chosen);
                    foreach (var c in cards)
                    {
                        c.SetActive(c.Mode == chosen);
                    }
                    flyout.Hide();
                };
                cards.Add(card);
                stack.Children.Add(card);
            }

            var outer = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14),
                Child = stack
            };

            flyout.Opened += (_, _) =>
            {
                ThemePalette p = ThemeManager.Current;
                outer.Background = p.SurfaceBrush;
                outer.BorderBrush = p.BorderBrush;
                headerTitle.Foreground = p.TextPrimaryBrush;
                headerSub.Foreground = p.TextMutedBrush;

                LayoutMode current = getCurrentMode();
                foreach (var c in cards)
                {
                    c.SetActive(c.Mode == current);
                }
            };

            flyout.Content = outer;
            return flyout;
        }

        public sealed class LayoutChoiceCard : Border
        {
            public LayoutMode Mode { get; }
            private readonly Border _iconBox;
            private readonly PathIcon _icon;
            private readonly TextBlock _titleBlock;
            private readonly TextBlock _descBlock;
            private readonly Border _activeBadge;
            private readonly TextBlock _activeText;
            private bool _isActive;
            private bool _isHovered;

            public event EventHandler<LayoutMode>? Selected;

            public LayoutChoiceCard(LayoutMode mode, string title, string desc, string iconSvg)
            {
                Mode = mode;
                CornerRadius = new CornerRadius(9);
                BorderThickness = new Thickness(1);
                Padding = new Thickness(11, 9);
                Cursor = new Cursor(StandardCursorType.Hand);
                RenderTransformOrigin = RelativePoint.Center;
                RenderTransform = UiAnim.Identity;
                Transitions = UiAnim.CreateControlTransitions();

                var grid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
                };

                _icon = SvgIcons.Create(iconSvg, 18, Brushes.White);
                _iconBox = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(0, 0, 11, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _icon
                };
                Grid.SetColumn(_iconBox, 0);

                var textCol = new StackPanel
                {
                    Spacing = 2,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                _titleBlock = new TextBlock
                {
                    Text = title,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold
                };
                _descBlock = new TextBlock
                {
                    Text = desc,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                };
                textCol.Children.Add(_titleBlock);
                textCol.Children.Add(_descBlock);
                Grid.SetColumn(textCol, 1);

                _activeText = new TextBlock
                {
                    Text = "ACTIVE",
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                    Foreground = Brushes.White
                };
                _activeBadge = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(7, 2.5),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsVisible = false,
                    Child = _activeText
                };
                Grid.SetColumn(_activeBadge, 2);

                grid.Children.Add(_iconBox);
                grid.Children.Add(textCol);
                grid.Children.Add(_activeBadge);
                Child = grid;

                PointerEntered += (_, _) =>
                {
                    _isHovered = true;
                    RenderTransform = UiAnim.Hover;
                    RefreshColors();
                };
                PointerExited += (_, _) =>
                {
                    _isHovered = false;
                    RenderTransform = UiAnim.Identity;
                    RefreshColors();
                };
                PointerPressed += (_, e) =>
                {
                    if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                    {
                        RenderTransform = UiAnim.Pressed;
                    }
                };
                PointerReleased += (_, _) =>
                {
                    RenderTransform = _isHovered ? UiAnim.Hover : UiAnim.Identity;
                    if (_isHovered)
                    {
                        Selected?.Invoke(this, Mode);
                    }
                };

                RefreshColors();
            }

            public void SetActive(bool active)
            {
                _isActive = active;
                RefreshColors();
            }

            public void RefreshColors()
            {
                ThemePalette p = ThemeManager.Current;
                _activeBadge.IsVisible = _isActive;
                _activeBadge.Background = p.AccentBrush;

                if (_isActive)
                {
                    Background = new SolidColorBrush(Color.FromArgb(38, p.Accent.R, p.Accent.G, p.Accent.B));
                    BorderBrush = p.AccentBrush;
                    _iconBox.Background = p.AccentBrush;
                    _icon.Foreground = Brushes.White;
                }
                else if (_isHovered)
                {
                    Background = p.SurfaceHoverBrush;
                    BorderBrush = p.BorderBrush;
                    _iconBox.Background = p.SurfaceBrush;
                    _icon.Foreground = p.TextPrimaryBrush;
                }
                else
                {
                    Background = p.SurfaceAltBrush;
                    BorderBrush = p.BorderBrush;
                    _iconBox.Background = p.SurfaceBrush;
                    _icon.Foreground = p.TextMutedBrush;
                }

                _titleBlock.Foreground = p.TextPrimaryBrush;
                _descBlock.Foreground = p.TextMutedBrush;
            }
        }
    }
}
