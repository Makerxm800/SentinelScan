using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class RealtimeView : ThemedViewBase
    {
        private readonly AppDataStore _store;
        private readonly RealtimeMonitorService _monitor;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;
        private readonly ActionButton _toggleBtn;
        private readonly TextBlock _statusBadge;

        private readonly TextBlock _foldersHeader;
        private readonly ListBox _foldersListBox;
        private readonly ActionButton _addFolderBtn;
        private readonly ActionButton _removeFolderBtn;

        private readonly TextBlock _eventsHeader;
        private readonly ModernTableWidget _eventsTable;

        public event EventHandler<string>? StatusMessageChanged;

        public RealtimeView(AppDataStore store, RealtimeMonitorService monitor)
        {
            _store = store;
            _monitor = monitor;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Real-time Folder Watcher",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Monitors configured folders (Downloads, Desktop, and custom paths) via native OS file events and scans newly written files.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var topBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 16,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            };
            _toggleBtn = new ActionButton("Enable Watcher", SvgIcons.Realtime, ActionButtonStyle.PrimaryBlue, 174, 40);
            _toggleBtn.Clicked += (_, _) => ToggleMonitor();

            _statusBadge = new TextBlock
            {
                Text = "Inactive",
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            topBar.Children.Add(_toggleBtn);
            topBar.Children.Add(_statusBadge);
            Grid.SetRow(topBar, 1);

            _foldersHeader = new TextBlock
            {
                Text = "Watched directories",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(_foldersHeader, 2);

            var foldersGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 18)
            };
            _foldersListBox = new ListBox
            {
                Height = 96,
                CornerRadius = new CornerRadius(8)
            };
            Grid.SetColumn(_foldersListBox, 0);

            var folderButtons = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(12, 0, 0, 0)
            };
            _addFolderBtn = new ActionButton("Add Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 152, 38);
            _addFolderBtn.Clicked += async (_, _) => await AddWatchedFolderAsync();

            _removeFolderBtn = new ActionButton("Remove Selected", null, ActionButtonStyle.Surface, 152, 38);
            _removeFolderBtn.Clicked += (_, _) => RemoveSelectedFolder();

            folderButtons.Children.Add(_addFolderBtn);
            folderButtons.Children.Add(_removeFolderBtn);
            Grid.SetColumn(folderButtons, 1);

            foldersGrid.Children.Add(_foldersListBox);
            foldersGrid.Children.Add(folderButtons);
            Grid.SetRow(foldersGrid, 3);

            _eventsHeader = new TextBlock
            {
                Text = "Live inspection log",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(_eventsHeader, 4);

            _eventsTable = new ModernTableWidget(
                new TableColumnSpec("Status", new GridLength(120)),
                new TableColumnSpec("Time", new GridLength(100)),
                new TableColumnSpec("Event", new GridLength(100)),
                new TableColumnSpec("File Path", new GridLength(2.4, GridUnitType.Star)),
                new TableColumnSpec("Detail", new GridLength(1.5, GridUnitType.Star)));
            Grid.SetRow(_eventsTable, 5);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(topBar);
            rootGrid.Children.Add(_foldersHeader);
            rootGrid.Children.Add(foldersGrid);
            rootGrid.Children.Add(_eventsHeader);
            rootGrid.Children.Add(_eventsTable);

            Content = rootGrid;

            _monitor.EventLogged += OnEventLogged;
            _monitor.StatusChanged += (_, _) => UpdateStatusUi();

            RefreshFolderList();
            UpdateStatusUi();
            ApplyTheme(ThemeManager.Current);
        }

        private void ToggleMonitor()
        {
            if (_monitor.IsRunning)
            {
                _monitor.Stop();
                StatusMessageChanged?.Invoke(this, "Real-time folder watcher stopped.");
            }
            else
            {
                _monitor.Start();
                StatusMessageChanged?.Invoke(
                    this,
                    _monitor.IsRunning
                        ? $"Real-time watcher active on {_monitor.WatchedFolderCount} folder(s)."
                        : "No valid directories available to watch.");
            }
            UpdateStatusUi();
        }

        private async System.Threading.Tasks.Task AddWatchedFolderAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFolder> folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select directory to watch in real time",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                string? path = folders[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path) && !_store.Settings.RealtimeWatchedFolders.Contains(path))
                {
                    _store.Settings.RealtimeWatchedFolders.Add(path);
                    _store.SaveSettings();
                    RefreshFolderList();
                    if (_monitor.IsRunning) _monitor.Start();
                }
            }
        }

        private void RemoveSelectedFolder()
        {
            if (_foldersListBox.SelectedItem is string path)
            {
                _store.Settings.RealtimeWatchedFolders.Remove(path);
                _store.SaveSettings();
                RefreshFolderList();
                if (_monitor.IsRunning) _monitor.Start();
            }
        }

        private void RefreshFolderList()
        {
            _foldersListBox.ItemsSource = null;
            _foldersListBox.ItemsSource = new List<string>(_store.Settings.RealtimeWatchedFolders);
        }

        private void OnEventLogged(object? sender, RealtimeEvent evt)
        {
            Dispatcher.UIThread.Post(() =>
            {
                ThemePalette p = ThemeManager.Current;
                Color badge = evt.Severity.HasValue ? p.Danger : p.Success;
                _eventsTable.AddRow(
                    evt,
                    new[]
                    {
                        evt.Status,
                        evt.TimestampLocal.ToString("HH:mm:ss"),
                        evt.EventType,
                        evt.FilePath,
                        evt.Detail
                    },
                    badge,
                    insertAtTop: true);
            });
        }

        private void UpdateStatusUi()
        {
            Dispatcher.UIThread.Post(() =>
            {
                ThemePalette p = ThemeManager.Current;
                if (_monitor.IsRunning)
                {
                    _toggleBtn.LabelText = "Stop Watcher";
                    _toggleBtn.ButtonStyle = ActionButtonStyle.Danger;
                    _statusBadge.Text = $"Active — Monitoring {_monitor.WatchedFolderCount} folder(s)";
                    _statusBadge.Foreground = p.SuccessBrush;
                }
                else
                {
                    _toggleBtn.LabelText = "Enable Watcher";
                    _toggleBtn.ButtonStyle = ActionButtonStyle.PrimaryBlue;
                    _statusBadge.Text = "Inactive — Click Enable Watcher to monitor background file activity";
                    _statusBadge.Foreground = p.TextMutedBrush;
                }
            });
        }

        public override void OnNavigatedTo()
        {
            RefreshFolderList();
            UpdateStatusUi();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _foldersHeader.Foreground = p.TextPrimaryBrush;
            _eventsHeader.Foreground = p.TextPrimaryBrush;
            _foldersListBox.Background = p.SurfaceBrush;
            _foldersListBox.BorderBrush = p.BorderBrush;

            _toggleBtn.RefreshColors();
            _addFolderBtn.RefreshColors();
            _removeFolderBtn.RefreshColors();
            _eventsTable.ApplyTheme(p);
            UpdateStatusUi();
        }
    }
}
