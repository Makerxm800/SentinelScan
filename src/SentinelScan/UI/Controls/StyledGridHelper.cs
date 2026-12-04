using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public static class StyledGridHelper
    {
        public static DataGridView CreateThemedGrid()
        {
            var grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = ThemeManager.Current.Surface,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeight = 36,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                EnableHeadersVisualStyles = false,
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };

            grid.RowTemplate.Height = 34;

            // Enable double buffering on DataGridView for smooth flicker-free scrolling
            PropertyInfo? prop = typeof(DataGridView).GetProperty(
                "DoubleBuffered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            prop?.SetValue(grid, true, null);

            ApplyTheme(grid, ThemeManager.Current);
            return grid;
        }

        public static void ApplyTheme(DataGridView grid, ThemePalette p)
        {
            grid.BackgroundColor = p.Surface;
            grid.GridColor = p.Border;

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.SurfaceAlt,
                ForeColor = p.TextMuted,
                SelectionBackColor = p.SurfaceAlt,
                SelectionForeColor = p.TextMuted,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                Padding = new Padding(8, 0, 8, 0),
                Alignment = DataGridViewContentAlignment.MiddleLeft
            };

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.Surface,
                ForeColor = p.TextPrimary,
                SelectionBackColor = p.IsLight
                    ? Color.FromArgb(215, 228, 255)
                    : Color.FromArgb(34, 52, 92),
                SelectionForeColor = p.TextPrimary,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Padding = new Padding(8, 0, 8, 0)
            };

            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = p.IsLight
                    ? Color.FromArgb(248, 250, 254)
                    : Color.FromArgb(22, 27, 40),
                ForeColor = p.TextPrimary,
                SelectionBackColor = p.IsLight
                    ? Color.FromArgb(215, 228, 255)
                    : Color.FromArgb(34, 52, 92),
                SelectionForeColor = p.TextPrimary,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Padding = new Padding(8, 0, 8, 0)
            };
        }
    }
}
