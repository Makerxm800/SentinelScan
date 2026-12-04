using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public sealed class ThemeDropdownControl : Control
    {
        private bool _isHovered;
        private string _selectedTheme = "Midnight";
        private readonly ContextMenuStrip _menu;

        public event EventHandler<string>? SelectedThemeChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SelectedTheme
        {
            get => _selectedTheme;
            set
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    _selectedTheme = value;
                    Invalidate();
                }
            }
        }

        public ThemeDropdownControl()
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
            Size = new Size(148, 36);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            _menu = new ContextMenuStrip
            {
                ShowImageMargin = false
            };

            foreach (string theme in ThemeManager.ThemeNames)
            {
                string captured = theme;
                var item = new ToolStripMenuItem(captured);
                item.Click += (_, _) =>
                {
                    _selectedTheme = captured;
                    Invalidate();
                    SelectedThemeChanged?.Invoke(this, captured);
                };
                _menu.Items.Add(item);
            }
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

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
            {
                StyleMenu();
                _menu.Show(this, new Point(0, Height + 2));
            }
        }

        private void StyleMenu()
        {
            ThemePalette p = ThemeManager.Current;
            _menu.Renderer = new ThemedMenuRenderer(p);
            _menu.BackColor = p.SurfaceAlt;
            _menu.ForeColor = p.TextPrimary;
            foreach (ToolStripItem item in _menu.Items)
            {
                item.ForeColor = string.Equals(item.Text, _selectedTheme, StringComparison.OrdinalIgnoreCase)
                    ? p.Accent
                    : p.TextPrimary;
                item.Font = new Font(
                    "Segoe UI",
                    9.25f,
                    string.Equals(item.Text, _selectedTheme, StringComparison.OrdinalIgnoreCase)
                        ? FontStyle.Bold
                        : FontStyle.Regular);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (var bg = new SolidBrush(_isHovered ? p.SurfaceHover : p.SurfaceAlt))
            {
                g.FillRoundedRectangle(bg, rect, 7f);
            }
            using (var border = new Pen(p.Border, 1f))
            {
                g.DrawRoundedRectangle(border, rect, 7f);
            }

            using var textBrush = new SolidBrush(p.TextPrimary);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(_selectedTheme, Font, textBrush, new RectangleF(13f, 0f, Width - 34f, Height), sf);

            // Downward chevron arrow
            using var arrowPen = new Pen(p.TextSecondary, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            float ax = Width - 20f;
            float ay = Height * 0.45f;
            g.DrawLines(arrowPen, new[]
            {
                new PointF(ax, ay),
                new PointF(ax + 4f, ay + 4f),
                new PointF(ax + 8f, ay)
            });
        }

        private sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
        {
            private readonly ThemePalette _p;

            public ThemedMenuRenderer(ThemePalette p) : base(new ThemedColorTable(p))
            {
                _p = p;
                RoundedEdges = false;
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                var r = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
                using var b = new SolidBrush(e.Item.Selected ? _p.SurfaceHover : _p.SurfaceAlt);
                e.Graphics.FillRectangle(b, r);
            }
        }

        private sealed class ThemedColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette _p;
            public ThemedColorTable(ThemePalette p) => _p = p;
            public override Color ToolStripDropDownBackground => _p.SurfaceAlt;
            public override Color MenuBorder => _p.Border;
            public override Color MenuItemBorder => _p.SurfaceHover;
            public override Color MenuItemSelected => _p.SurfaceHover;
        }
    }
}
