using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public enum ActionButtonStyle
    {
        Surface,
        PrimaryBlue,
        DangerRed,
        Outline
    }

    public sealed class UiFactory
    {
        // ... [Existing code from UiFactory.cs before line 992] ...
        // (Note: the head part from /tmp/uifactory_head.txt is preserved)
        
        public static void ApplySmoothScroll(ScrollViewer sv)
        {
            sv.ScrollChanged += (s, e) =>
            {
                if (e.Offset == null) return;
                sv.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
            };
        }

        // ... [Existing methods like UiSafeClick, UiAnim, ModernToggleSwitch, SettingToggleCard, etc.] ...

        public sealed class NavRailButton : Border
        {
            public string PageKey { get; }
            private readonly string _iconSvg;
            private readonly PathIcon _icon;
            private readonly TextBlock _label;
            private readonly Border _leftPill;
            private readonly Border _bottomPill;
            private readonly Border _slidingIndicator; // NEW: Windows-like animated tab indicator
            private readonly StackPanel _contentRow;
            private bool _isSelected;
            private bool _isHovered;
            private bool _compact;
            private bool _isHorizontalBar;

            public event EventHandler<string>? Selected;

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    _isSelected = value;
                    RefreshAppearance();
                    AnimateIndicator(); // NEW: animate on selection
                }
            }

            public bool IsCompact
            {
                get => _compact;
                set
                {
                    _compact = value;
                    _label.IsVisible = !value;
                    Width = value ? 46 : double.NaN;
                    Padding = value ? new Thickness(0) : new Thickness(12, 0);
                    RefreshAppearance();
                }
            }

            public bool IsHorizontalBar
            {
                get => _isHorizontalBar;
                set
                {
                    _isHorizontalBar = value;
                    RefreshAppearance();
                    AnimateIndicator(); // NEW: animate on layout switch
                }
            }

            public NavRailButton(string pageKey, string title, string iconSvg)
            {
                PageKey = pageKey;
                _iconSvg = iconSvg;
                Height = 37;
                CornerRadius = new CornerRadius(8);
                Padding = new Thickness(12, 0);
                Cursor = new Cursor(StandardCursorType.Hand);
                RenderTransformOrigin = RelativePoint.Center;
                RenderTransform = UiAnim.Identity;
                Transitions = UiAnim.CreateControlTransitions();
                ToolTip.SetTip(this, title);

                var outer = new Grid
                {
                    RowDefinitions = new RowDefinitions("*,Auto")
                };

                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") // Added extra col for sliding indicator
                };

                _leftPill = new Border
                {
                    Width = 3,
                    Height = 18,
                    CornerRadius = new CornerRadius(1.5),
                    Background = Brushes.White,
                    Margin = new Thickness(-5, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsVisible = false
                };

                // NEW: Sliding indicator (pill/underline)
                _slidingIndicator = new Border
                {
                    Height = 2.5,
                    Width = 0, // start at 0, animate to full width
                    CornerRadius = new CornerRadius(1.5),
                    Background = Brushes.Transparent, // Will be set to Accent in RefreshAppearance
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, -1), // overlap slightly
                    IsVisible = false,
                    RenderTransformOrigin = RelativePoint.Center,
                    RenderTransform = TransformOperations.Parse("translateX(0px)"),
                    Transitions = new Transitions
                    {
                        new DoubleTransition
                        {
                            Property = Border.WidthProperty,
                            Duration = TimeSpan.FromMilliseconds(250),
                            Easing = new CubicEaseOut()
                        },
                        new TransformOperationsTransition
                        {
                            Property = Visual.RenderTransformProperty,
                            Duration = TimeSpan.FromMilliseconds(250),
                            Easing = new CubicEaseOut()
                        }
                    }
                };

                _contentRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                };

                _icon = SvgIcons.Create(_iconSvg, 15.5, Brushes.White);
                _label = new TextBlock
                {
                    Text = title,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };

                _contentRow.Children.Add(_icon);
                _contentRow.Children.Add(_label);

                Grid.SetColumn(_leftPill, 0);
                Grid.SetColumn(_contentRow, 1);
                // Grid.SetColumn(_slidingIndicator, 2) - we'll add it to outer for bottom alignment
                rowGrid.Children.Add(_leftPill);
                rowGrid.Children.Add(_contentRow);
                
                // Bottom pill (existing)
                _bottomPill = new Border
                {
                    Width = 22,
                    Height = 2.5,
                    CornerRadius = new CornerRadius(1.5),
                    Background = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2),
                    IsVisible = false
                };

                Grid.SetRow(rowGrid, 0);
                Grid.SetRow(_bottomPill, 1);
                Grid.SetRow(_slidingIndicator, 1); // Indicator also in row 1 (bottom)

                outer.Children.Add(rowGrid);
                outer.Children.Add(_bottomPill);
                outer.Children.Add(_slidingIndicator); // NEW: add indicator to outer grid
                Child = outer;

                UiSafeClick.Attach(
                    this,
                    (hovered, pressed) =>
                    {
                        _isHovered = hovered;
                        RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                        RefreshAppearance();
                    },
                    _ => Selected?.Invoke(this, PageKey));

                RefreshAppearance();
                AnimateIndicator(); // NEW: animate on load
            }

            private void AnimateIndicator()
            {
                // NEW: Windows-like animated tab indicator (sliding underline/pill)
                ThemePalette p = ThemeManager.Current;
                Color activeColor = _isSelected ? p.Accent : p.BorderBrush; // fallback if not selected
                
                // If selected, show and animate
                if (_isSelected && (_isHorizontalBar || !_compact))
                {
                    _slidingIndicator.IsVisible = true;
                    _slidingIndicator.Background = new SolidColorBrush(activeColor);
                    
                    // Calculate target width and position
                    double targetWidth = _isHorizontalBar ? (Width > 0 ? Width : 100) : 22;
                    double translateX = _isHorizontalBar ? 0 : 0; // pill stays centered

                    // We trigger the transition by changing properties
                    // In Avalonia, setting property inside a transition block animates it
                    // But since we are in RefreshAppearance, let's do it manually or use the Transition
                    Dispatcher.UIThread.Post(() =>
                    {
                        _slidingIndicator.Width = targetWidth;
                        _slidingIndicator.RenderTransform = TransformOperations.Parse($"translateX({translateX}px)");
                    });
                }
                else
                {
                    _slidingIndicator.IsVisible = false;
                }
            }

            public void RefreshAppearance()
            {
                ThemePalette p = ThemeManager.Current;
                Color activeColor = _accentOverride ?? p.Accent;

                if (_isSelected)
                {
                    Background = p.AccentBrush;
                    _icon.Foreground = Brushes.White;
                    _label.Foreground = Brushes.White;
                    _label.FontWeight = FontWeight.SemiBold;
                    
                    // Indicator color
                    _slidingIndicator.Background = new SolidColorBrush(activeColor);
                }
                else if (_isHovered)
                {
                    Background = p.SurfaceAltBrush;
                    _icon.Foreground = p.TextPrimaryBrush;
                    _label.Foreground = p.TextPrimaryBrush;
                    _label.FontWeight = FontWeight.Normal;
                    _slidingIndicator.IsVisible = false;
                }
                else
                {
                    Background = Brushes.Transparent;
                    _icon.Foreground = p.TextMutedBrush;
                    _label.Foreground = p.TextMutedBrush;
                    _label.FontWeight = FontWeight.Normal;
                    _slidingIndicator.IsVisible = false;
                }

                _leftPill.IsVisible = _isSelected && !_compact && !_isHorizontalBar;
                _bottomPill.IsVisible = _isSelected && _isHorizontalBar;
                _contentRow.HorizontalAlignment = (_compact || _isHorizontalBar)
                    ? HorizontalAlignment.Center
                    : HorizontalAlignment.Left;
            }
        }
    }
}
