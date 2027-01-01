using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using SentinelScan.Services;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public enum ActionButtonStyle
    {
        PrimaryBlue,
        SecondaryPurple,
        Surface,
        Danger,
        Success
    }

    public enum StatStripeKind
    {
        Blue,
        Amber,
        Red,
        Green
    }

    public static class UiAnim
    {
        private static readonly TransformOperations ScaleIdentity = TransformOperations.Parse("scale(1, 1)");
        private static readonly TransformOperations ScaleHover = TransformOperations.Parse("scale(1.012, 1.012)");
        private static readonly TransformOperations ScalePressed = TransformOperations.Parse("scale(0.975, 0.975)");
        private static readonly TransformOperations LiftHover = TransformOperations.Parse("translateY(-2px)");
        private static readonly TransformOperations TranslateZero = TransformOperations.Parse("translateY(0px)");

        public static TransformOperations Identity => ScaleIdentity;
        public static TransformOperations Hover => ScaleHover;
        public static TransformOperations Pressed => ScalePressed;
        public static TransformOperations CardLift => LiftHover;
        public static TransformOperations CardRest => TranslateZero;

        public static Transitions CreateControlTransitions()
        {
            return new Transitions
            {
                new BrushTransition
                {
                    Property = Border.BackgroundProperty,
                    Duration = TimeSpan.FromMilliseconds(155),
                    Easing = new CubicEaseOut()
                },
                new BrushTransition
                {
                    Property = Border.BorderBrushProperty,
                    Duration = TimeSpan.FromMilliseconds(155),
                    Easing = new CubicEaseOut()
                },
                new DoubleTransition
                {
                    Property = Visual.OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(145),
                    Easing = new CubicEaseOut()
                },
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = TimeSpan.FromMilliseconds(125),
                    Easing = new CubicEaseOut()
                }
            };
        }
    }

    /// <summary>
    /// Standard OS-grade click guard: tracks pointer bounds even while captured during press-and-drag.
    /// Moving the cursor outside the control before releasing cancels the click cleanly (zero misclicks).
    /// </summary>
    public static class UiSafeClick
    {
        public static void Attach(
            Control target,
            Action<bool, bool> onVisualStateChanged,
            Action<PointerReleasedEventArgs> onConfirmedClick,
            Func<PointerPressedEventArgs, bool>? allowPressFilter = null)
        {
            bool isHovered = false;
            bool isPressed = false;

            static bool IsPointInside(Control c, Point pt)
            {
                Size sz = c.Bounds.Size;
                return pt.X >= 0 && pt.Y >= 0 && pt.X <= sz.Width && pt.Y <= sz.Height;
            }

            target.PointerEntered += (_, _) =>
            {
                if (!isPressed)
                {
                    isHovered = true;
                    onVisualStateChanged(true, false);
                }
            };

            target.PointerExited += (_, _) =>
            {
                if (!isPressed)
                {
                    isHovered = false;
                    onVisualStateChanged(false, false);
                }
            };

            target.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(target).Properties.IsLeftButtonPressed)
                {
                    return;
                }

                if (allowPressFilter != null && !allowPressFilter(e))
                {
                    return;
                }

                isPressed = true;
                isHovered = true;
                onVisualStateChanged(true, true);
                e.Handled = true;
            };

            target.PointerMoved += (_, e) =>
            {
                bool inside = IsPointInside(target, e.GetPosition(target));
                if (isPressed)
                {
                    if (isHovered != inside)
                    {
                        isHovered = inside;
                        onVisualStateChanged(inside, inside);
                    }
                }
                else if (isHovered != inside)
                {
                    isHovered = inside;
                    onVisualStateChanged(inside, false);
                }
            };

            target.PointerReleased += (_, e) =>
            {
                if (!isPressed)
                {
                    return;
                }

                bool inside = IsPointInside(target, e.GetPosition(target));
                bool fire = inside && e.InitialPressMouseButton == MouseButton.Left;

                isPressed = false;
                isHovered = inside;
                onVisualStateChanged(inside, false);

                if (fire)
                {
                    e.Handled = true;
                    onConfirmedClick(e);
                }
            };

            target.PointerCaptureLost += (_, _) =>
            {
                if (isPressed)
                {
                    isPressed = false;
                    isHovered = false;
                    onVisualStateChanged(false, false);
                }
            };
        }
    }

    public sealed class ActionButton : Border
    {
        private readonly string? _iconSvg;
        private readonly PathIcon? _icon;
        private readonly TextBlock? _label;
        private ActionButtonStyle _style;
        private bool _isHovered;
        private bool _isPressed;
        private bool _isFocused;
        private bool _isEnabledState = true;

        public event EventHandler? Clicked;

        public bool IsActionEnabled
        {
            get => _isEnabledState;
            set
            {
                _isEnabledState = value;
                Opacity = value ? 1.0 : 0.45;
                Cursor = value ? new Cursor(StandardCursorType.Hand) : new Cursor(StandardCursorType.Arrow);
                if (!value)
                {
                    _isHovered = false;
                    _isPressed = false;
                }
                UpdateVisualTransform();
                RefreshColors();
            }
        }

        public ActionButtonStyle ButtonStyle
        {
            get => _style;
            set
            {
                _style = value;
                RefreshColors();
            }
        }

        public string LabelText
        {
            get => _label?.Text ?? string.Empty;
            set
            {
                if (_label != null)
                {
                    _label.Text = value;
                }
            }
        }

        public ActionButton(
            string text,
            string? iconSvg = null,
            ActionButtonStyle style = ActionButtonStyle.Surface,
            double width = double.NaN,
            double height = 38,
            double cornerRadius = 8)
        {
            _iconSvg = iconSvg;
            _style = style;

            bool iconOnly = string.IsNullOrEmpty(text);
            if (!double.IsNaN(width) && width > 0)
            {
                if (iconOnly)
                {
                    Width = width;
                }
                else
                {
                    MinWidth = width;
                }
            }

            Height = height;
            Focusable = true;
            CornerRadius = new CornerRadius(Math.Min(14, cornerRadius + 3));
            Padding = iconOnly ? new Thickness(0) : new Thickness(14, 0);
            Cursor = new Cursor(StandardCursorType.Hand);
            RenderTransformOrigin = RelativePoint.Center;
            RenderTransform = UiAnim.Identity;
            Transitions = UiAnim.CreateControlTransitions();

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 7,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!string.IsNullOrEmpty(_iconSvg))
            {
                _icon = SvgIcons.Create(_iconSvg, iconOnly ? 17 : 15, Brushes.White);
                row.Children.Add(_icon);
            }

            if (!iconOnly)
            {
                _label = new TextBlock
                {
                    Text = text,
                    FontSize = 13,
                    FontWeight = style == ActionButtonStyle.Surface ? FontWeight.Medium : FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                row.Children.Add(_label);
            }

            Child = row;

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    _isHovered = hovered;
                    _isPressed = pressed && _isEnabledState;
                    UpdateVisualTransform();
                    RefreshColors();
                },
                _ =>
                {
                    if (_isEnabledState)
                    {
                        Clicked?.Invoke(this, EventArgs.Empty);
                    }
                },
                _ => _isEnabledState);

            GotFocus += (_, _) => { _isFocused = true; RefreshColors(); };
            LostFocus += (_, _) => { _isFocused = false; RefreshColors(); };
            KeyDown += (_, e) =>
            {
                if (_isEnabledState && (e.Key == Key.Enter || e.Key == Key.Space))
                {
                    e.Handled = true;
                    Clicked?.Invoke(this, EventArgs.Empty);
                }
            };

            RefreshColors();
        }

        private void UpdateVisualTransform()
        {
            if (!_isEnabledState)
            {
                RenderTransform = UiAnim.Identity;
            }
            else if (_isPressed)
            {
                RenderTransform = UiAnim.Pressed;
            }
            else if (_isHovered)
            {
                RenderTransform = UiAnim.Hover;
            }
            else
            {
                RenderTransform = UiAnim.Identity;
            }
        }

        public void RefreshColors()
        {
            ThemePalette p = ThemeManager.Current;
            IBrush fg;

            switch (_style)
            {
                case ActionButtonStyle.PrimaryBlue:
                    Background = _isHovered && _isEnabledState ? p.AccentHoverBrush : p.AccentBrush;
                    BorderBrush = Brushes.Transparent;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.SecondaryPurple:
                    Background = _isHovered && _isEnabledState ? p.AccentSecondaryHoverBrush : p.AccentSecondaryBrush;
                    BorderBrush = Brushes.Transparent;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.Danger:
                    Color dc = p.Danger;
                    Background = _isHovered && _isEnabledState
                        ? new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, dc.R + 18), (byte)Math.Min(255, dc.G + 18), (byte)Math.Min(255, dc.B + 18)))
                        : p.DangerBrush;
                    BorderBrush = Brushes.Transparent;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.Success:
                    Background = p.SuccessBrush;
                    BorderBrush = Brushes.Transparent;
                    BorderThickness = new Thickness(0);
                    fg = new SolidColorBrush(Color.FromRgb(12, 26, 20));
                    break;

                default:
                    Background = _isHovered && _isEnabledState ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
                    BorderBrush = _isHovered && _isEnabledState
                        ? new SolidColorBrush(Color.FromArgb(140, p.Accent.R, p.Accent.G, p.Accent.B))
                        : p.BorderBrush;
                    BorderThickness = new Thickness(1);
                    fg = p.TextPrimaryBrush;
                    break;
            }

            if (_isFocused && _isEnabledState)
            {
                BorderBrush = p.AccentBrush;
                BorderThickness = new Thickness(2);
            }
            else if (_style == ActionButtonStyle.Surface)
            {
                BorderThickness = new Thickness(1);
            }
            else
            {
                BorderThickness = new Thickness(0);
            }

            if (_label != null)
            {
                _label.Foreground = fg;
            }
            if (_icon != null)
            {
                _icon.Foreground = fg;
            }
        }
    }

    public sealed class ModernToggleSwitch : Border
    {
        private readonly Border _thumb;
        private bool _isChecked;
        private bool _isHovered;
        private bool _isFocused;

        public event EventHandler<bool>? Toggled;

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked != value)
                {
                    _isChecked = value;
                    UpdateAppearance();
                }
            }
        }

        public ModernToggleSwitch(bool initial = false)
        {
            _isChecked = initial;
            // Normal size (v6.6.0 remake): 42x24 track, 16px thumb.
            Width = 42;
            Height = 24;
            Focusable = true;
            CornerRadius = new CornerRadius(12);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(3);
            Cursor = new Cursor(StandardCursorType.Hand);
            VerticalAlignment = VerticalAlignment.Center;
            Transitions = UiAnim.CreateControlTransitions();

            _thumb = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Transitions = new Transitions
                {
                    new TransformOperationsTransition
                    {
                        Property = Visual.RenderTransformProperty,
                        Duration = TimeSpan.FromMilliseconds(160),
                        Easing = new CubicEaseOut()
                    }
                }
            };

            Child = _thumb;

            UiSafeClick.Attach(
                this,
                (hovered, _) =>
                {
                    _isHovered = hovered;
                    UpdateAppearance();
                },
                _ =>
                {
                    _isChecked = !_isChecked;
                    UpdateAppearance();
                    Toggled?.Invoke(this, _isChecked);
                });

            GotFocus += (_, _) => { _isFocused = true; UpdateAppearance(); };
            LostFocus += (_, _) => { _isFocused = false; UpdateAppearance(); };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    _isChecked = !_isChecked;
                    UpdateAppearance();
                    Toggled?.Invoke(this, _isChecked);
                }
            };

            UpdateAppearance();
        }

        public void UpdateAppearance()
        {
            ThemePalette p = ThemeManager.Current;
            _thumb.RenderTransform = TransformOperations.Parse(_isChecked ? "translateX(18px)" : "translateX(0px)");

            if (_isChecked)
            {
                Background = _isHovered ? p.AccentHoverBrush : p.AccentBrush;
                BorderBrush = _isFocused ? p.TextPrimaryBrush : p.AccentBrush;
                _thumb.Background = Brushes.White;
            }
            else
            {
                Background = _isHovered ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
                BorderBrush = _isFocused ? p.AccentBrush : p.BorderBrush;
                _thumb.Background = p.TextSecondaryBrush;
            }
        }
    }

    public sealed class SettingToggleCard : Border
    {
        private readonly Border _iconBox;
        private readonly PathIcon _icon;
        private readonly TextBlock _titleBlock;
        private readonly TextBlock _descBlock;
        private readonly ModernToggleSwitch _toggle;
        private bool _isHovered;

        public event EventHandler<bool>? Toggled;

        public bool IsChecked
        {
            get => _toggle.IsChecked;
            set => _toggle.IsChecked = value;
        }

        public SettingToggleCard(string title, string description, string iconSvg, bool initialState = false)
        {
            CornerRadius = new CornerRadius(10);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(12, 10);
            Cursor = new Cursor(StandardCursorType.Hand);
            Transitions = UiAnim.CreateControlTransitions();

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };

            _icon = SvgIcons.Create(iconSvg, 17, Brushes.White);
            _iconBox = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0),
                Child = _icon
            };
            Grid.SetColumn(_iconBox, 0);

            var textStack = new StackPanel
            {
                Spacing = 3,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            _titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _descBlock = new TextBlock
            {
                Text = description,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            textStack.Children.Add(_titleBlock);
            textStack.Children.Add(_descBlock);
            Grid.SetColumn(textStack, 1);

            _toggle = new ModernToggleSwitch(initialState);
            _toggle.Toggled += (_, val) =>
            {
                ApplyTheme(ThemeManager.Current);
                Toggled?.Invoke(this, val);
            };
            Grid.SetColumn(_toggle, 2);

            grid.Children.Add(_iconBox);
            grid.Children.Add(textStack);
            grid.Children.Add(_toggle);
            Child = grid;

            UiSafeClick.Attach(
                this,
                (hovered, _) =>
                {
                    _isHovered = hovered;
                    ApplyTheme(ThemeManager.Current);
                },
                _ =>
                {
                    _toggle.IsChecked = !_toggle.IsChecked;
                    ApplyTheme(ThemeManager.Current);
                    Toggled?.Invoke(this, _toggle.IsChecked);
                },
                e =>
                {
                    if (e.Source is Visual v)
                    {
                        Visual? cur = v;
                        while (cur != null)
                        {
                            if (ReferenceEquals(cur, _toggle))
                            {
                                return false;
                            }
                            cur = cur.Parent as Visual;
                        }
                    }
                    return true;
                });

            ApplyTheme(ThemeManager.Current);
        }

        public void ApplyTheme(ThemePalette p)
        {
            Background = _isHovered ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
            BorderBrush = _toggle.IsChecked
                ? new SolidColorBrush(Color.FromArgb(110, p.Accent.R, p.Accent.G, p.Accent.B))
                : p.BorderBrush;

            _iconBox.Background = _toggle.IsChecked
                ? new SolidColorBrush(Color.FromArgb(42, p.Accent.R, p.Accent.G, p.Accent.B))
                : p.SurfaceBrush;
            _icon.Foreground = _toggle.IsChecked ? p.AccentBrush : p.TextMutedBrush;

            _titleBlock.Foreground = p.TextPrimaryBrush;
            _descBlock.Foreground = p.TextMutedBrush;
            _toggle.UpdateAppearance();
        }
    }

    public sealed class TabPillButton : Border
    {
        public string Key { get; }
        private readonly PathIcon _icon;
        private readonly TextBlock _titleBlock;
        private readonly Border _countBadge;
        private readonly TextBlock _countText;
        private readonly Color? _accentOverride;
        private bool _isSelected;
        private bool _isHovered;

        public event EventHandler<string>? Selected;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                RefreshAppearance();
            }
        }

        public void SetCount(int count)
        {
            _countText.Text = count.ToString("N0");
            RefreshAppearance();
        }

        public TabPillButton(string key, string title, string iconSvg, Color? accentOverride = null)
        {
            Key = key;
            _accentOverride = accentOverride;
            Height = 36;
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(13, 0);
            Cursor = new Cursor(StandardCursorType.Hand);
            RenderTransformOrigin = RelativePoint.Center;
            RenderTransform = UiAnim.Identity;
            Transitions = UiAnim.CreateControlTransitions();

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };

            _icon = SvgIcons.Create(iconSvg, 14, Brushes.White);
            _titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };

            _countText = new TextBlock
            {
                Text = "0",
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _countBadge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 1.5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _countText
            };

            row.Children.Add(_icon);
            row.Children.Add(_titleBlock);
            row.Children.Add(_countBadge);
            Child = row;

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    _isHovered = hovered;
                    RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                    RefreshAppearance();
                },
                _ => Selected?.Invoke(this, Key));

            RefreshAppearance();
        }

        public void RefreshAppearance()
        {
            ThemePalette p = ThemeManager.Current;
            Color activeColor = _accentOverride ?? p.Accent;

            if (_isSelected)
            {
                Background = new SolidColorBrush(Color.FromArgb(42, activeColor.R, activeColor.G, activeColor.B));
                BorderBrush = new SolidColorBrush(Color.FromArgb(185, activeColor.R, activeColor.G, activeColor.B));
                _icon.Foreground = new SolidColorBrush(activeColor);
                _titleBlock.Foreground = p.TextPrimaryBrush;
                _countBadge.Background = new SolidColorBrush(activeColor);
                _countText.Foreground = Brushes.White;
            }
            else if (_isHovered)
            {
                Background = p.SurfaceHoverBrush;
                BorderBrush = p.BorderBrush;
                _icon.Foreground = p.TextSecondaryBrush;
                _titleBlock.Foreground = p.TextPrimaryBrush;
                _countBadge.Background = p.SurfaceBrush;
                _countText.Foreground = p.TextSecondaryBrush;
            }
            else
            {
                Background = p.SurfaceBrush;
                BorderBrush = p.BorderBrush;
                _icon.Foreground = p.TextMutedBrush;
                _titleBlock.Foreground = p.TextSecondaryBrush;
                _countBadge.Background = p.SurfaceAltBrush;
                _countText.Foreground = p.TextMutedBrush;
            }
        }
    }

    public sealed class StatCardWidget : Border
    {
        private readonly Border _stripe;
        private readonly TextBlock _titleBlock;
        private readonly TextBlock _valueBlock;
        private StatStripeKind _stripeKind;

        public string TitleText
        {
            get => _titleBlock.Text ?? string.Empty;
            set => _titleBlock.Text = value;
        }

        public string ValueText
        {
            get => _valueBlock.Text ?? string.Empty;
            set => _valueBlock.Text = value;
        }

        public StatStripeKind StripeKind
        {
            get => _stripeKind;
            set
            {
                _stripeKind = value;
                ApplyTheme(ThemeManager.Current);
            }
        }

        public StatCardWidget(string title, string value, StatStripeKind stripeKind, double width = double.NaN)
        {
            _stripeKind = stripeKind;
            if (!double.IsNaN(width) && width > 0)
            {
                MinWidth = Math.Min(155, width);
            }
            else
            {
                MinWidth = 155;
            }
            HorizontalAlignment = HorizontalAlignment.Stretch;
            Height = 78;
            CornerRadius = new CornerRadius(14);
            BorderThickness = new Thickness(1);
            ClipToBounds = true;
            RenderTransform = UiAnim.CardRest;
            Transitions = UiAnim.CreateControlTransitions();

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("4,*")
            };

            _stripe = new Border();
            Grid.SetColumn(_stripe, 0);

            var content = new StackPanel
            {
                Margin = new Thickness(16, 10, 14, 10),
                Spacing = 3,
                VerticalAlignment = VerticalAlignment.Center
            };

            _titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            _valueBlock = new TextBlock
            {
                Text = value,
                FontSize = 24,
                FontWeight = FontWeight.Bold
            };

            content.Children.Add(_titleBlock);
            content.Children.Add(_valueBlock);
            Grid.SetColumn(content, 1);

            grid.Children.Add(_stripe);
            grid.Children.Add(content);
            Child = grid;

            PointerEntered += (_, _) => RenderTransform = UiAnim.CardLift;
            PointerExited += (_, _) => RenderTransform = UiAnim.CardRest;

            ApplyTheme(ThemeManager.Current);
        }

        public void ApplyTheme(ThemePalette p)
        {
            Background = p.SurfaceBrush;
            BorderBrush = p.BorderBrush;
            _titleBlock.Foreground = p.TextMutedBrush;
            _valueBlock.Foreground = p.TextPrimaryBrush;
            _stripe.Background = _stripeKind switch
            {
                StatStripeKind.Amber => p.WarningBrush,
                StatStripeKind.Red => p.DangerBrush,
                StatStripeKind.Green => p.SuccessBrush,
                _ => p.AccentBrush
            };
        }
    }

    public sealed class DriveCardWidget : Border
    {
        public string RootPath { get; }
        private readonly PathIcon _diskIcon;
        private readonly TextBlock _driveTitle;
        private readonly TextBlock _driveSub;
        private readonly Border _barTrack;
        private readonly Border _barFill;
        private readonly TextBlock _usageLeft;
        private readonly TextBlock _usageRight;
        private readonly ActionButton _openBtn;
        private readonly ActionButton _scanBtn;
        private readonly int _usedPct;

        public event EventHandler<string>? ScanRequested;

        public DriveCardWidget(string rootPath, string displayName, string driveTypeLabel, long usedBytes, long totalBytes)
        {
            RootPath = rootPath;
            Width = 286;
            Height = 150;
            CornerRadius = new CornerRadius(10);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(16, 14);
            Margin = new Thickness(0, 0, 14, 14);
            RenderTransform = UiAnim.CardRest;
            Transitions = UiAnim.CreateControlTransitions();

            long safeTotal = Math.Max(1L, totalBytes);
            double totalGb = safeTotal / (1024.0 * 1024.0 * 1024.0);
            double usedGb = Math.Max(0L, usedBytes) / (1024.0 * 1024.0 * 1024.0);
            _usedPct = (int)Math.Clamp(Math.Round((usedBytes / (double)safeTotal) * 100.0), 0, 100);

            var rootStack = new StackPanel { Spacing = 11 };

            var topRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            _diskIcon = SvgIcons.Create(SvgIcons.FloppyDisk, 24, Brushes.White);
            var titleStack = new StackPanel { Spacing = 1 };
            _driveTitle = new TextBlock
            {
                Text = displayName,
                FontSize = 17.5,
                FontWeight = FontWeight.Bold
            };
            _driveSub = new TextBlock
            {
                Text = driveTypeLabel,
                FontSize = 11.5
            };
            titleStack.Children.Add(_driveTitle);
            titleStack.Children.Add(_driveSub);
            topRow.Children.Add(_diskIcon);
            topRow.Children.Add(titleStack);

            _barTrack = new Border
            {
                Height = 8,
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true
            };

            double barWidth = 250.0 * (_usedPct / 100.0);
            _barFill = new Border
            {
                Height = 8,
                Width = Math.Max(6, barWidth),
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _barTrack.Child = _barFill;

            var usageGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };
            _usageLeft = new TextBlock
            {
                Text = $"{usedGb:F1} GB / {totalGb:F1} GB",
                FontSize = 11.5
            };
            _usageRight = new TextBlock
            {
                Text = $"{_usedPct}%",
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold
            };
            Grid.SetColumn(_usageLeft, 0);
            Grid.SetColumn(_usageRight, 1);
            usageGrid.Children.Add(_usageLeft);
            usageGrid.Children.Add(_usageRight);

            var btnGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };
            _openBtn = new ActionButton("Open", null, ActionButtonStyle.Surface, 70, 32, 6);
            _openBtn.Clicked += (_, _) => PlatformShellHelper.OpenPathOrUrl(RootPath);

            _scanBtn = new ActionButton("Scan", SvgIcons.Play, ActionButtonStyle.PrimaryBlue, 96, 32, 6);
            _scanBtn.Clicked += (_, _) => ScanRequested?.Invoke(this, RootPath);

            Grid.SetColumn(_openBtn, 0);
            Grid.SetColumn(_scanBtn, 2);
            btnGrid.Children.Add(_openBtn);
            btnGrid.Children.Add(_scanBtn);

            rootStack.Children.Add(topRow);
            rootStack.Children.Add(_barTrack);
            rootStack.Children.Add(usageGrid);
            rootStack.Children.Add(btnGrid);

            Child = rootStack;

            PointerEntered += (_, _) => RenderTransform = UiAnim.CardLift;
            PointerExited += (_, _) => RenderTransform = UiAnim.CardRest;

            ApplyTheme(ThemeManager.Current);
        }

        public void ApplyTheme(ThemePalette p)
        {
            Background = p.SurfaceBrush;
            BorderBrush = p.BorderBrush;
            _diskIcon.Foreground = p.TextSecondaryBrush;
            _driveTitle.Foreground = p.TextPrimaryBrush;
            _driveSub.Foreground = p.TextMutedBrush;
            _barTrack.Background = p.SurfaceAltBrush;
            _barFill.Background = _usedPct >= 90 ? p.DangerBrush : p.AccentBrush;
            _usageLeft.Foreground = p.TextMutedBrush;
            _usageRight.Foreground = p.TextSecondaryBrush;
            _openBtn.RefreshColors();
            _scanBtn.RefreshColors();
        }
    }

    public static class UiFactory
    {
        /// <summary>
        /// Attaches smooth CubicEaseOut inertial mouse-wheel &amp; trackpad scrolling to any ScrollViewer.
        /// </summary>
        public static ScrollViewer ApplySmoothScroll(ScrollViewer sv)
        {
            double targetY = 0;
            bool animating = false;
            DispatcherTimer? timer = null;

            sv.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
            {
                // Preserve native smooth pixel scrolling on macOS trackpads when horizontal delta or fractional gesture is active
                if (Math.Abs(e.Delta.X) > 0.01 && Math.Abs(e.Delta.Y) < 0.01)
                {
                    return;
                }

                double maxScrollY = Math.Max(0, sv.Extent.Height - sv.Viewport.Height);
                if (maxScrollY <= 0.5)
                {
                    return;
                }

                if (!animating)
                {
                    targetY = sv.Offset.Y;
                }

                double step = e.Delta.Y * 76.0;
                targetY = Math.Clamp(targetY - step, 0, maxScrollY);
                e.Handled = true;

                if (timer == null)
                {
                    timer = new DispatcherTimer(TimeSpan.FromMilliseconds(14), DispatcherPriority.Render, (_, _) =>
                    {
                        double currentY = sv.Offset.Y;
                        double maxNow = Math.Max(0, sv.Extent.Height - sv.Viewport.Height);
                        targetY = Math.Clamp(targetY, 0, maxNow);

                        double diff = targetY - currentY;
                        if (Math.Abs(diff) < 0.65)
                        {
                            sv.Offset = new Vector(sv.Offset.X, targetY);
                            animating = false;
                            timer?.Stop();
                            return;
                        }

                        double nextY = currentY + (diff * 0.28);
                        sv.Offset = new Vector(sv.Offset.X, nextY);
                    });
                }

                if (!animating)
                {
                    animating = true;
                    timer.Start();
                }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

            return sv;
        }
    }

    public sealed class NavRailButton : Border
    {
        public string PageKey { get; }
        private readonly string _iconSvg;
        private readonly PathIcon _icon;
        private readonly Border _iconTile;
        private readonly TextBlock _label;
        private readonly Border _leftPill;
        private readonly Border _bottomPill;
        private readonly StackPanel _contentRow;
        private bool _isSelected;
        private bool _isHovered;
        private bool _compact;

        public event EventHandler<string>? Selected;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                bool changed = _isSelected != value;
                _isSelected = value;
                RefreshAppearance(changed);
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
                Padding = value ? new Thickness(0) : new Thickness(8, 0);
                RefreshAppearance(false);
            }
        }

        public NavRailButton(string pageKey, string title, string iconSvg)
        {
            PageKey = pageKey;
            _iconSvg = iconSvg;
            Height = 42;
            CornerRadius = new CornerRadius(10);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(8, 0);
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
                ColumnDefinitions = new ColumnDefinitions("Auto,*")
            };

            _leftPill = new Border
            {
                Width = 3.5,
                Height = 0,
                Opacity = 0,
                CornerRadius = new CornerRadius(2),
                Background = Brushes.White,
                Margin = new Thickness(-5, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = false,
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Layoutable.HeightProperty,
                        Duration = TimeSpan.FromMilliseconds(210),
                        Easing = new CubicEaseOut()
                    },
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(180),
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
            _icon.HorizontalAlignment = HorizontalAlignment.Center;
            _icon.VerticalAlignment = VerticalAlignment.Center;
            _iconTile = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _icon
            };
            _label = new TextBlock
            {
                Text = title,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };

            _contentRow.Children.Add(_iconTile);
            _contentRow.Children.Add(_label);

            Grid.SetColumn(_leftPill, 0);
            Grid.SetColumn(_contentRow, 1);
            rowGrid.Children.Add(_leftPill);
            rowGrid.Children.Add(_contentRow);
            Grid.SetRow(rowGrid, 0);

            _bottomPill = new Border
            {
                Width = 0,
                Height = 2.5,
                Opacity = 0,
                CornerRadius = new CornerRadius(1.5),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2),
                IsVisible = false,
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = Layoutable.WidthProperty,
                        Duration = TimeSpan.FromMilliseconds(220),
                        Easing = new CubicEaseOut()
                    },
                    new DoubleTransition
                    {
                        Property = Visual.OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(180),
                        Easing = new CubicEaseOut()
                    }
                }
            };
            Grid.SetRow(_bottomPill, 1);

            outer.Children.Add(rowGrid);
            outer.Children.Add(_bottomPill);
            Child = outer;

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    _isHovered = hovered;
                    RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                    RefreshAppearance(false);
                },
                _ => Selected?.Invoke(this, PageKey));

            RefreshAppearance(false);
        }

        public void RefreshAppearance() => RefreshAppearance(false);

        private void RefreshAppearance(bool animateSelect)
        {
            ThemePalette p = ThemeManager.Current;
            bool showLeft = _isSelected && !_compact;
            bool showBottom = _isSelected && _compact;

            _contentRow.HorizontalAlignment = _compact
                ? HorizontalAlignment.Center
                : HorizontalAlignment.Left;

            if (showLeft)
            {
                _leftPill.IsVisible = true;
                if (animateSelect)
                {
                    _leftPill.Height = 4;
                    _leftPill.Opacity = 0.25;
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (_isSelected)
                        {
                            _leftPill.Height = 19;
                            _leftPill.Opacity = 1.0;
                        }
                    });
                }
                else
                {
                    _leftPill.Height = 19;
                    _leftPill.Opacity = 1.0;
                }
            }
            else
            {
                _leftPill.Height = 0;
                _leftPill.Opacity = 0;
                _leftPill.IsVisible = false;
            }

            if (showBottom)
            {
                _bottomPill.IsVisible = true;
                double targetW = 18;
                if (animateSelect)
                {
                    _bottomPill.Width = 4;
                    _bottomPill.Opacity = 0.25;
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (_isSelected)
                        {
                            _bottomPill.Width = targetW;
                            _bottomPill.Opacity = 1.0;
                        }
                    });
                }
                else
                {
                    _bottomPill.Width = targetW;
                    _bottomPill.Opacity = 1.0;
                }
            }
            else
            {
                _bottomPill.Width = 0;
                _bottomPill.Opacity = 0;
                _bottomPill.IsVisible = false;
            }

            if (_isSelected)
            {
                Background = p.AccentBrush;
                BorderBrush = p.AccentBrush;
                _iconTile.Background = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));
                _iconTile.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
                _icon.Foreground = Brushes.White;
                _label.Foreground = Brushes.White;
                _label.FontWeight = FontWeight.SemiBold;
            }
            else if (_isHovered)
            {
                Background = p.SurfaceAltBrush;
                BorderBrush = p.BorderBrush;
                _iconTile.Background = p.SurfaceHoverBrush;
                _iconTile.BorderBrush = p.BorderBrush;
                _icon.Foreground = p.TextPrimaryBrush;
                _label.Foreground = p.TextPrimaryBrush;
                _label.FontWeight = FontWeight.Normal;
            }
            else
            {
                Background = Brushes.Transparent;
                BorderBrush = Brushes.Transparent;
                _iconTile.Background = p.SurfaceAltBrush;
                _iconTile.BorderBrush = p.BorderBrush;
                _icon.Foreground = p.TextMutedBrush;
                _label.Foreground = p.TextMutedBrush;
                _label.FontWeight = FontWeight.Normal;
            }
        }
    }

    public enum WindowGlyphKind { Minimize, Maximize, Restore, Close }

    /// <summary>
    /// Typed/drawn window glyph: strokes drawn line-to-line. The X is two
    /// lines that type themselves in — first stroke, then the crossing
    /// stroke — on hover/press. No circle, no badge, clear at rest.
    /// Minus draws left-to-right; maximize/restore draw their square(s).
    /// </summary>
    public sealed class WindowGlyphIcon : Control
    {
        private readonly DispatcherTimer _timer;
        private double _progress = 1.0;
        private double _from = 1.0;
        private double _to = 1.0;
        private DateTime _started;

        public WindowGlyphKind Kind { get; set; }
        public IBrush Stroke { get; set; } = Brushes.White;
        public double StrokeThickness { get; set; } = 1.7;

        public WindowGlyphIcon(WindowGlyphKind kind, double size = 14)
        {
            Kind = kind;
            Width = size;
            Height = size;
            IsHitTestVisible = false;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _timer.Tick += (_, _) =>
            {
                double t = Math.Min(1.0, (DateTime.UtcNow - _started).TotalMilliseconds / 230.0);
                double eased = 1.0 - Math.Pow(1.0 - t, 3);
                _progress = _from + ((_to - _from) * eased);
                InvalidateVisual();
                if (t >= 1.0) _timer.Stop();
            };
        }

        /// <summary>Replay the line-to-line typing animation.</summary>
        public void Animate()
        {
            _from = 0.0;
            _to = 1.0;
            _progress = 0.0;
            _started = DateTime.UtcNow;
            InvalidateVisual();
            _timer.Stop();
            _timer.Start();
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            double w = Bounds.Width, h = Bounds.Height;
            if (w <= 0 || h <= 0) return;
            var pen = new Pen(Stroke, StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            double m = StrokeThickness; // inset so round caps are not clipped

            // Each glyph = ordered strokes; progress walks stroke to stroke.
            (Point A, Point B)[] strokes = Kind switch
            {
                WindowGlyphKind.Minimize => new[]
                {
                    (new Point(m, h / 2), new Point(w - m, h / 2))
                },
                WindowGlyphKind.Maximize => Square(m, m, w - m, h - m),
                WindowGlyphKind.Restore => RestoreStrokes(m, w, h),
                _ => new[] // Close: typed X, line then crossing line
                {
                    (new Point(m, m), new Point(w - m, h - m)),
                    (new Point(w - m, m), new Point(m, h - m))
                }
            };

            double total = strokes.Length;
            double pos = _progress * total;
            for (int i = 0; i < strokes.Length; i++)
            {
                double local = Math.Clamp(pos - i, 0.0, 1.0);
                if (local <= 0) continue;
                Point a = strokes[i].A, b = strokes[i].B;
                var end = new Point(a.X + ((b.X - a.X) * local), a.Y + ((b.Y - a.Y) * local));
                context.DrawLine(pen, a, end);
            }
        }

        private static (Point, Point)[] Square(double x1, double y1, double x2, double y2) => new[]
        {
            (new Point(x1, y1), new Point(x2, y1)),
            (new Point(x2, y1), new Point(x2, y2)),
            (new Point(x2, y2), new Point(x1, y2)),
            (new Point(x1, y2), new Point(x1, y1))
        };

        private static (Point, Point)[] RestoreStrokes(double m, double w, double h)
        {
            double o = (w - (2 * m)) * 0.28;
            var back = Square(m + o, m, w - m, h - m - o);
            var front = Square(m, m + o, w - m - o, h - m);
            var all = new (Point, Point)[back.Length + front.Length];
            back.CopyTo(all, 0);
            front.CopyTo(all, back.Length);
            return all;
        }
    }

    /// <summary>
    /// The one close (X) button used everywhere: a typed two-line X that
    /// animates line-to-line on hover/press, NO circle behind it, red
    /// rectangular hover like Windows, clear at rest dark + light.
    /// </summary>
    public sealed class CloseButton : Border
    {
        private readonly WindowGlyphIcon _glyph;
        private bool _isHovered;
        private bool _isFocused;

        public event EventHandler? Clicked;

        public CloseButton(double size = 32)
        {
            Width = size;
            Height = size;
            Focusable = true;
            CornerRadius = new CornerRadius(7);
            BorderThickness = new Thickness(1);
            Background = Brushes.Transparent;
            Cursor = new Cursor(StandardCursorType.Hand);
            Transitions = new Transitions
            {
                new BrushTransition
                {
                    Property = Border.BackgroundProperty,
                    Duration = TimeSpan.FromMilliseconds(120),
                    Easing = new CubicEaseOut()
                },
                new BrushTransition
                {
                    Property = Border.BorderBrushProperty,
                    Duration = TimeSpan.FromMilliseconds(120),
                    Easing = new CubicEaseOut()
                }
            };
            _glyph = new WindowGlyphIcon(WindowGlyphKind.Close, 13)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Child = _glyph;
            ToolTip.SetTip(this, "Close");

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    if (hovered && !_isHovered) _glyph.Animate();
                    if (pressed) _glyph.Animate();
                    _isHovered = hovered;
                    RefreshColors();
                },
                _ => Clicked?.Invoke(this, EventArgs.Empty));
            GotFocus += (_, _) => { _isFocused = true; _glyph.Animate(); RefreshColors(); };
            LostFocus += (_, _) => { _isFocused = false; RefreshColors(); };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    Clicked?.Invoke(this, EventArgs.Empty);
                }
            };
            RefreshColors();
        }

        public void RefreshColors()
        {
            ThemePalette p = ThemeManager.Current;
            // X only: no circle, no box/badge/background plate — just the
            // two lines. Hover/focus recolors the lines themselves.
            Background = Brushes.Transparent;
            BorderBrush = Brushes.Transparent;
            _glyph.Stroke = _isHovered
                ? new SolidColorBrush(Color.FromRgb(232, 72, 55))
                : _isFocused ? p.AccentBrush : p.TextSecondaryBrush;
            _glyph.StrokeThickness = _isHovered ? 2.1 : 1.7;
            _glyph.InvalidateVisual();
        }
    }

    /// <summary>
    /// One window control (− minimize / □ maximize-restore / × close):
    /// proper Windows-size hit area, flush rectangular hover, close red,
    /// glyph strokes animate line-to-line on hover. No circle anywhere.
    /// </summary>
    public sealed class WindowControlButton : Border
    {
        private readonly WindowGlyphIcon _glyph;
        private bool _isHovered;
        private bool _isFocused;

        public WindowGlyphKind Kind { get; private set; }
        public event EventHandler? Clicked;

        public WindowControlButton(WindowGlyphKind kind)
        {
            Kind = kind;
            Width = 46;
            Height = 40;
            Focusable = true;
            CornerRadius = new CornerRadius(0);
            BorderThickness = new Thickness(0);
            Background = Brushes.Transparent;
            Cursor = new Cursor(StandardCursorType.Hand);
            Transitions = new Transitions
            {
                new BrushTransition
                {
                    Property = Border.BackgroundProperty,
                    Duration = TimeSpan.FromMilliseconds(110),
                    Easing = new CubicEaseOut()
                }
            };
            _glyph = new WindowGlyphIcon(kind, kind == WindowGlyphKind.Minimize ? 13 : 12)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Child = _glyph;
            ToolTip.SetTip(this, kind switch
            {
                WindowGlyphKind.Minimize => "Minimize",
                WindowGlyphKind.Maximize => "Maximize",
                WindowGlyphKind.Restore => "Restore",
                _ => "Close"
            });

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    if (hovered && !_isHovered) _glyph.Animate();
                    if (pressed) _glyph.Animate();
                    _isHovered = hovered;
                    RefreshColors();
                },
                _ => Clicked?.Invoke(this, EventArgs.Empty));
            GotFocus += (_, _) => { _isFocused = true; RefreshColors(); };
            LostFocus += (_, _) => { _isFocused = false; RefreshColors(); };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    Clicked?.Invoke(this, EventArgs.Empty);
                }
            };
            RefreshColors();
        }

        /// <summary>Proof screenshots only: red hover + X line animation.</summary>
        public void SimulateHoverForProof()
        {
            _isHovered = true;
            _glyph.Animate();
            RefreshColors();
        }

        public void SetKind(WindowGlyphKind kind)
        {
            Kind = kind;
            _glyph.Kind = kind;
            ToolTip.SetTip(this, kind == WindowGlyphKind.Restore ? "Restore" : "Maximize");
            _glyph.InvalidateVisual();
        }

        public void RefreshColors()
        {
            ThemePalette p = ThemeManager.Current;
            if (_isHovered && Kind == WindowGlyphKind.Close)
            {
                Background = new SolidColorBrush(Color.FromRgb(196, 43, 28));
                _glyph.Stroke = Brushes.White;
            }
            else if (_isHovered || _isFocused)
            {
                Background = p.SurfaceHoverBrush;
                _glyph.Stroke = p.TextPrimaryBrush;
            }
            else
            {
                Background = Brushes.Transparent;
                _glyph.Stroke = p.TextSecondaryBrush;
            }
            _glyph.InvalidateVisual();
        }
    }

    /// <summary>
    /// Small circular icon button (Settings gear, Info) for the header.
    /// Optional badge dot (e.g. update available).
    /// </summary>
    public sealed class CircleIconButton : Border
    {
        private readonly PathIcon _icon;
        private readonly Border _badge;
        private bool _isHovered;
        private bool _isPressed;
        private bool _isFocused;
        private readonly bool _rotateIconOnHover;

        public event EventHandler? Clicked;

        public bool ShowBadge
        {
            get => _badge.IsVisible;
            set => _badge.IsVisible = value;
        }

        public CircleIconButton(string iconSvg, string tooltip, double size = 36, bool rotateIconOnHover = false)
        {
            _rotateIconOnHover = rotateIconOnHover;
            Width = size;
            Height = size;
            Focusable = true;
            CornerRadius = new CornerRadius(size / 2);
            BorderThickness = new Thickness(1);
            Cursor = new Cursor(StandardCursorType.Hand);
            RenderTransformOrigin = RelativePoint.Center;
            RenderTransform = UiAnim.Identity;
            Transitions = UiAnim.CreateControlTransitions();
            ToolTip.SetTip(this, tooltip);

            _icon = SvgIcons.Create(iconSvg, 18, Brushes.White);
            _icon.HorizontalAlignment = HorizontalAlignment.Center;
            _icon.VerticalAlignment = VerticalAlignment.Center;
            _icon.RenderTransformOrigin = RelativePoint.Center;
            _icon.RenderTransform = TransformOperations.Parse("rotate(0deg)");
            _icon.Transitions = new Transitions
            {
                new TransformOperationsTransition
                {
                    Property = Visual.RenderTransformProperty,
                    Duration = TimeSpan.FromMilliseconds(320),
                    Easing = new CubicEaseOut()
                }
            };

            _badge = new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(4.5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 1, 0),
                IsVisible = false
            };

            var host = new Grid();
            host.Children.Add(_icon);
            host.Children.Add(_badge);
            Child = host;

            UiSafeClick.Attach(
                this,
                (hovered, pressed) =>
                {
                    _isHovered = hovered;
                    _isPressed = pressed;
                    RenderTransform = pressed ? UiAnim.Pressed : (hovered ? UiAnim.Hover : UiAnim.Identity);
                    if (_rotateIconOnHover)
                    {
                        // Settings gear turns gently on hover (gear only).
                        _icon.RenderTransform = TransformOperations.Parse(hovered ? "rotate(45deg)" : "rotate(0deg)");
                    }
                    RefreshColors();
                },
                _ => Clicked?.Invoke(this, EventArgs.Empty));
            GotFocus += (_, _) => { _isFocused = true; RefreshColors(); };
            LostFocus += (_, _) => { _isFocused = false; RefreshColors(); };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    Clicked?.Invoke(this, EventArgs.Empty);
                }
            };
            RefreshColors();
        }

        public void RefreshColors()
        {
            ThemePalette p = ThemeManager.Current;
            Background = _isHovered ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
            BorderBrush = _isFocused ? p.AccentBrush : p.BorderBrush;
            _icon.Foreground = _isHovered ? p.TextPrimaryBrush : p.TextSecondaryBrush;
            _badge.Background = p.WarningBrush;
            _badge.BorderBrush = p.BgHeaderBrush;
            _badge.BorderThickness = new Thickness(1.5);
        }
    }
}
