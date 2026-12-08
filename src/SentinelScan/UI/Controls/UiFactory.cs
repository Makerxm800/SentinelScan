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
        private static readonly TransformOperations ScaleHover = TransformOperations.Parse("scale(1.018, 1.018)");
        private static readonly TransformOperations ScalePressed = TransformOperations.Parse("scale(0.97, 0.97)");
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
            CornerRadius = new CornerRadius(cornerRadius);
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
                _icon = SvgIcons.Create(_iconSvg, iconOnly ? 16 : 14, Brushes.White);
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
            Width = 46;
            Height = 25;
            CornerRadius = new CornerRadius(12.5);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(3);
            Cursor = new Cursor(StandardCursorType.Hand);
            VerticalAlignment = VerticalAlignment.Center;
            Transitions = UiAnim.CreateControlTransitions();

            _thumb = new Border
            {
                Width = 17,
                Height = 17,
                CornerRadius = new CornerRadius(8.5),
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

            UpdateAppearance();
        }

        public void UpdateAppearance()
        {
            ThemePalette p = ThemeManager.Current;
            _thumb.RenderTransform = TransformOperations.Parse(_isChecked ? "translateX(21px)" : "translateX(0px)");

            if (_isChecked)
            {
                Background = _isHovered ? p.AccentHoverBrush : p.AccentBrush;
                BorderBrush = p.AccentBrush;
                _thumb.Background = Brushes.White;
            }
            else
            {
                Background = _isHovered ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
                BorderBrush = p.BorderBrush;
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
            Padding = new Thickness(14, 12);
            Cursor = new Cursor(StandardCursorType.Hand);
            Transitions = UiAnim.CreateControlTransitions();

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };

            _icon = SvgIcons.Create(iconSvg, 17, Brushes.White);
            _iconBox = new Border
            {
                Width = 36,
                Height = 36,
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
            Height = 92;
            CornerRadius = new CornerRadius(10);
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
                Margin = new Thickness(16, 14, 14, 12),
                Spacing = 6,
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
                FontSize = 25,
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
            Height = 166;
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
        private readonly TextBlock _label;
        private readonly Border _leftPill;
        private readonly Border _bottomPill;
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
                Padding = value ? new Thickness(0) : new Thickness(12, 0);
                RefreshAppearance(false);
            }
        }

        public bool IsHorizontalBar
        {
            get => _isHorizontalBar;
            set
            {
                _isHorizontalBar = value;
                RefreshAppearance(false);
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
            _label = new TextBlock
            {
                Text = title,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };

            _contentRow.Children.Add(_icon);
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
            bool showLeft = _isSelected && !_compact && !_isHorizontalBar;
            bool showBottom = _isSelected && (_isHorizontalBar || _compact);

            _contentRow.HorizontalAlignment = (_compact || _isHorizontalBar)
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
                double targetW = _compact ? 18 : 26;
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
                _icon.Foreground = Brushes.White;
                _label.Foreground = Brushes.White;
                _label.FontWeight = FontWeight.SemiBold;
            }
            else if (_isHovered)
            {
                Background = p.SurfaceAltBrush;
                _icon.Foreground = p.TextPrimaryBrush;
                _label.Foreground = p.TextPrimaryBrush;
                _label.FontWeight = FontWeight.Normal;
            }
            else
            {
                Background = Brushes.Transparent;
                _icon.Foreground = p.TextMutedBrush;
                _label.Foreground = p.TextMutedBrush;
                _label.FontWeight = FontWeight.Normal;
            }
        }
    }
}
