using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SentinelScan.Themes;

namespace SentinelScan.UI.Controls
{
    public sealed class TableColumnSpec
    {
        public string Header { get; }
        public GridLength Width { get; }

        public TableColumnSpec(string header, GridLength width)
        {
            Header = header;
            Width = width;
        }
    }

    public sealed class ModernTableWidget : Border
    {
        private readonly TableColumnSpec[] _columns;
        private readonly Border _headerBorder;
        private readonly List<TextBlock> _headerLabels = new List<TextBlock>();
        private readonly StackPanel _rowsPanel;
        private readonly TextBlock _emptyPlaceholder;
        private readonly List<RowEntry> _rows = new List<RowEntry>();
        private RowEntry? _selectedRow;

        public object? SelectedTag => _selectedRow?.Tag;

        public ModernTableWidget(params TableColumnSpec[] columns)
        {
            _columns = columns;
            CornerRadius = new CornerRadius(10);
            BorderThickness = new Thickness(1);
            ClipToBounds = true;

            var outerGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("38,*")
            };

            var headerGrid = BuildRowGrid();
            headerGrid.Margin = new Thickness(14, 0);

            for (int i = 0; i < _columns.Length; i++)
            {
                var lbl = new TextBlock
                {
                    Text = _columns[i].Header,
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Grid.SetColumn(lbl, i);
                headerGrid.Children.Add(lbl);
                _headerLabels.Add(lbl);
            }

            _headerBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = headerGrid
            };
            Grid.SetRow(_headerBorder, 0);

            _rowsPanel = new StackPanel();
            _emptyPlaceholder = new TextBlock
            {
                Text = "No items to display.",
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 36)
            };

            var bodyHost = new Grid();
            var scroller = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _rowsPanel
            };
            bodyHost.Children.Add(_emptyPlaceholder);
            bodyHost.Children.Add(scroller);
            Grid.SetRow(bodyHost, 1);

            outerGrid.Children.Add(_headerBorder);
            outerGrid.Children.Add(bodyHost);
            Child = outerGrid;

            ApplyTheme(ThemeManager.Current);
        }

        private Grid BuildRowGrid()
        {
            var g = new Grid();
            foreach (TableColumnSpec col in _columns)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition(col.Width));
            }
            return g;
        }

        public void ClearRows()
        {
            _rows.Clear();
            _rowsPanel.Children.Clear();
            _selectedRow = null;
            _emptyPlaceholder.IsVisible = true;
        }

        public void AddRow(object? tag, string[] cells, Color? firstCellBadgeColor = null, bool insertAtTop = false)
        {
            _emptyPlaceholder.IsVisible = false;
            ThemePalette p = ThemeManager.Current;

            var rowGrid = BuildRowGrid();
            rowGrid.Margin = new Thickness(14, 0);

            var cellBlocks = new List<TextBlock>();
            for (int i = 0; i < Math.Min(cells.Length, _columns.Length); i++)
            {
                if (i == 0 && firstCellBadgeColor.HasValue)
                {
                    Color c = firstCellBadgeColor.Value;
                    var pillText = new TextBlock
                    {
                        Text = cells[i],
                        FontSize = 11,
                        FontWeight = FontWeight.Bold,
                        Foreground = new SolidColorBrush(c),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    var pill = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(36, c.R, c.G, c.B)),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(8, 3),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = pillText
                    };
                    Grid.SetColumn(pill, i);
                    rowGrid.Children.Add(pill);
                }
                else
                {
                    var tb = new TextBlock
                    {
                        Text = cells[i],
                        FontSize = 12.5,
                        Foreground = i == 0 ? p.TextPrimaryBrush : p.TextSecondaryBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 0, 10, 0)
                    };
                    ToolTip.SetTip(tb, cells[i]);
                    Grid.SetColumn(tb, i);
                    rowGrid.Children.Add(tb);
                    cellBlocks.Add(tb);
                }
            }

            var rowBorder = new Border
            {
                MinHeight = 36,
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = p.BorderBrush,
                Background = Brushes.Transparent,
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = rowGrid
            };

            var entry = new RowEntry(rowBorder, tag, cellBlocks);

            rowBorder.PointerEntered += (_, _) =>
            {
                entry.IsHovered = true;
                RefreshRowBackground(entry);
            };
            rowBorder.PointerExited += (_, _) =>
            {
                entry.IsHovered = false;
                RefreshRowBackground(entry);
            };
            rowBorder.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(rowBorder).Properties.IsLeftButtonPressed)
                {
                    SelectRow(entry);
                }
            };

            if (insertAtTop)
            {
                _rows.Insert(0, entry);
                _rowsPanel.Children.Insert(0, rowBorder);
            }
            else
            {
                _rows.Add(entry);
                _rowsPanel.Children.Add(rowBorder);
            }
        }

        private void SelectRow(RowEntry entry)
        {
            RowEntry? previous = _selectedRow;
            _selectedRow = entry;
            if (previous != null)
            {
                RefreshRowBackground(previous);
            }
            RefreshRowBackground(entry);
        }

        private void RefreshRowBackground(RowEntry entry)
        {
            ThemePalette p = ThemeManager.Current;
            if (ReferenceEquals(entry, _selectedRow))
            {
                entry.Border.Background = new SolidColorBrush(Color.FromArgb(48, p.Accent.R, p.Accent.G, p.Accent.B));
            }
            else if (entry.IsHovered)
            {
                entry.Border.Background = p.SurfaceAltBrush;
            }
            else
            {
                entry.Border.Background = Brushes.Transparent;
            }
        }

        public void ApplyTheme(ThemePalette p)
        {
            Background = p.SurfaceBrush;
            BorderBrush = p.BorderBrush;
            _headerBorder.Background = p.SurfaceAltBrush;
            _headerBorder.BorderBrush = p.BorderBrush;
            _emptyPlaceholder.Foreground = p.TextMutedBrush;

            foreach (TextBlock h in _headerLabels)
            {
                h.Foreground = p.TextMutedBrush;
            }

            foreach (RowEntry r in _rows)
            {
                r.Border.BorderBrush = p.BorderBrush;
                for (int i = 0; i < r.CellBlocks.Count; i++)
                {
                    r.CellBlocks[i].Foreground = i == 0 ? p.TextPrimaryBrush : p.TextSecondaryBrush;
                }
                RefreshRowBackground(r);
            }
        }

        private sealed class RowEntry
        {
            public Border Border { get; }
            public object? Tag { get; }
            public List<TextBlock> CellBlocks { get; }
            public bool IsHovered { get; set; }

            public RowEntry(Border border, object? tag, List<TextBlock> cellBlocks)
            {
                Border = border;
                Tag = tag;
                CellBlocks = cellBlocks;
            }
        }
    }
}
