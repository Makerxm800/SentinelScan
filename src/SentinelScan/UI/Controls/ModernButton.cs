using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public enum ButtonVariant
    {
        PrimaryBlue,
        SecondaryPurple,
        Surface,
        Danger,
        Success
    }

    public sealed class ModernButton : Control
    {
        private bool _isHovered;
        private bool _isPressed;
        private ButtonVariant _variant = ButtonVariant.Surface;
        private UiIcon _icon = UiIcon.None;
        private float _cornerRadius = 7f;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ButtonVariant Variant
        {
            get => _variant;
            set { _variant = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public UiIcon Icon
        {
            get => _icon;
            set { _icon = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float CornerRadius
        {
            get => _cornerRadius;
            set { _cornerRadius = value; Invalidate(); }
        }

        public ModernButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            Size = new Size(150, 40);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            _isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isPressed = false;
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            Color fill;
            Color border = Color.Empty;
            Color fg;

            switch (_variant)
            {
                case ButtonVariant.PrimaryBlue:
                    fill = _isHovered ? p.AccentHover : p.Accent;
                    fg = Color.White;
                    break;
                case ButtonVariant.SecondaryPurple:
                    fill = _isHovered ? p.AccentSecondaryHover : p.AccentSecondary;
                    fg = Color.White;
                    break;
                case ButtonVariant.Danger:
                    fill = _isHovered ? ControlPaint.Light(p.Danger, 0.12f) : p.Danger;
                    fg = Color.White;
                    break;
                case ButtonVariant.Success:
                    fill = _isHovered ? ControlPaint.Light(p.Success, 0.12f) : p.Success;
                    fg = Color.FromArgb(12, 24, 18);
                    break;
                default:
                    fill = _isHovered ? p.SurfaceHover : p.SurfaceAlt;
                    border = p.Border;
                    fg = p.TextPrimary;
                    break;
            }

            if (_isPressed && Enabled)
            {
                fill = ControlPaint.Dark(fill, 0.06f);
            }

            if (!Enabled)
            {
                fill = p.Surface;
                border = p.Border;
                fg = p.TextMuted;
            }

            using (var bgBrush = new SolidBrush(fill))
            {
                g.FillRoundedRectangle(bgBrush, rect, _cornerRadius);
            }

            if (border != Color.Empty)
            {
                using var borderPen = new Pen(border, 1f);
                g.DrawRoundedRectangle(borderPen, rect, _cornerRadius);
            }

            bool hasText = !string.IsNullOrWhiteSpace(Text);
            bool hasIcon = _icon != UiIcon.None;

            if (hasIcon && !hasText)
            {
                float iconSize = Math.Min(Width, Height) * 0.48f;
                var iconRect = new RectangleF(
                    (Width - iconSize) * 0.5f,
                    (Height - iconSize) * 0.5f,
                    iconSize,
                    iconSize);
                IconRenderer.DrawIcon(g, _icon, iconRect, fg, 1.7f);
            }
            else if (hasIcon && hasText)
            {
                SizeF textSize = g.MeasureString(Text, Font);
                float iconSize = 15f;
                float gap = 7f;
                float totalW = iconSize + gap + textSize.Width;
                float startX = (Width - totalW) * 0.5f;

                var iconRect = new RectangleF(startX, (Height - iconSize) * 0.5f, iconSize, iconSize);
                IconRenderer.DrawIcon(g, _icon, iconRect, fg, 1.6f);

                using var textBrush = new SolidBrush(fg);
                using var textFormat = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Center
                };
                var textRect = new RectangleF(startX + iconSize + gap, 0, textSize.Width + 6f, Height);
                g.DrawString(Text, Font, textBrush, textRect, textFormat);
            }
            else if (hasText)
            {
                using var textBrush = new SolidBrush(fg);
                using var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(Text, Font, textBrush, new RectangleF(0, 0, Width, Height), format);
            }
        }
    }
}
