using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public sealed class DriveCardControl : Control
    {
        public string RootPath { get; }
        private readonly string _driveTitle;
        private readonly string _driveSubtitle;
        private readonly string _usageLabel;
        private readonly int _usedPercent;

        private readonly ModernButton _openBtn;
        private readonly ModernButton _scanBtn;

        public event EventHandler<string>? ScanDriveRequested;

        public DriveCardControl(DriveInfo drive)
        {
            RootPath = drive.RootDirectory.FullName;
            _driveTitle = RootPath.TrimEnd('\\');
            _driveSubtitle = drive.DriveType switch
            {
                DriveType.Removable => "Removable disk",
                DriveType.Network => "Network drive",
                DriveType.CDRom => "Optical drive",
                _ => "Local disk"
            };

            long total = 1;
            long used = 0;
            try
            {
                if (drive.IsReady && drive.TotalSize > 0)
                {
                    total = drive.TotalSize;
                    used = total - drive.AvailableFreeSpace;
                }
            }
            catch
            {
                // Keep safe fallback values
            }

            double totalGb = total / (1024.0 * 1024.0 * 1024.0);
            double usedGb = used / (1024.0 * 1024.0 * 1024.0);
            _usedPercent = (int)Math.Clamp(Math.Round((used / (double)total) * 100.0), 0, 100);
            _usageLabel = $"{usedGb:F1} GB / {totalGb:F1} GB";

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Size = new Size(274, 162);

            _openBtn = new ModernButton
            {
                Text = "Open",
                Variant = ButtonVariant.Surface,
                CornerRadius = 6f,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Bounds = new Rectangle(16, 118, 62, 30)
            };
            _openBtn.Click += (_, _) => OpenInExplorer();

            _scanBtn = new ModernButton
            {
                Text = "Scan",
                Icon = UiIcon.PlayTriangle,
                Variant = ButtonVariant.PrimaryBlue,
                CornerRadius = 6f,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                Bounds = new Rectangle(166, 118, 92, 30)
            };
            _scanBtn.Click += (_, _) => ScanDriveRequested?.Invoke(this, RootPath);

            Controls.Add(_openBtn);
            Controls.Add(_scanBtn);
        }

        private void OpenInExplorer()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = RootPath,
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore shell open error
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ThemePalette p = ThemeManager.Current;
            var cardRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (var bgBrush = new SolidBrush(p.Surface))
            {
                g.FillRoundedRectangle(bgBrush, cardRect, 8f);
            }
            using (var borderPen = new Pen(p.Border, 1f))
            {
                g.DrawRoundedRectangle(borderPen, cardRect, 8f);
            }

            // Floppy/Disk icon
            IconRenderer.DrawIcon(g, UiIcon.FloppyDisk, new RectangleF(16f, 22f, 24f, 24f), p.TextSecondary, 1.6f);

            using var titleFont = new Font("Segoe UI", 13.5f, FontStyle.Bold);
            using var titleBrush = new SolidBrush(p.TextPrimary);
            g.DrawString(_driveTitle, titleFont, titleBrush, new PointF(52f, 14f));

            using var subFont = new Font("Segoe UI", 8.75f, FontStyle.Regular);
            using var mutedBrush = new SolidBrush(p.TextMuted);
            g.DrawString(_driveSubtitle, subFont, mutedBrush, new PointF(53f, 38f));

            // Usage progress bar
            var barTrack = new RectangleF(16f, 72f, Width - 32f, 8f);
            using (var trackBrush = new SolidBrush(p.SurfaceAlt))
            {
                g.FillRoundedRectangle(trackBrush, barTrack, 4f);
            }

            float fillWidth = Math.Max(6f, barTrack.Width * (_usedPercent / 100f));
            var barFill = new RectangleF(16f, 72f, Math.Min(barTrack.Width, fillWidth), 8f);
            Color fillColor = _usedPercent >= 90 ? p.Danger : p.Accent;
            using (var fillBrush = new SolidBrush(fillColor))
            {
                g.FillRoundedRectangle(fillBrush, barFill, 4f);
            }

            // Capacity & percentage labels
            g.DrawString(_usageLabel, subFont, mutedBrush, new PointF(14f, 89f));

            using var pctFont = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold);
            using var pctBrush = new SolidBrush(p.TextSecondary);
            using var rightAlign = new StringFormat { Alignment = StringAlignment.Far };
            g.DrawString($"{_usedPercent}%", pctFont, pctBrush, new RectangleF(16f, 89f, Width - 32f, 18f), rightAlign);
        }
    }
}
