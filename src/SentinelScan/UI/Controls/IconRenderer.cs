using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SentinelScan.UI.Controls
{
    public enum UiIcon
    {
        None = 0,
        AppShield,
        Dashboard,
        Scan,
        Realtime,
        Processes,
        Quarantine,
        Shredder,
        Startup,
        Firewall,
        History,
        Definitions,
        About,
        Lightning,
        Microscope,
        Folder,
        FloppyDisk,
        PlayTriangle,
        Tools,
        Hamburger,
        Gear,
        UpdateArrows
    }

    public static class IconRenderer
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon CreateAppWindowIcon(Color badgeColor)
        {
            using var bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using var badgeBrush = new SolidBrush(badgeColor);
                g.FillRoundedRectangle(badgeBrush, new RectangleF(1, 1, 30, 30), 7f);
                DrawIcon(g, UiIcon.AppShield, new RectangleF(7, 6, 18, 20), Color.White, 1.8f);
            }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using Icon temp = Icon.FromHandle(hIcon);
                return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        public static void DrawIcon(Graphics g, UiIcon icon, RectangleF bounds, Color color, float strokeWidth = 1.6f)
        {
            if (icon == UiIcon.None || bounds.Width <= 2 || bounds.Height <= 2)
            {
                return;
            }

            SmoothingMode prevSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var pen = new Pen(color, strokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            float x = bounds.X;
            float y = bounds.Y;
            float w = bounds.Width;
            float h = bounds.Height;
            float cx = x + w * 0.5f;
            float cy = y + h * 0.5f;

            switch (icon)
            {
                case UiIcon.AppShield:
                {
                    using var path = CreateShieldPath(x + w * 0.1f, y + h * 0.06f, w * 0.8f, h * 0.88f);
                    g.FillPath(brush, path);
                    break;
                }

                case UiIcon.Dashboard:
                {
                    // Roof + house body + door
                    PointF[] roof =
                    {
                        new PointF(x + w * 0.10f, y + h * 0.48f),
                        new PointF(cx, y + h * 0.12f),
                        new PointF(x + w * 0.90f, y + h * 0.48f)
                    };
                    g.DrawLines(pen, roof);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + w * 0.22f, y + h * 0.44f),
                        new PointF(x + w * 0.22f, y + h * 0.86f),
                        new PointF(x + w * 0.78f, y + h * 0.86f),
                        new PointF(x + w * 0.78f, y + h * 0.44f)
                    });
                    g.DrawRectangle(pen, x + w * 0.41f, y + h * 0.58f, w * 0.18f, h * 0.28f);
                    break;
                }

                case UiIcon.Scan:
                {
                    float r = Math.Min(w, h) * 0.32f;
                    float ox = x + w * 0.42f - r;
                    float oy = y + h * 0.42f - r;
                    g.DrawEllipse(pen, ox, oy, r * 2f, r * 2f);
                    g.DrawLine(pen, x + w * 0.63f, y + h * 0.63f, x + w * 0.88f, y + h * 0.88f);
                    break;
                }

                case UiIcon.Realtime:
                {
                    // Radar dish + signal arcs
                    g.DrawArc(pen, x + w * 0.14f, y + h * 0.34f, w * 0.50f, h * 0.50f, 90, 180);
                    g.DrawLine(pen, x + w * 0.25f, y + h * 0.88f, x + w * 0.52f, y + h * 0.88f);
                    g.DrawLine(pen, x + w * 0.38f, y + h * 0.72f, x + w * 0.38f, y + h * 0.88f);
                    g.DrawArc(pen, x + w * 0.38f, y + h * 0.18f, w * 0.44f, h * 0.44f, -75, 95);
                    g.DrawArc(pen, x + w * 0.50f, y + h * 0.08f, w * 0.42f, h * 0.42f, -75, 95);
                    break;
                }

                case UiIcon.Processes:
                {
                    DrawGear(g, pen, x + w * 0.40f, y + h * 0.42f, Math.Min(w, h) * 0.26f, 6);
                    DrawGear(g, pen, x + w * 0.72f, y + h * 0.70f, Math.Min(w, h) * 0.17f, 6);
                    break;
                }

                case UiIcon.Quarantine:
                {
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.20f, y + h * 0.45f, w * 0.60f, h * 0.44f), 2.5f);
                    g.DrawArc(pen, x + w * 0.30f, y + h * 0.14f, w * 0.40f, h * 0.48f, 180, 180);
                    g.FillEllipse(brush, cx - 1.5f, y + h * 0.61f, 3f, 3f);
                    break;
                }

                case UiIcon.Shredder:
                {
                    g.DrawLine(pen, x + w * 0.16f, y + h * 0.24f, x + w * 0.84f, y + h * 0.24f);
                    g.DrawLine(pen, x + w * 0.36f, y + h * 0.14f, x + w * 0.64f, y + h * 0.14f);
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.24f, y + h * 0.24f, w * 0.52f, h * 0.62f), 2f);
                    g.DrawLine(pen, x + w * 0.39f, y + h * 0.38f, x + w * 0.39f, y + h * 0.72f);
                    g.DrawLine(pen, cx, y + h * 0.38f, cx, y + h * 0.72f);
                    g.DrawLine(pen, x + w * 0.61f, y + h * 0.38f, x + w * 0.61f, y + h * 0.72f);
                    break;
                }

                case UiIcon.Startup:
                case UiIcon.Lightning:
                {
                    PointF[] bolt =
                    {
                        new PointF(x + w * 0.56f, y + h * 0.08f),
                        new PointF(x + w * 0.24f, y + h * 0.54f),
                        new PointF(x + w * 0.48f, y + h * 0.54f),
                        new PointF(x + w * 0.42f, y + h * 0.92f),
                        new PointF(x + w * 0.76f, y + h * 0.44f),
                        new PointF(x + w * 0.52f, y + h * 0.44f)
                    };
                    g.FillPolygon(brush, bolt);
                    break;
                }

                case UiIcon.Firewall:
                {
                    using var shield = CreateShieldPath(x + w * 0.16f, y + h * 0.10f, w * 0.68f, h * 0.80f);
                    g.DrawPath(pen, shield);
                    g.DrawLine(pen, cx, y + h * 0.12f, cx, y + h * 0.86f);
                    break;
                }

                case UiIcon.History:
                {
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f), 2.5f);
                    g.DrawLine(pen, x + w * 0.33f, y + h * 0.70f, x + w * 0.33f, y + h * 0.48f);
                    g.DrawLine(pen, cx, y + h * 0.70f, cx, y + h * 0.32f);
                    g.DrawLine(pen, x + w * 0.67f, y + h * 0.70f, x + w * 0.67f, y + h * 0.54f);
                    break;
                }

                case UiIcon.Definitions:
                {
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.14f, y + h * 0.20f, w * 0.36f, h * 0.62f), 1.5f);
                    g.DrawRoundedRectangle(pen, new RectangleF(cx, y + h * 0.20f, w * 0.36f, h * 0.62f), 1.5f);
                    break;
                }

                case UiIcon.About:
                {
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.16f, y + h * 0.16f, w * 0.68f, h * 0.68f), 3f);
                    g.FillEllipse(brush, cx - 1.4f, y + h * 0.30f, 2.8f, 2.8f);
                    g.DrawLine(pen, cx, y + h * 0.46f, cx, y + h * 0.70f);
                    break;
                }

                case UiIcon.Microscope:
                {
                    g.DrawLine(pen, x + w * 0.58f, y + h * 0.16f, x + w * 0.38f, y + h * 0.48f);
                    g.DrawArc(pen, x + w * 0.32f, y + h * 0.30f, w * 0.44f, h * 0.46f, -40, 180);
                    g.DrawLine(pen, x + w * 0.20f, y + h * 0.84f, x + w * 0.80f, y + h * 0.84f);
                    g.DrawLine(pen, x + w * 0.28f, y + h * 0.62f, x + w * 0.54f, y + h * 0.62f);
                    break;
                }

                case UiIcon.Folder:
                {
                    PointF[] folder =
                    {
                        new PointF(x + w * 0.12f, y + h * 0.26f),
                        new PointF(x + w * 0.38f, y + h * 0.26f),
                        new PointF(x + w * 0.46f, y + h * 0.36f),
                        new PointF(x + w * 0.88f, y + h * 0.36f),
                        new PointF(x + w * 0.88f, y + h * 0.80f),
                        new PointF(x + w * 0.12f, y + h * 0.80f)
                    };
                    g.DrawPolygon(pen, folder);
                    break;
                }

                case UiIcon.FloppyDisk:
                {
                    g.DrawRoundedRectangle(pen, new RectangleF(x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f), 3f);
                    g.DrawRectangle(pen, x + w * 0.30f, y + h * 0.14f, w * 0.36f, h * 0.26f);
                    g.DrawRectangle(pen, x + w * 0.26f, y + h * 0.54f, w * 0.48f, h * 0.32f);
                    break;
                }

                case UiIcon.PlayTriangle:
                {
                    PointF[] tri =
                    {
                        new PointF(x + w * 0.24f, y + h * 0.18f),
                        new PointF(x + w * 0.82f, cy),
                        new PointF(x + w * 0.24f, y + h * 0.82f)
                    };
                    g.FillPolygon(brush, tri);
                    break;
                }

                case UiIcon.Tools:
                {
                    g.DrawLine(pen, x + w * 0.20f, y + h * 0.80f, x + w * 0.76f, y + h * 0.24f);
                    g.DrawArc(pen, x + w * 0.58f, y + h * 0.12f, w * 0.28f, h * 0.28f, 30, 270);
                    g.DrawLine(pen, x + w * 0.22f, y + h * 0.22f, x + w * 0.78f, y + h * 0.78f);
                    break;
                }

                case UiIcon.Hamburger:
                {
                    using var thickPen = new Pen(color, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(thickPen, x + w * 0.20f, y + h * 0.28f, x + w * 0.80f, y + h * 0.28f);
                    g.DrawLine(thickPen, x + w * 0.20f, cy, x + w * 0.80f, cy);
                    g.DrawLine(thickPen, x + w * 0.20f, y + h * 0.72f, x + w * 0.80f, y + h * 0.72f);
                    break;
                }

                case UiIcon.Gear:
                {
                    DrawGear(g, pen, cx, cy, Math.Min(w, h) * 0.34f, 8);
                    break;
                }

                case UiIcon.UpdateArrows:
                {
                    float r = Math.Min(w, h) * 0.34f;
                    var arcRect = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
                    g.DrawArc(pen, arcRect, -150f, 130f);
                    g.DrawArc(pen, arcRect, 30f, 130f);

                    // Top-right arrowhead
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx + r * 0.62f, y + h * 0.14f),
                        new PointF(cx + r * 0.96f, y + h * 0.34f),
                        new PointF(cx + r * 0.50f, y + h * 0.40f)
                    });

                    // Bottom-left arrowhead
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - r * 0.62f, y + h * 0.86f),
                        new PointF(cx - r * 0.96f, y + h * 0.66f),
                        new PointF(cx - r * 0.50f, y + h * 0.60f)
                    });
                    break;
                }
            }

            g.SmoothingMode = prevSmooth;
        }

        private static GraphicsPath CreateShieldPath(float x, float y, float w, float h)
        {
            var path = new GraphicsPath();
            float cx = x + w * 0.5f;
            path.AddLine(cx, y, x + w, y + h * 0.18f);
            path.AddBezier(
                x + w, y + h * 0.18f,
                x + w, y + h * 0.64f,
                cx + w * 0.22f, y + h * 0.86f,
                cx, y + h);
            path.AddBezier(
                cx, y + h,
                cx - w * 0.22f, y + h * 0.86f,
                x, y + h * 0.64f,
                x, y + h * 0.18f);
            path.CloseFigure();
            return path;
        }

        private static void DrawGear(Graphics g, Pen pen, float cx, float cy, float radius, int teeth)
        {
            float innerR = radius * 0.45f;
            float midR = radius * 0.76f;
            g.DrawEllipse(pen, cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
            g.DrawEllipse(pen, cx - midR, cy - midR, midR * 2f, midR * 2f);

            for (int i = 0; i < teeth; i++)
            {
                double angle = (Math.PI * 2.0 * i) / teeth;
                float sx = cx + (float)(Math.Cos(angle) * midR);
                float sy = cy + (float)(Math.Sin(angle) * midR);
                float ex = cx + (float)(Math.Cos(angle) * radius);
                float ey = cy + (float)(Math.Sin(angle) * radius);
                g.DrawLine(pen, sx, sy, ex, ey);
            }
        }
    }
}
