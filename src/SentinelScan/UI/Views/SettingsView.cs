using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class SettingsView : ThemedViewBase
    {
        private readonly AppDataStore _store;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly Border _cardBorder;
        private readonly TextBlock _themeLabel;
        private readonly ComboBox _themeCombo;

        private readonly TextBlock _layoutLabel;
        private readonly ComboBox _layoutCombo;

        private readonly TextBlock _maxSizeLabel;
        private readonly NumericUpDown _maxSizeInput;

        private readonly TextBlock _entropyLabel;
        private readonly NumericUpDown _entropyInput;

        private readonly CheckBox _scanHiddenCheck;
        private readonly CheckBox _autoQuarantineCheck;
        private readonly CheckBox _checkUpdatesStartupCheck;

        private readonly TextBlock _exclusionsLabel;
        private readonly ListBox _exclusionsList;
        private readonly ActionButton _addExclBtn;
        private readonly ActionButton _removeExclBtn;

        private readonly ActionButton _saveBtn;
        private readonly ActionButton _checkUpdatesBtn;

        private readonly List<string> _workingExclusions = new List<string>();

        public event EventHandler? SettingsApplied;
        public event EventHandler? CheckUpdatesRequested;
        public event EventHandler<string>? StatusMessageChanged;

        public SettingsView(AppDataStore store)
        {
            _store = store;

            var rootStack = new StackPanel
            {
                Margin = new Thickness(30, 22, 30, 28),
                Spacing = 18,
                MaxWidth = 880,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var headerStack = new StackPanel { Spacing = 4 };
            _titleBlock = new TextBlock
            {
                Text = "Settings",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Configure color theme, navigation layout, heuristic scanner thresholds, update preferences, and exclusions.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);

            var cardStack = new StackPanel { Spacing = 16 };

            // Row 1: Theme + Layout
            var row1 = new WrapPanel { Orientation = Orientation.Horizontal };
            var themeCol = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 28, 8) };
            _themeLabel = new TextBlock { Text = "Color Theme", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _themeCombo = new ComboBox
            {
                Width = 220,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = ThemeManager.ThemeNames
            };
            themeCol.Children.Add(_themeLabel);
            themeCol.Children.Add(_themeCombo);

            var layoutCol = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 28, 8) };
            _layoutLabel = new TextBlock { Text = "Navigation Layout", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _layoutCombo = new ComboBox
            {
                Width = 220,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[] { "Sidebar", "Compact", "Topbar" }
            };
            layoutCol.Children.Add(_layoutLabel);
            layoutCol.Children.Add(_layoutCombo);
            row1.Children.Add(themeCol);
            row1.Children.Add(layoutCol);

            // Row 2: Max file size + Entropy
            var row2 = new WrapPanel { Orientation = Orientation.Horizontal };
            var sizeCol = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 28, 8) };
            _maxSizeLabel = new TextBlock { Text = "Max File Size to Scan (MB)", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _maxSizeInput = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 2048,
                Increment = 8,
                FormatString = "0",
                Width = 220,
                Height = 38
            };
            sizeCol.Children.Add(_maxSizeLabel);
            sizeCol.Children.Add(_maxSizeInput);

            var entCol = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 28, 8) };
            _entropyLabel = new TextBlock { Text = "High-Entropy Threshold (5.50 – 7.99)", FontSize = 13, FontWeight = FontWeight.SemiBold };
            _entropyInput = new NumericUpDown
            {
                Minimum = 5.50m,
                Maximum = 7.99m,
                Increment = 0.05m,
                FormatString = "0.00",
                Width = 220,
                Height = 38
            };
            entCol.Children.Add(_entropyLabel);
            entCol.Children.Add(_entropyInput);
            row2.Children.Add(sizeCol);
            row2.Children.Add(entCol);

            // Checkboxes
            var checksStack = new StackPanel { Spacing = 8 };
            _scanHiddenCheck = new CheckBox { Content = "Scan hidden files and directories", FontSize = 13 };
            _autoQuarantineCheck = new CheckBox { Content = "Automatically quarantine CRITICAL detections found by Real-Time Watcher", FontSize = 13 };
            _checkUpdatesStartupCheck = new CheckBox { Content = "Check GitHub Releases for SentinelScan updates automatically on startup", FontSize = 13 };
            checksStack.Children.Add(_scanHiddenCheck);
            checksStack.Children.Add(_autoQuarantineCheck);
            checksStack.Children.Add(_checkUpdatesStartupCheck);

            // Exclusions
            var exclStack = new StackPanel { Spacing = 8 };
            _exclusionsLabel = new TextBlock
            {
                Text = "Excluded Directories (skipped during scans)",
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold
            };

            var exclGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            _exclusionsList = new ListBox
            {
                Height = 110,
                CornerRadius = new CornerRadius(8)
            };
            Grid.SetColumn(_exclusionsList, 0);

            var exclBtns = new StackPanel { Spacing = 10, Margin = new Thickness(12, 0, 0, 0) };
            _addExclBtn = new ActionButton("Add Exclusion...", SvgIcons.Folder, ActionButtonStyle.Surface, 160, 38);
            _addExclBtn.Clicked += async (_, _) => await AddExcludedFolderAsync();

            _removeExclBtn = new ActionButton("Remove Selected", null, ActionButtonStyle.Surface, 160, 38);
            _removeExclBtn.Clicked += (_, _) =>
            {
                if (_exclusionsList.SelectedItem is string s)
                {
                    _workingExclusions.Remove(s);
                    RefreshExclusionListBox();
                }
            };
            exclBtns.Children.Add(_addExclBtn);
            exclBtns.Children.Add(_removeExclBtn);
            Grid.SetColumn(exclBtns, 1);

            exclGrid.Children.Add(_exclusionsList);
            exclGrid.Children.Add(exclBtns);
            exclStack.Children.Add(_exclusionsLabel);
            exclStack.Children.Add(exclGrid);

            // Bottom buttons
            var bottomRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            _saveBtn = new ActionButton("Save & Apply Settings", null, ActionButtonStyle.PrimaryBlue, 200, 42)
            {
                Margin = new Thickness(0, 0, 12, 6)
            };
            _saveBtn.Clicked += (_, _) => SaveSettings();

            _checkUpdatesBtn = new ActionButton("Check for Updates", SvgIcons.UpdateArrows, ActionButtonStyle.Surface, 184, 42)
            {
                Margin = new Thickness(0, 0, 12, 6)
            };
            _checkUpdatesBtn.Clicked += (_, _) => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty);

            bottomRow.Children.Add(_saveBtn);
            bottomRow.Children.Add(_checkUpdatesBtn);

            cardStack.Children.Add(row1);
            cardStack.Children.Add(row2);
            cardStack.Children.Add(checksStack);
            cardStack.Children.Add(exclStack);
            cardStack.Children.Add(bottomRow);

            _cardBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(24),
                Child = cardStack
            };

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(_cardBorder);

            Content = new ScrollViewer { Content = rootStack };
            LoadIntoControls();
            ApplyTheme(ThemeManager.Current);
        }

        public void LoadIntoControls()
        {
            AppSettings s = _store.Settings;
            _themeCombo.SelectedItem = ThemeManager.GetPalette(s.ThemeName).Name;
            _layoutCombo.SelectedIndex = s.Layout switch
            {
                LayoutMode.Compact => 1,
                LayoutMode.Topbar => 2,
                _ => 0
            };

            _maxSizeInput.Value = Math.Clamp(s.MaxScanFileSizeMb, 1, 2048);
            _entropyInput.Value = Math.Clamp((decimal)s.HighEntropyThreshold, 5.50m, 7.99m);
            _scanHiddenCheck.IsChecked = s.ScanHiddenFiles;
            _autoQuarantineCheck.IsChecked = s.AutoQuarantineCriticalRealtime;
            _checkUpdatesStartupCheck.IsChecked = s.CheckUpdatesOnStartup;

            _workingExclusions.Clear();
            _workingExclusions.AddRange(s.ExcludedDirectories);
            RefreshExclusionListBox();
        }

        private void RefreshExclusionListBox()
        {
            _exclusionsList.ItemsSource = null;
            _exclusionsList.ItemsSource = new List<string>(_workingExclusions);
        }

        private async System.Threading.Tasks.Task AddExcludedFolderAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFolder> picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select folder to exclude from scans",
                AllowMultiple = false
            });

            if (picked.Count > 0)
            {
                string? path = picked[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path) && !_workingExclusions.Contains(path))
                {
                    _workingExclusions.Add(path);
                    RefreshExclusionListBox();
                }
            }
        }

        private void SaveSettings()
        {
            AppSettings s = _store.Settings;
            s.ThemeName = Convert.ToString(_themeCombo.SelectedItem) ?? "Midnight";
            s.Layout = _layoutCombo.SelectedIndex switch
            {
                1 => LayoutMode.Compact,
                2 => LayoutMode.Topbar,
                _ => LayoutMode.Sidebar
            };
            s.MaxScanFileSizeMb = (int)(_maxSizeInput.Value ?? 64m);
            s.HighEntropyThreshold = (double)(_entropyInput.Value ?? 7.25m);
            s.ScanHiddenFiles = _scanHiddenCheck.IsChecked == true;
            s.AutoQuarantineCriticalRealtime = _autoQuarantineCheck.IsChecked == true;
            s.CheckUpdatesOnStartup = _checkUpdatesStartupCheck.IsChecked == true;

            s.ExcludedDirectories.Clear();
            s.ExcludedDirectories.AddRange(_workingExclusions);

            _store.SaveSettings();
            ThemeManager.SetTheme(s.ThemeName);
            SettingsApplied?.Invoke(this, EventArgs.Empty);
            StatusMessageChanged?.Invoke(this, "Settings saved and applied.");
        }

        public override void OnNavigatedTo()
        {
            LoadIntoControls();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _cardBorder.Background = p.SurfaceBrush;
            _cardBorder.BorderBrush = p.BorderBrush;

            _themeLabel.Foreground = p.TextPrimaryBrush;
            _layoutLabel.Foreground = p.TextPrimaryBrush;
            _maxSizeLabel.Foreground = p.TextPrimaryBrush;
            _entropyLabel.Foreground = p.TextPrimaryBrush;
            _exclusionsLabel.Foreground = p.TextPrimaryBrush;

            _exclusionsList.Background = p.SurfaceAltBrush;
            _exclusionsList.BorderBrush = p.BorderBrush;

            _addExclBtn.RefreshColors();
            _removeExclBtn.RefreshColors();
            _saveBtn.RefreshColors();
            _checkUpdatesBtn.RefreshColors();
        }
    }
}
