using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class ProcessesView : ThemedViewBase
    {
        private readonly ProcessInspectorService _processService;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly TextBox _filterBox;
        private readonly ModernButton _refreshBtn;
        private readonly ModernButton _scanBinaryBtn;
        private readonly ModernButton _openLocationBtn;
        private readonly ModernButton _terminateBtn;

        private readonly DataGridView _grid;
        private List<ProcessEntry> _allProcesses = new List<ProcessEntry>();

        public event EventHandler<string>? ScanBinaryRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public ProcessesView(ProcessInspectorService processService)
        {
            _processService = processService;

            _titleLabel = new Label
            {
                Text = "Running Processes",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 20)
            };

            _subtitleLabel = new Label
            {
                Text = "Inspect active user and system processes, memory footprint, executable paths, and path-based risk indicators.",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(30, 60)
            };

            _filterBox = new TextBox
            {
                PlaceholderText = "Filter by process name, PID, or path...",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(28, 100),
                Size = new Size(280, 30)
            };
            _filterBox.TextChanged += (_, _) => PopulateFilteredGrid();

            _refreshBtn = new ModernButton
            {
                Text = "Refresh",
                Variant = ButtonVariant.PrimaryBlue,
                Location = new Point(320, 96),
                Size = new Size(110, 36)
            };
            _refreshBtn.Click += (_, _) => RefreshProcessesAsync();

            _scanBinaryBtn = new ModernButton
            {
                Text = "Scan Executable",
                Icon = UiIcon.Scan,
                Variant = ButtonVariant.Surface,
                Location = new Point(440, 96),
                Size = new Size(158, 36)
            };
            _scanBinaryBtn.Click += (_, _) => ScanSelectedProcessBinary();

            _openLocationBtn = new ModernButton
            {
                Text = "Open Location",
                Icon = UiIcon.Folder,
                Variant = ButtonVariant.Surface,
                Location = new Point(608, 96),
                Size = new Size(146, 36)
            };
            _openLocationBtn.Click += (_, _) => OpenSelectedProcessLocation();

            _terminateBtn = new ModernButton
            {
                Text = "End Process",
                Variant = ButtonVariant.Danger,
                Location = new Point(764, 96),
                Size = new Size(124, 36)
            };
            _terminateBtn.Click += (_, _) => TerminateSelectedProcess();

            _grid = StyledGridHelper.CreateThemedGrid();
            _grid.Location = new Point(28, 148);
            _grid.Size = new Size(920, 480);
            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PID", FillWeight = 9 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Process Name", FillWeight = 20 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Memory (MB)", FillWeight = 13 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Threads", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Risk", FillWeight = 11 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Executable Path", FillWeight = 37 });

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_filterBox);
            Controls.Add(_refreshBtn);
            Controls.Add(_scanBinaryBtn);
            Controls.Add(_openLocationBtn);
            Controls.Add(_terminateBtn);
            Controls.Add(_grid);

            ApplyTheme(ThemeManager.Current);
        }

        public async void RefreshProcessesAsync()
        {
            _refreshBtn.Enabled = false;
            StatusMessageChanged?.Invoke(this, "Enumerating active processes...");
            try
            {
                _allProcesses = await Task.Run(() => _processService.GetRunningProcesses());
                PopulateFilteredGrid();
                StatusMessageChanged?.Invoke(this, $"Loaded {_allProcesses.Count} active processes.");
            }
            finally
            {
                _refreshBtn.Enabled = true;
            }
        }

        private void PopulateFilteredGrid()
        {
            string query = _filterBox.Text.Trim();
            _grid.SuspendLayout();
            _grid.Rows.Clear();

            foreach (ProcessEntry p in _allProcesses)
            {
                if (!string.IsNullOrEmpty(query) &&
                    !p.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !p.ExecutablePath.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !p.Pid.ToString().Contains(query, StringComparison.Ordinal))
                {
                    continue;
                }

                int rowIdx = _grid.Rows.Add(
                    p.Pid,
                    p.ProcessName,
                    p.MemoryMb.ToString("F1"),
                    p.ThreadCount,
                    p.RiskLevel,
                    p.ExecutablePath);

                DataGridViewRow row = _grid.Rows[rowIdx];
                row.Tag = p;

                if (string.Equals(p.RiskLevel, "Elevated", StringComparison.OrdinalIgnoreCase))
                {
                    row.Cells[4].Style.ForeColor = ThemeManager.Current.Danger;
                }
                else if (string.Equals(p.RiskLevel, "Review", StringComparison.OrdinalIgnoreCase))
                {
                    row.Cells[4].Style.ForeColor = ThemeManager.Current.Warning;
                }
                else
                {
                    row.Cells[4].Style.ForeColor = ThemeManager.Current.Success;
                }
            }

            _grid.ResumeLayout();
        }

        private ProcessEntry? GetSelectedProcess()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                return null;
            }
            return _grid.SelectedRows[0].Tag as ProcessEntry;
        }

        private void ScanSelectedProcessBinary()
        {
            ProcessEntry? proc = GetSelectedProcess();
            if (proc == null || !File.Exists(proc.ExecutablePath))
            {
                MessageBox.Show(this, "Select a user-accessible process with a readable executable path.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ScanBinaryRequested?.Invoke(this, proc.ExecutablePath);
        }

        private void OpenSelectedProcessLocation()
        {
            ProcessEntry? proc = GetSelectedProcess();
            if (proc == null || !File.Exists(proc.ExecutablePath))
            {
                MessageBox.Show(this, "Executable path is protected or unavailable.", "SentinelScan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{proc.ExecutablePath}\"",
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore explorer launch failure
            }
        }

        private void TerminateSelectedProcess()
        {
            ProcessEntry? proc = GetSelectedProcess();
            if (proc == null)
            {
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                $"Are you sure you want to terminate '{proc.ProcessName}' (PID {proc.Pid})?\nUnsaved data in that application may be lost.",
                "Confirm Terminate Process",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            if (_processService.TryTerminateProcess(proc.Pid, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Terminated process {proc.ProcessName} (PID {proc.Pid}).");
                RefreshProcessesAsync();
            }
            else
            {
                MessageBox.Show(this, $"Could not terminate process:\n{err}", "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public override void OnNavigatedTo()
        {
            if (_allProcesses.Count == 0)
            {
                RefreshProcessesAsync();
            }
        }

        public override void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.BgPrimary;
            _titleLabel.ForeColor = palette.TextPrimary;
            _subtitleLabel.ForeColor = palette.TextMuted;

            _filterBox.BackColor = palette.SurfaceAlt;
            _filterBox.ForeColor = palette.TextPrimary;

            StyledGridHelper.ApplyTheme(_grid, palette);
            Invalidate(true);
        }
    }
}
