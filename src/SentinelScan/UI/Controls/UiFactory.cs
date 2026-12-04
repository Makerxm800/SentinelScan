using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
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

    public sealed class ActionButton : Border
    {
        private readonly string? _iconSvg;
        private readonly PathIcon? _icon;
        private readonly TextBlock? _label;
        private ActionButtonStyle _style;
        private bool _isHovered;
        private bool _isEnabledState = true;

        public event EventHandler? Clicked;

        public bool IsActionEnabled
        {
            get => _isEnabledState;
            set
            {
                _isEnabledState = value;
                Opacity = value ? 1.0 : 0.48;
                Cursor = value ? new Cursor(StandardCursorType.Hand) : new Cursor(StandardCursorType.Arrow);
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

            if (!double.IsNaN(width))
            {
                Width = width;
            }
            Height = height;
            CornerRadius = new CornerRadius(cornerRadius);
            Padding = string.IsNullOrEmpty(text) ? new Thickness(0) : new Thickness(16, 0);
            Cursor = new Cursor(StandardCursorType.Hand);

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!string.IsNullOrEmpty(_iconSvg))
            {
                _icon = SvgIcons.Create(_iconSvg, string.IsNullOrEmpty(text) ? 16 : 14, Brushes.White);
                row.Children.Add(_icon);
            }

            if (!string.IsNullOrEmpty(text))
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

            PointerEntered += (_, _) =>
            {
                _isHovered = true;
                RefreshColors();
            };
            PointerExited += (_, _) =>
            {
                _isHovered = false;
                RefreshColors();
            };
            PointerPressed += (_, e) =>
            {
                if (_isEnabledState && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    Clicked?.Invoke(this, EventArgs.Empty);
                }
            };

            RefreshColors();
        }

        public void RefreshColors()
        {
            ThemePalette p = ThemeManager.Current;
            IBrush fg;

            switch (_style)
            {
                case ActionButtonStyle.PrimaryBlue:
                    Background = _isHovered && _isEnabledState ? p.AccentHoverBrush : p.AccentBrush;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.SecondaryPurple:
                    Background = _isHovered && _isEnabledState ? p.AccentSecondaryHoverBrush : p.AccentSecondaryBrush;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.Danger:
                    Background = p.DangerBrush;
                    BorderThickness = new Thickness(0);
                    fg = Brushes.White;
                    break;

                case ActionButtonStyle.Success:
                    Background = p.SuccessBrush;
                    BorderThickness = new Thickness(0);
                    fg = new SolidColorBrush(Color.FromRgb(12, 26, 20));
                    break;

                default:
                    Background = _isHovered && _isEnabledState ? p.SurfaceHoverBrush : p.SurfaceAltBrush;
                    BorderBrush = p.BorderBrush;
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

        public StatCardWidget(string title, string value, StatStripeKind stripeKind, double width = 186)
        {
            _stripeKind = stripeKind;
            Width = width;
            Height = 96;
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            ClipToBounds = true;

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("4,*")
            };

            _stripe = new Border();
            Grid.SetColumn(_stripe, 0);

            var content = new StackPanel
            {
                Margin = new Thickness(16, 16, 14, 12),
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };

            _titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 12.5
            };

            _valueBlock = new TextBlock
            {
                Text = value,
                FontSize = 27,
                FontWeight = FontWeight.Bold
            };

            content.Children.Add(_titleBlock);
            content.Children.Add(_valueBlock);
            Grid.SetColumn(content, 1);

            grid.Children.Add(_stripe);
            grid.Children.Add(content);
            Child = grid;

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
            Width = 278;
            Height = 166;
            CornerRadius = new CornerRadius(10);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(16, 14);
            Margin = new Thickness(0, 0, 14, 14);

            long safeTotal = Math.Max(1L, totalBytes);
            double totalGb = safeTotal / (1024.0 * 1024.0 * 1024.0);
            double usedGb = Math.Max(0L, usedBytes) / (1024.0 * 1024.0 * 1024.0);
            _usedPct = (int)Math.Clamp(Math.Round((usedBytes / (double)safeTotal) * 100.0), 0, 100);

            var rootStack = new StackPanel { Spacing = 11 };

            // Top row: Disk icon + Drive Name + Subtitle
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
                FontSize = 18,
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

            // Progress bar
            _barTrack = new Border
            {
                Height = 8,
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true
            };

            double barWidth = 244.0 * (_usedPct / 100.0);
            _barFill = new Border
            {
                Height = 8,
                Width = Math.Max(6, barWidth),
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _barTrack.Child = _barFill;

            // Usage text row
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

            // Bottom buttons
            var btnGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };
            _openBtn = new ActionButton("Open", null, ActionButtonStyle.Surface, 68, 32, 6);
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

    public sealed class NavRailButton : Border
    {
        public string PageKey { get; }
        private readonly string _iconSvg;
        private readonly PathIcon _icon;
        private readonly TextBlock _label;
        private readonly Border _leftPill;
        private bool _isSelected;
        private bool _isHovered;
        private bool _compact;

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

        public NavRailButton(string pageKey, string title, string iconSvg)
        {
            PageKey = pageKey;
            _iconSvg = iconSvg;
            Height = 40;
            CornerRadius = new CornerRadius(8);
            Padding = new Thickness(12, 0);
            Cursor = new Cursor(StandardCursorType.Hand);
            ToolTip.SetTip(this, title);

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*")
            };

            _leftPill = new Border
            {
                Width = 3,
                Height = 20,
                CornerRadius = new CornerRadius(1.5),
                Background = Brushes.White,
                Margin = new Thickness(-6, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = false
            };

            var contentRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            _icon = SvgIcons.Create(_iconSvg, 16, Brushes.White);
            _label = new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };

            contentRow.Children.Add(_icon);
            contentRow.Children.Add(_label);

            Grid.SetColumn(_leftPill, 0);
            Grid.SetColumn(contentRow, 1);
            grid.Children.Add(_leftPill);
            grid.Children.Add(contentRow);

            Child = grid;

            PointerEntered += (_, _) =>
            {
                _isHovered = true;
                RefreshAppearance();
            };
            PointerExited += (_, _) =>
            {
                _isHovered = false;
                RefreshAppearance();
            };
            PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    Selected?.Invoke(this, PageKey);
                }
            };

            RefreshAppearance();
        }

        public void RefreshAppearance()
        {
            ThemePalette p = ThemeManager.Current;
            _leftPill.IsVisible = _isSelected && !_compact;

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
