using System;
using System.Drawing;
using System.Windows.Forms;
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

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Label _statusBadgeLabel;
        private readonly ModernButton _toggleBtn;
        private readonly ModernButton _addFolderBtn;
        private readonly ModernButton _removeFolderBtn;

        private readonly Label _foldersHeaderLabel;
        private readonly ListBox _foldersListBox;

        private readonly Label _eventsHeaderLabel;
        private readonly DataGridView _eventsGrid;

        public event EventHandler<string>? StatusMessageChanged;

        public RealtimeView(AppDataStore store, RealtimeMonitorService monitor)
        {
            _store = store;
            _monitor = monitor;

            _titleLabel = new Label
            {
                Text = "Real-time Folder Watcher",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Monitors configured folders (such as Downloads and Desktop) using FileSystemWatcher and inspects new or renamed files automatically.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _toggleBtn = new ModernButton
            {
                Text = "Enable Watcher",
                Icon = UiIcon.Realtime,
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(28, 98),
                Size = new Size(168, 40)
            };
            _toggleBtn.Click += (_, _) => ToggleRealtime();

            _statusBadgeLabel = new Label
            {
                Text = "Status: Inactive",
                Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(212, 108)
            };

            _foldersHeaderLabel = new Label
            {
                Text = "Watched directories",
                Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 154)
            };

            _foldersListBox = new ListBox
            {
                Location = new Point(28, 182),
                Size = new Size(680, 92),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.25f)
            };

            _addFolderBtn = new ModernButton
            {
                Text = "Add Folder...",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(722, 182),
                Size = new Size(146, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _addFolderBtn.Click += (_, _) => AddWatchedFolder();

            _removeFolderBtn = new ModernButton
            {
                Text = "Remove Selected",
                Variant = ButtonVariant.Surface,
                Location = new Point(722, 230),
                Size = new Size(146, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _removeFolderBtn.Click += (_, _) => RemoveSelectedFolder();

            _eventsHeaderLabel = new Label
            {
                Text = "Live inspection log",
                Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 290)
            };

            _eventsGrid = StyledGridHelper.CreateThemedGrid();
            _eventsGrid.Location = new Point(28, 318);
            _eventsGrid.Size = new Size(840, 310);
            _eventsGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _eventsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Time", FillWeight = 14 });
            _eventsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Event", FillWeight = 12 });
            _eventsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", FillWeight = 15 });
            _eventsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "File Path", FillWeight = 37 });
            _eventsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Details", FillWeight = 22 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_toggleBtn);
            Controls.Add(_statusBadgeLabel);
            Controls.Add(_foldersHeaderLabel);
            Controls.Add(_foldersListBox);
            Controls.Add(_addFolderBtn);
            Controls.Add(_removeFolderBtn);
            Controls.Add(_eventsHeaderLabel);
            Controls.Add(_eventsGrid);

            _monitor.EventLogged += OnMonitorEventLogged;
            _monitor.StatusChanged += (_, _) => SafeUpdateStatusUi();

            RefreshFolderList();
            SafeUpdateStatusUi();
            ApplyTheme(ThemeManager.Current);
        }

        private void ToggleRealtime()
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
                        : "No valid folders available to monitor.");
            }
            SafeUpdateStatusUi();
        }

        private void AddWatchedFolder()
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "Select a directory to watch in real time",
                UseDescriptionForTitle = true
            };

            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
            {
                if (!_store.Settings.RealtimeWatchedFolders.Contains(dlg.SelectedPath))
                {
                    _store.Settings.RealtimeWatchedFolders.Add(dlg.SelectedPath);
                    _store.SaveSettings();
                    RefreshFolderList();
                    if (_monitor.IsRunning)
                    {
                        _monitor.Start();
                    }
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
                if (_monitor.IsRunning)
                {
                    _monitor.Start();
                }
            }
        }

        private void RefreshFolderList()
        {
            _foldersListBox.Items.Clear();
            foreach (string dir in _store.Settings.RealtimeWatchedFolders)
            {
                _foldersListBox.Items.Add(dir);
            }
        }

        private void OnMonitorEventLogged(object? sender, RealtimeEvent evt)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => OnMonitorEventLogged(sender, evt)));
                return;
            }

            _eventsGrid.Rows.Insert(
                0,
                evt.TimestampLocal.ToString("HH:mm:ss"),
                evt.EventType,
                evt.Status,
                evt.FilePath,
                evt.Detail);

            if (_eventsGrid.Rows.Count > 0)
            {
                DataGridViewRow row = _eventsGrid.Rows[0];
                row.Cells[2].Style.ForeColor = evt.Severity.HasValue
                    ? ThemeManager.Current.Danger
                    : ThemeManager.Current.Success;
            }
        }

        private void SafeUpdateStatusUi()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(SafeUpdateStatusUi));
                return;
            }

            if (_monitor.IsRunning)
            {
                _toggleBtn.Text = "Stop Watcher";
                _toggleBtn.Variant = ButtonVariant.Danger;
                _statusBadgeLabel.Text = $"Active — Monitoring {_monitor.WatchedFolderCount} folder(s)";
                _statusBadgeLabel.ForeColor = ThemeManager.Current.Success;
            }
            else
            {
                _toggleBtn.Text = "Enable Watcher";
                _toggleBtn.Variant = ButtonVariant.PrimaryBlue;
                _statusBadgeLabel.Text = "Inactive — Click Enable Watcher to start background folder monitoring";
                _statusBadgeLabel.ForeColor = ThemeManager.Current.TextMuted;
            }
        }

        public override void OnNavigatedTo()
        {
            RefreshFolderList();
            SafeUpdateStatusUi();
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;
            _foldersHeaderLabel.ForeColor = palette.TextPrimary;
            _eventsHeaderLabel.ForeColor = palette.TextPrimary;

            _foldersListBox.BackColor = palette.Surface;
            _foldersListBox.ForeColor = palette.TextPrimary;

            StyledGridHelper.ApplyTheme(_eventsGrid, palette);
            SafeUpdateStatusUi();
            Invalidate(true);
        }
    }
}
