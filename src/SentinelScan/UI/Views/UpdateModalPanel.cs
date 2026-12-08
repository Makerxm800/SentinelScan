using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    /// <summary>
    /// Single-window in-app Update Checker &amp; Self-Updater overlay card.
    /// Checks GitHub Releases, displays version comparison, and downloads + installs updates in-place with live progress.
    /// </summary>
    public sealed class UpdateModalPanel : Border
    {
        private readonly UpdateCheckerService _updateChecker;
        private readonly Action<UpdateCheckResult?> _closeModal;
        private CancellationTokenSource? _cts;

        private readonly Border _iconBox;
        private readonly PathIcon _icon;
        private readonly TextBlock _titleBlock;
        private readonly TextBlock _statusBlock;
        private readonly TextBlock _notesBlock;
        private readonly Border _notesContainer;

        private readonly StackPanel _progressSection;
        private readonly ProgressBar _progressBar;
        private readonly TextBlock _progressText;

        private readonly ActionButton _installBtn;
        private readonly ActionButton _githubBtn;
        private readonly ActionButton _closeBtn;

        private UpdateCheckResult? _result;
        private bool _isBusy;

        public UpdateModalPanel(UpdateCheckerService updateChecker, Action<UpdateCheckResult?> closeModal)
        {
            _updateChecker = updateChecker;
            _closeModal = closeModal;

            ThemePalette p = ThemeManager.Current;

            MinWidth = 460;
            MaxWidth = 540;
            Background = p.SurfaceBrush;
            BorderBrush = p.BorderBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(14);
            Padding = new Thickness(24, 20);
            BoxShadow = new BoxShadows(new BoxShadow
            {
                OffsetX = 0,
                OffsetY = 16,
                Blur = 42,
                Color = Color.FromArgb(160, 0, 0, 0)
            });

            _icon = SvgIcons.Create(SvgIcons.UpdateArrows, 20, p.AccentBrush);
            _iconBox = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(40, p.Accent.R, p.Accent.G, p.Accent.B)),
                Margin = new Thickness(0, 0, 12, 0),
                Child = _icon
            };

            _titleBlock = new TextBlock
            {
                Text = "Software Update",
                FontSize = 17.5,
                FontWeight = FontWeight.Bold,
                Foreground = p.TextPrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            var topX = new ActionButton(string.Empty, SvgIcons.XMark, ActionButtonStyle.Surface, 32, 32, 8);
            topX.Clicked += (_, _) => CancelAndClose();

            var topGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
            };
            Grid.SetColumn(_iconBox, 0);
            Grid.SetColumn(_titleBlock, 1);
            Grid.SetColumn(topX, 2);
            topGrid.Children.Add(_iconBox);
            topGrid.Children.Add(_titleBlock);
            topGrid.Children.Add(topX);

            _statusBlock = new TextBlock
            {
                Text = "Checking official GitHub Releases for a newer standalone version...",
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = p.TextSecondaryBrush,
                TextWrapping = TextWrapping.Wrap
            };

            _notesBlock = new TextBlock
            {
                Text = string.Empty,
                FontSize = 12,
                LineHeight = 18,
                Foreground = p.TextMutedBrush,
                TextWrapping = TextWrapping.Wrap
            };
            _notesContainer = new Border
            {
                Background = p.SurfaceAltBrush,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10),
                MaxHeight = 140,
                IsVisible = false,
                Child = UiFactory.ApplySmoothScroll(new ScrollViewer { Content = _notesBlock })
            };

            _progressBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                IsIndeterminate = true,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Foreground = p.AccentBrush,
                Background = p.SurfaceAltBrush
            };
            _progressText = new TextBlock
            {
                Text = "Connecting to GitHub...",
                FontSize = 11.5,
                Foreground = p.TextMutedBrush
            };
            _progressSection = new StackPanel
            {
                Spacing = 6,
                Children = { _progressBar, _progressText }
            };

            var btnRow = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 6, 0, 0)
            };

            _githubBtn = new ActionButton("Open GitHub Releases", null, ActionButtonStyle.Surface, 162, 36, 8)
            {
                Margin = new Thickness(0, 0, 8, 0),
                IsVisible = false
            };
            _githubBtn.Clicked += (_, _) =>
            {
                string url = _result?.ReleaseUrl ?? UpdateCheckerService.ReleasesPageUrl;
                PlatformShellHelper.OpenPathOrUrl(url);
            };

            _closeBtn = new ActionButton("Close", null, ActionButtonStyle.Surface, 94, 36, 8)
            {
                Margin = new Thickness(0, 0, 8, 0)
            };
            _closeBtn.Clicked += (_, _) => CancelAndClose();

            _installBtn = new ActionButton("Update & Restart Now", SvgIcons.Download, ActionButtonStyle.PrimaryBlue, 184, 36, 8)
            {
                IsVisible = false
            };
            _installBtn.Clicked += async (_, _) => await RunSelfInstallAsync();

            btnRow.Children.Add(_githubBtn);
            btnRow.Children.Add(_closeBtn);
            btnRow.Children.Add(_installBtn);

            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    topGrid,
                    _statusBlock,
                    _notesContainer,
                    _progressSection,
                    btnRow
                }
            };

            _ = RunInitialCheckAsync();
        }

        private async Task RunInitialCheckAsync()
        {
            _isBusy = true;
            _cts = new CancellationTokenSource();
            ThemePalette p = ThemeManager.Current;

            try
            {
                UpdateCheckResult res = await _updateChecker.CheckForUpdatesAsync(_cts.Token);
                _result = res;

                Dispatcher.UIThread.Post(() =>
                {
                    _progressSection.IsVisible = false;
                    _progressBar.IsIndeterminate = false;
                    _statusBlock.Text = res.Message;
                    _githubBtn.IsVisible = true;

                    if (res.State == UpdateState.UpdateAvailable)
                    {
                        _icon.Data = StreamGeometry.Parse(SvgIcons.Download);
                        _icon.Foreground = p.WarningBrush;
                        _iconBox.Background = new SolidColorBrush(Color.FromArgb(40, p.Warning.R, p.Warning.G, p.Warning.B));
                        _statusBlock.Foreground = p.WarningBrush;

                        if (!string.IsNullOrWhiteSpace(res.ReleaseNotes))
                        {
                            _notesBlock.Text = res.ReleaseNotes.Trim();
                            _notesContainer.IsVisible = true;
                        }

                        _installBtn.LabelText = $"Install v{res.LatestVersion} & Restart";
                        _installBtn.IsVisible = true;
                    }
                    else if (res.State == UpdateState.UpToDate || res.State == UpdateState.AheadOfRelease)
                    {
                        _icon.Data = StreamGeometry.Parse(SvgIcons.ShieldCheck);
                        _icon.Foreground = p.SuccessBrush;
                        _iconBox.Background = new SolidColorBrush(Color.FromArgb(40, p.Success.R, p.Success.G, p.Success.B));
                        _statusBlock.Foreground = p.SuccessBrush;
                        _closeBtn.ButtonStyle = ActionButtonStyle.PrimaryBlue;
                        _closeBtn.LabelText = "Done";
                        _closeBtn.RefreshColors();
                    }
                    else
                    {
                        _icon.Data = StreamGeometry.Parse(SvgIcons.WarningTriangle);
                        _icon.Foreground = p.DangerBrush;
                        _statusBlock.Foreground = p.DangerBrush;
                    }
                });
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task RunSelfInstallAsync()
        {
            if (_result == null || _isBusy) return;

            _isBusy = true;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            _installBtn.IsActionEnabled = false;
            _installBtn.LabelText = "Installing...";
            _progressSection.IsVisible = true;
            _progressBar.IsIndeterminate = false;
            _progressBar.Value = 2;
            _progressText.Text = "Starting secure download...";

            var progress = new Progress<(double Percent, string Status)>(update =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _progressBar.Value = update.Percent;
                    _progressText.Text = update.Status;
                });
            });

            (bool ok, string err) = await _updateChecker.DownloadAndApplyUpdateAsync(_result, progress, _cts.Token);

            if (!ok)
            {
                _isBusy = false;
                ThemePalette p = ThemeManager.Current;
                _statusBlock.Foreground = p.DangerBrush;
                _statusBlock.Text = err;
                _progressSection.IsVisible = false;
                _installBtn.IsActionEnabled = true;
                _installBtn.LabelText = "Retry Update";
            }
        }

        private void CancelAndClose()
        {
            try { _cts?.Cancel(); } catch { }
            _closeModal(_result);
        }
    }
}
