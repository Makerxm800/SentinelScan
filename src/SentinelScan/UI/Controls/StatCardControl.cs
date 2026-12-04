using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public enum StatAccentKind
    {
        Blue,
        Amber,
        Red,
        Green
    }

    public sealed class StatCardControl : Control
    {
        private string _label = string.Empty;
        private string _value = "0";
        private StatAccentKind _accentKind = StatAccentKind.Blue;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string LabelText
        {
            get => _label;
            set { _label = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string ValueText
        {
            get => _value;
            set { _value = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public StatAccentKind AccentKind
        {
            get => _accentKind;
            set { _accentKind = value; Invalidate(); }
        }

        public StatCardControl(string label, string initialValue, StatAccentKind accentKind)
        {
            _label = label;
            _value = initialValue;
            _accentKind = accentKind;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Size = new Size(182, 94);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;
            var cardRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath clipPath = GraphicsExtensions.CreateRoundedRectPath(cardRect, 7f))
            {
                using (var cardBrush = new SolidBrush(p.Surface))
                {
                    g.FillPath(cardBrush, clipPath);
                }

                // Left vertical accent stripe clipped cleanly to rounded card corners
                GraphicsState savedState = g.Save();
                g.SetClip(clipPath);

                Color stripeColor = _accentKind switch
                {
                    StatAccentKind.Amber => p.Warning,
                    StatAccentKind.Red => p.Danger,
                    StatAccentKind.Green => p.Success,
                    _ => p.Accent
                };

                using (var stripeBrush = new SolidBrush(stripeColor))
                {
                    g.FillRectangle(stripeBrush, 0f, 0f, 4.5f, Height);
                }

                g.Restore(savedState);

                using var borderPen = new Pen(p.Border, 1f);
                g.DrawPath(borderPen, clipPath);
            }

            using var labelFont = new Font("Segoe UI", 9f, FontStyle.Regular);
            using var labelBrush = new SolidBrush(p.TextMuted);
            g.DrawString(_label, labelFont, labelBrush, new PointF(17f, 16f));

            using var valFont = new Font("Segoe UI", 20f, FontStyle.Bold);
            using var valBrush = new SolidBrush(p.TextPrimary);
            g.DrawString(_value, valFont, valBrush, new PointF(15f, 41f));
        }
    }
}
