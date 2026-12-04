using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public sealed class SidebarNavButton : Control
    {
        private bool _isHovered;
        private bool _isSelected;
        private bool _compactMode;
        private UiIcon _icon;

        public string PageKey { get; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CompactMode
        {
            get => _compactMode;
            set { _compactMode = value; Invalidate(); }
        }

        public SidebarNavButton(string pageKey, string title, UiIcon icon)
        {
            PageKey = pageKey;
            Text = title;
            _icon = icon;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            Size = new Size(192, 40);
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
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;
            var rect = new RectangleF(1f, 1f, Width - 2f, Height - 2f);

            if (_isSelected)
            {
                using var activeBrush = new SolidBrush(p.Accent);
                g.FillRoundedRectangle(activeBrush, rect, 7f);

                // Left white pill indicator inside active item (matching screenshot)
                using var indicatorBrush = new SolidBrush(Color.White);
                g.FillRoundedRectangle(indicatorBrush, new RectangleF(4f, Height * 0.24f, 3f, Height * 0.52f), 1.5f);
            }
            else if (_isHovered)
            {
                using var hoverBrush = new SolidBrush(p.SurfaceAlt);
                g.FillRoundedRectangle(hoverBrush, rect, 7f);
            }

            Color fg = _isSelected ? Color.White : (_isHovered ? p.TextPrimary : p.TextMuted);

            if (_compactMode)
            {
                var iconRect = new RectangleF((Width - 18f) * 0.5f, (Height - 18f) * 0.5f, 18f, 18f);
                IconRenderer.DrawIcon(g, _icon, iconRect, fg, 1.65f);
            }
            else
            {
                var iconRect = new RectangleF(18f, (Height - 17f) * 0.5f, 17f, 17f);
                IconRenderer.DrawIcon(g, _icon, iconRect, fg, 1.6f);

                using var drawFont = _isSelected
                    ? new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold)
                    : new Font("Segoe UI", 9.75f, FontStyle.Regular);
                using var textBrush = new SolidBrush(fg);
                using var sf = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(Text, drawFont, textBrush, new RectangleF(45f, 0f, Width - 50f, Height), sf);
            }
        }
    }
}
