using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class ShredderView : ThemedViewBase
    {
        private readonly ShredderService _shredder;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly Border _cardBorder;
        private readonly TextBlock _targetHeader;
        private readonly TextBox _pathBox;
        private readonly ActionButton _browseBtn;
        private readonly TextBlock _fileDetailsText;

        private readonly TextBlock _modeHeader;
        private readonly ComboBox _modeCombo;
        private readonly ProgressBar _progressBar;
        private readonly ActionButton _shredBtn;
        private readonly TextBlock _resultText;

        private CancellationTokenSource? _cts;

        public event EventHandler<string>? StatusMessageChanged;

        public ShredderView(ShredderService shredder)
        {
            _shredder = shredder;

            var rootStack = new StackPanel
            {
                Margin = new Thickness(30, 22, 30, 24),
                Spacing = 18
            };

            var headerStack = new StackPanel { Spacing = 4 };
            _titleBlock = new TextBlock
            {
                Text = "Secure File Shredder",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Permanently overwrite sensitive files before unlinking them from disk so remnants cannot be recovered.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);

            var cardStack = new StackPanel { Spacing = 14 };

            _targetHeader = new TextBlock
            {
                Text = "Target file to shred",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold
            };

            var fileRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };
            _pathBox = new TextBox
            {
                IsReadOnly = true,
                Watermark = "Click Browse File... to choose a file",
                Height = 38,
                CornerRadius = new CornerRadius(8),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _browseBtn = new ActionButton("Browse File...", SvgIcons.Folder, ActionButtonStyle.Surface, 148, 38)
            {
                Margin = new Thickness(12, 0, 0, 0)
            };
            _browseBtn.Clicked += async (_, _) => await BrowseTargetAsync();

            Grid.SetColumn(_pathBox, 0);
            Grid.SetColumn(_browseBtn, 1);
            fileRow.Children.Add(_pathBox);
            fileRow.Children.Add(_browseBtn);

            _fileDetailsText = new TextBlock
            {
                Text = "No file selected.",
                FontSize = 12.5
            };

            _modeHeader = new TextBlock
            {
                Text = "Overwrite algorithm",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 6, 0, 0)
            };

            _modeCombo = new ComboBox
            {
                Width = 340,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                ItemsSource = new[]
                {
                    "1-Pass Zero Fill (Fast)",
                    "3-Pass Random + Zero (Standard)",
                    "7-Pass Multi-Pattern (Thorough)"
                },
                SelectedIndex = 1
            };

            _progressBar = new ProgressBar
            {
                Height = 10,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 6, 0, 4)
            };

            var actionRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 16,
                VerticalAlignment = VerticalAlignment.Center
            };

            _shredBtn = new ActionButton("Shred File Permanently", SvgIcons.Shredder, ActionButtonStyle.Danger, 218, 42);
            _shredBtn.Clicked += async (_, _) => await ExecuteShredAsync();

            _resultText = new TextBlock
            {
                Text = "Protected OS system directories are automatically blocked.",
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };

            actionRow.Children.Add(_shredBtn);
            actionRow.Children.Add(_resultText);

            cardStack.Children.Add(_targetHeader);
            cardStack.Children.Add(fileRow);
            cardStack.Children.Add(_fileDetailsText);
            cardStack.Children.Add(_modeHeader);
            cardStack.Children.Add(_modeCombo);
            cardStack.Children.Add(_progressBar);
            cardStack.Children.Add(actionRow);

            _cardBorder = new Border
            {
                MaxWidth = 860,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(24),
                Child = cardStack
            };

            rootStack.Children.Add(headerStack);
            rootStack.Children.Add(_cardBorder);

            Content = UiFactory.ApplySmoothScroll(new ScrollViewer { Content = rootStack });
            ApplyTheme(ThemeManager.Current);
        }

        private async System.Threading.Tasks.Task BrowseTargetAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select file to shred permanently",
                AllowMultiple = false
            });

            if (picked.Count == 0) return;
            string? path = picked[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;

            _pathBox.Text = path;
            try
            {
                var fi = new FileInfo(path);
                string sha = fi.Length <= 32 * 1024 * 1024
                    ? DefinitionsService.ComputeFileSha256(fi.FullName).Substring(0, 24) + "..."
                    : "(Large file)";
                _fileDetailsText.Text = $"Size: {fi.Length:N0} bytes  ·  Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm}  ·  SHA-256: {sha}";
            }
            catch
            {
                _fileDetailsText.Text = "File metadata unavailable.";
            }
        }

        private async System.Threading.Tasks.Task ExecuteShredAsync()
        {
            string target = (_pathBox.Text ?? string.Empty).Trim();
            if (!ShredderService.IsSafeUserTarget(target, out string blockReason))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan Shredder", blockReason);
                return;
            }

            ShredPassMode mode = _modeCombo.SelectedIndex switch
            {
                0 => ShredPassMode.OnePassZero,
                2 => ShredPassMode.SevenPassThorough,
                _ => ShredPassMode.ThreePassStandard
            };

            bool confirmed = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Confirm Irreversible Shred",
                $"Permanently overwrite and destroy:\n{target}\n\nOverwrite Passes: {(int)mode}\n\nThis file cannot be recovered afterward.",
                "Shred File",
                isDanger: true);

            if (!confirmed) return;

            _shredBtn.IsActionEnabled = false;
            _browseBtn.IsActionEnabled = false;
            _progressBar.Value = 0;
            _cts = new CancellationTokenSource();

            var progress = new Progress<int>(pct => _progressBar.Value = Math.Clamp(pct, 0, 100));

            try
            {
                (bool ok, string msg) = await _shredder.ShredFileAsync(target, mode, progress, _cts.Token);
                _resultText.Text = msg;
                _resultText.Foreground = ok ? ThemeManager.Current.SuccessBrush : ThemeManager.Current.DangerBrush;
                StatusMessageChanged?.Invoke(this, msg);

                if (ok)
                {
                    _pathBox.Text = string.Empty;
                    _fileDetailsText.Text = "File securely shredded.";
                }
            }
            finally
            {
                _shredBtn.IsActionEnabled = true;
                _browseBtn.IsActionEnabled = true;
                _cts?.Dispose();
                _cts = null;
            }
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _cardBorder.Background = p.SurfaceBrush;
            _cardBorder.BorderBrush = p.BorderBrush;
            _targetHeader.Foreground = p.TextPrimaryBrush;
            _pathBox.Background = p.SurfaceAltBrush;
            _pathBox.BorderBrush = p.BorderBrush;
            _pathBox.Foreground = p.TextPrimaryBrush;
            _fileDetailsText.Foreground = p.TextMutedBrush;
            _modeHeader.Foreground = p.TextPrimaryBrush;
            _progressBar.Foreground = p.AccentBrush;
            _resultText.Foreground = p.TextMutedBrush;

            _browseBtn.RefreshColors();
            _shredBtn.RefreshColors();
        }
    }
}
