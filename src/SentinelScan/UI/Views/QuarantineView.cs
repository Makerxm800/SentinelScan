using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
    public sealed class QuarantineView : ThemedViewBase
    {
        private readonly QuarantineService _quarantine;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _isolateBtn;
        private readonly ActionButton _restoreBtn;
        private readonly ActionButton _deleteBtn;
        private readonly ActionButton _verifyBtn;

        private readonly ModernTableWidget _table;

        public event EventHandler<string>? StatusMessageChanged;

        public QuarantineView(QuarantineService quarantine)
        {
            _quarantine = quarantine;

            var rootGrid = new Grid
            {
                Margin = new Thickness(30, 22, 30, 22),
                RowDefinitions = new RowDefinitions("Auto,Auto,*")
            };

            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 14) };
            _titleBlock = new TextBlock
            {
                Text = "Quarantine Vault",
                FontSize = 26,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Safely isolate suspicious files in byte-armored .qvault containers with cryptographic SHA-256 verification upon restoration.",
                FontSize = 13
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            _isolateBtn = new ActionButton("Quarantine File...", SvgIcons.Quarantine, ActionButtonStyle.PrimaryBlue, 168, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _isolateBtn.Clicked += async (_, _) => await QuarantineManualFileAsync();

            _restoreBtn = new ActionButton("Restore Selected", null, ActionButtonStyle.Surface, 152, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _restoreBtn.Clicked += async (_, _) => await RestoreSelectedAsync();

            _deleteBtn = new ActionButton("Delete Permanently", null, ActionButtonStyle.Danger, 168, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _deleteBtn.Clicked += async (_, _) => await DeleteSelectedAsync();

            _verifyBtn = new ActionButton("Verify Vault", null, ActionButtonStyle.Surface, 132, 38) { Margin = new Thickness(0, 0, 10, 8) };
            _verifyBtn.Clicked += async (_, _) => await VerifyVaultAsync();

            toolbar.Children.Add(_isolateBtn);
            toolbar.Children.Add(_restoreBtn);
            toolbar.Children.Add(_deleteBtn);
            toolbar.Children.Add(_verifyBtn);
            Grid.SetRow(toolbar, 1);

            _table = new ModernTableWidget(
                new TableColumnSpec("Severity", new GridLength(110)),
                new TableColumnSpec("Quarantined At", new GridLength(150)),
                new TableColumnSpec("Detection / Label", new GridLength(1.3, GridUnitType.Star)),
                new TableColumnSpec("Original Path", new GridLength(2.2, GridUnitType.Star)),
                new TableColumnSpec("SHA-256", new GridLength(1.4, GridUnitType.Star)));
            Grid.SetRow(_table, 2);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbar);
            rootGrid.Children.Add(_table);

            Content = rootGrid;

            _quarantine.QuarantineChanged += (_, _) => RefreshVault();
            RefreshVault();
            ApplyTheme(ThemeManager.Current);
        }

        public void RefreshVault()
        {
            Dispatcher.UIThread.Post(() =>
            {
                ThemePalette p = ThemeManager.Current;
                List<QuarantineItem> items = _quarantine.GetItems();
                _table.ClearRows();

                foreach (QuarantineItem item in items)
                {
                    Color badge = item.Severity == ThreatSeverity.Critical ? p.Danger : p.Warning;
                    _table.AddRow(
                        item,
                        new[]
                        {
                            item.Severity.ToString().ToUpperInvariant(),
                            item.QuarantinedAtLocal.ToString("yyyy-MM-dd HH:mm"),
                            item.ThreatName,
                            item.OriginalPath,
                            item.Sha256
                        },
                        badge,
                        firstCellIconSvg: SvgIcons.Quarantine);
                }
            });
        }

        private async Task QuarantineManualFileAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select a file to isolate in Quarantine Vault",
                AllowMultiple = false
            });

            if (picked.Count == 0) return;
            string? path = picked[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;

            _quarantine.QuarantineFile(path, "Manual.UserQuarantine", ThreatSeverity.Medium, out string? err);
            if (!string.IsNullOrEmpty(err))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Quarantine Error", err);
                return;
            }

            StatusMessageChanged?.Invoke(this, $"Isolated '{Path.GetFileName(path)}' into Quarantine Vault.");
        }

        private async Task RestoreSelectedAsync()
        {
            if (_table.SelectedTag is not QuarantineItem item)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a quarantined item first.");
                return;
            }

            bool ok = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Restore Quarantined File",
                $"Restore '{item.FileName}' back to:\n{item.OriginalPath}\n\nSHA-256 integrity will be verified before removing the vault backup.",
                "Restore");

            if (!ok) return;

            if (_quarantine.RestoreItem(item.Id, null, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Restored '{item.FileName}' with verified SHA-256 hash.");
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Restore Failed", err ?? "Unable to restore file.");
            }
        }

        private async Task DeleteSelectedAsync()
        {
            if (_table.SelectedTag is not QuarantineItem item)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "Select a quarantined item first.");
                return;
            }

            bool ok = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Delete Permanently",
                $"Permanently delete '{item.FileName}' from Quarantine Vault?\nThis action cannot be undone.",
                "Delete",
                isDanger: true);

            if (!ok) return;

            if (_quarantine.DeleteItemPermanently(item.Id, out string? err))
            {
                StatusMessageChanged?.Invoke(this, $"Permanently deleted '{item.FileName}' from Quarantine Vault.");
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Delete Error", err ?? "Could not delete vault container.");
            }
        }

        private async Task VerifyVaultAsync()
        {
            (int valid, int missing) = _quarantine.VerifyVaultIntegrity();
            await ModalDialog.ShowInfoAsync(
                OwnerWindow,
                "Vault Integrity Check",
                $"Quarantine Vault Verification Complete:\n\n• Intact .qvault containers: {valid}\n• Missing containers: {missing}");
        }

        public override void OnNavigatedTo()
        {
            RefreshVault();
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;
            _isolateBtn.RefreshColors();
            _restoreBtn.RefreshColors();
            _deleteBtn.RefreshColors();
            _verifyBtn.RefreshColors();
            _table.ApplyTheme(p);
        }
    }
}
