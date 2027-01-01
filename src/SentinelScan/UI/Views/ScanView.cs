using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SentinelScan.Models;
using SentinelScan.Services;
using SentinelScan.Themes;
using SentinelScan.UI.Controls;

namespace SentinelScan.UI.Views
{
    public sealed class ScanView : ThemedViewBase
    {
        private const int MaxRenderedRows = 350;

        private readonly AppDataStore _store;
        private readonly HeuristicScannerService _scanner;
        private readonly QuarantineService _quarantine;
        private readonly DefinitionsService _definitions;
        private readonly NotificationService? _notifications;

        private readonly TextBlock _titleBlock;
        private readonly TextBlock _subtitleBlock;

        private readonly ActionButton _quickBtn;
        private readonly ActionButton _deepBtn;
        private readonly ActionButton _folderBtn;
        private readonly ActionButton _fileBtn;
        private readonly ActionButton _stopBtn;
        private readonly TextBox _searchBox;

        // Live Scan Status Banner
        private readonly Border _progressCard;
        private readonly TextBlock _scanStateText;
        private readonly TextBlock _scanCountsText;
        private readonly TextBlock _currentFileText;
        private readonly ProgressBar _progressBar;

        // 3 Filter Tabs (All Scanned Files / Detected Risks / Quarantined & Trusted)
        private readonly TabPillButton _tabAllFiles;
        private readonly TabPillButton _tabRisks;
        private readonly TabPillButton _tabActions;
        private string _activeFilterTab = "All";

        // Master List (Left)
        private readonly Border _listContainer;
        private readonly Border _listHeaderBar;
        private readonly TextBlock _listHeaderLeft;
        private readonly TextBlock _listHeaderRight;
        private readonly StackPanel _rowsPanel;
        private readonly StackPanel _emptyStatePanel;
        private readonly PathIcon _emptyIcon;
        private readonly TextBlock _emptyTitle;
        private readonly TextBlock _emptySub;

        // Forensic Risk & File Details Inspector (Right)
        private readonly Border _inspectorCard;
        private readonly Border _inspBanner;
        private readonly Border _inspIconBox;
        private readonly PathIcon _inspRiskIcon;
        private readonly TextBlock _inspRiskTitle;
        private readonly TextBlock _inspRuleSub;

        private readonly Border _inspActionBox;
        private readonly TextBlock _inspActionLabel;
        private readonly TextBlock _inspActionValue;

        private readonly TextBlock _inspFileNameVal;
        private readonly TextBlock _inspFormatVal;
        private readonly TextBlock _inspSizeDateVal;

        private readonly Border _inspPathBox;
        private readonly TextBlock _inspFullPathText;
        private readonly ActionButton _copyPathBtn;
        private readonly ActionButton _revealFileBtn;

        private readonly TextBlock _inspReasonTitle;
        private readonly TextBlock _inspReasonBody;

        private readonly Border _inspHashBox;
        private readonly TextBlock _inspShaText;
        private readonly ActionButton _copyHashBtn;

        private readonly ActionButton _quarantineBtn;
        private readonly ActionButton _trustBtn;
        private readonly ActionButton _exportBtn;

        private readonly List<TextBlock> _metaLabels = new List<TextBlock>();
        private readonly List<InspectedFileRecord> _allRecords = new List<InspectedFileRecord>();
        private readonly List<FileRowControl> _renderedRows = new List<FileRowControl>();
        private InspectedFileRecord? _selectedRecord;

        private CancellationTokenSource? _cts;
        private bool _isScanning;
        private int _totalInspectedCounter;
        private int _cleanCounter;
        private int _riskCounter;
        private int _actionCounter;

        public event EventHandler<string>? StatusMessageChanged;
        public event EventHandler<(int Scanned, int Findings, int Critical)>? LiveStatsUpdated;

        public ScanView(
            AppDataStore store,
            HeuristicScannerService scanner,
            QuarantineService quarantine,
            DefinitionsService definitions,
            NotificationService? notifications = null)
        {
            _store = store;
            _scanner = scanner;
            _quarantine = quarantine;
            _definitions = definitions;
            _notifications = notifications;

            var rootGrid = new Grid
            {
                Margin = new Thickness(28, 20, 28, 20),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*")
            };

            // Row 0: Title & Subtitle
            var headerStack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 12) };
            _titleBlock = new TextBlock
            {
                Text = "Heuristic File & Risk Scanner",
                FontSize = 25,
                FontWeight = FontWeight.Bold
            };
            _subtitleBlock = new TextBlock
            {
                Text = "Offline executable header verification, disguised extension checks, signature matching, and per-file handling status.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };
            headerStack.Children.Add(_titleBlock);
            headerStack.Children.Add(_subtitleBlock);
            Grid.SetRow(headerStack, 0);

            // Row 1: Action Toolbar + Search Box
            var toolbarGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var toolbarLeft = new WrapPanel { Orientation = Orientation.Horizontal };
            _quickBtn = new ActionButton("Quick Scan", SvgIcons.Startup, ActionButtonStyle.PrimaryBlue, 142, 38) { Margin = new Thickness(0, 0, 9, 6) };
            _quickBtn.Clicked += (_, _) => StartModeScan(ScanModeType.Quick);

            _deepBtn = new ActionButton("Deep Scan", SvgIcons.Microscope, ActionButtonStyle.SecondaryPurple, 142, 38) { Margin = new Thickness(0, 0, 9, 6) };
            _deepBtn.Clicked += (_, _) => StartModeScan(ScanModeType.Deep);

            _folderBtn = new ActionButton("Scan Folder...", SvgIcons.Folder, ActionButtonStyle.Surface, 148, 38) { Margin = new Thickness(0, 0, 9, 6) };
            _folderBtn.Clicked += async (_, _) => await PromptFolderScanAsync();

            _fileBtn = new ActionButton("Scan File...", SvgIcons.Scan, ActionButtonStyle.Surface, 134, 38) { Margin = new Thickness(0, 0, 9, 6) };
            _fileBtn.Clicked += async (_, _) => await PromptFileScanAsync();

            _stopBtn = new ActionButton("Stop Scan", SvgIcons.XMark, ActionButtonStyle.Danger, 124, 38) { Margin = new Thickness(0, 0, 9, 6), IsActionEnabled = false, IsVisible = false };
            _stopBtn.Clicked += (_, _) => _cts?.Cancel();

            toolbarLeft.Children.Add(_quickBtn);
            toolbarLeft.Children.Add(_deepBtn);
            toolbarLeft.Children.Add(_folderBtn);
            toolbarLeft.Children.Add(_fileBtn);
            toolbarLeft.Children.Add(_stopBtn);
            Grid.SetColumn(toolbarLeft, 0);

            _searchBox = new TextBox
            {
                Watermark = "Filter by name, path, or rule...",
                Width = 285,
                Height = 38,
                CornerRadius = new CornerRadius(8),
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top
            };
            _searchBox.TextChanged += (_, _) => RebuildVisibleList();
            Grid.SetColumn(_searchBox, 1);

            toolbarGrid.Children.Add(toolbarLeft);
            toolbarGrid.Children.Add(_searchBox);
            Grid.SetRow(toolbarGrid, 1);

            // Row 2: Telemetry & Progress Card
            var progressTopRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };
            _scanStateText = new TextBlock
            {
                Text = "Ready — Select Quick Scan, Deep Scan, or pick a specific folder/file to inspect.",
                FontSize = 13.5,
                FontWeight = FontWeight.SemiBold
            };
            _scanCountsText = new TextBlock
            {
                Text = "0 clean · 0 threats · 0 isolated/trusted",
                FontSize = 12,
                FontWeight = FontWeight.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_scanStateText, 0);
            Grid.SetColumn(_scanCountsText, 1);
            progressTopRow.Children.Add(_scanStateText);
            progressTopRow.Children.Add(_scanCountsText);

            _currentFileText = new TextBlock
            {
                Text = "All inspections are 100% read-only unless you quarantine a file.",
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _progressBar = new ProgressBar
            {
                Height = 7,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                CornerRadius = new CornerRadius(3.5)
            };

            var progressStack = new StackPanel
            {
                Spacing = 6,
                Children = { progressTopRow, _currentFileText, _progressBar }
            };

            _progressCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 12),
                Margin = new Thickness(0, 0, 0, 12),
                Child = progressStack
            };
            Grid.SetRow(_progressCard, 2);

            // Row 3: 3 Sub-Tabs + Export Action
            var tabsBarGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var tabsRow = new WrapPanel { Orientation = Orientation.Horizontal };
            _tabAllFiles = new TabPillButton("All", "All Scanned Files", SvgIcons.Folder) { Margin = new Thickness(0, 0, 8, 4), IsSelected = true };
            _tabRisks = new TabPillButton("Risks", "Threats Found", SvgIcons.ShieldAlert, Color.FromRgb(255, 72, 104)) { Margin = new Thickness(0, 0, 8, 4) };
            _tabActions = new TabPillButton("Actions", "Quarantined & Trusted", SvgIcons.ShieldCheck, Color.FromRgb(61, 220, 151)) { Margin = new Thickness(0, 0, 8, 4) };

            _tabAllFiles.Selected += (_, k) => SwitchFilterTab(k);
            _tabRisks.Selected += (_, k) => SwitchFilterTab(k);
            _tabActions.Selected += (_, k) => SwitchFilterTab(k);

            tabsRow.Children.Add(_tabAllFiles);
            tabsRow.Children.Add(_tabRisks);
            tabsRow.Children.Add(_tabActions);
            Grid.SetColumn(tabsRow, 0);

            _exportBtn = new ActionButton("Export Scan Report", SvgIcons.FileDoc, ActionButtonStyle.Surface, 168, 36, 8);
            _exportBtn.Clicked += async (_, _) => await ExportReportAsync();
            Grid.SetColumn(_exportBtn, 1);

            tabsBarGrid.Children.Add(tabsRow);
            tabsBarGrid.Children.Add(_exportBtn);
            Grid.SetRow(tabsBarGrid, 3);

            // Row 4: Split Master–Detail Workspace (Responsive Proportional Scaling)
            var workspaceGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("2.2*,14,1*")
            };

            // Left: Custom Rich Scanned Files List
            var listOuterGrid = new Grid
            {
                RowDefinitions = new RowDefinitions("36,*")
            };

            var listHeaderGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(14, 0)
            };
            _listHeaderLeft = new TextBlock
            {
                Text = "FILE · FULL PATH · WHAT SENTINELSCAN DID",
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _listHeaderRight = new TextBlock
            {
                Text = "RISK & STATUS",
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_listHeaderLeft, 0);
            Grid.SetColumn(_listHeaderRight, 1);
            listHeaderGrid.Children.Add(_listHeaderLeft);
            listHeaderGrid.Children.Add(_listHeaderRight);

            _listHeaderBar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = listHeaderGrid
            };
            Grid.SetRow(_listHeaderBar, 0);

            _rowsPanel = new StackPanel();
            _emptyIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 34, Brushes.Gray);
            _emptyTitle = new TextBlock
            {
                Text = "No scanned files in this view yet",
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _emptySub = new TextBlock
            {
                Text = "Run Quick Scan, Deep Scan, or Scan Folder above to inspect files with full path & risk details.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 380,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _emptyStatePanel = new StackPanel
            {
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
                Children = { _emptyIcon, _emptyTitle, _emptySub }
            };

            var listBody = new Grid();
            listBody.Children.Add(_emptyStatePanel);
            listBody.Children.Add(UiFactory.ApplySmoothScroll(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _rowsPanel
            }));
            Grid.SetRow(listBody, 1);

            listOuterGrid.Children.Add(_listHeaderBar);
            listOuterGrid.Children.Add(listBody);

            _listContainer = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Child = listOuterGrid
            };
            Grid.SetColumn(_listContainer, 0);

            // Right: Forensic File & Risk Details Inspector
            _inspRiskIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 22, Brushes.White);
            _inspIconBox = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _inspRiskIcon
            };
            _inspRiskTitle = new TextBlock
            {
                Text = "FILE & RISK INSPECTOR",
                FontSize = 13.5,
                FontWeight = FontWeight.Bold
            };
            _inspRuleSub = new TextBlock
            {
                Text = "Click any scanned file on the left",
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var bannerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(_inspIconBox, 0);
            var bannerTextCol = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _inspRiskTitle, _inspRuleSub } };
            Grid.SetColumn(bannerTextCol, 1);
            bannerGrid.Children.Add(_inspIconBox);
            bannerGrid.Children.Add(bannerTextCol);

            _inspBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10),
                Child = bannerGrid
            };

            // What SentinelScan did with the file
            _inspActionLabel = MakeMetaCaption("WHAT SENTINELSCAN DID WITH THIS FILE");
            _inspActionValue = new TextBlock
            {
                Text = "Select an inspected file to view exact file handling status.",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _inspActionBox = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 8),
                Child = new StackPanel { Spacing = 3, Children = { _inspActionLabel, _inspActionValue } }
            };

            // File Identity & Metadata
            _inspFileNameVal = new TextBlock { Text = "—", FontSize = 13, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            _inspFormatVal = new TextBlock { Text = "—", FontSize = 12 };
            _inspSizeDateVal = new TextBlock { Text = "—", FontSize = 12 };

            var metaStack = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    BuildKeyValBlock("FILE NAME", _inspFileNameVal),
                    BuildKeyValBlock("FORMAT & CATEGORY", _inspFormatVal),
                    BuildKeyValBlock("SIZE & LAST MODIFIED", _inspSizeDateVal)
                }
            };

            // Full File Path Box + Clean Non-Clipping Action Buttons
            var pathCaption = MakeMetaCaption("FULL FILE PATH");

            _inspFullPathText = new TextBlock
            {
                Text = "—",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 16
            };
            _inspPathBox = new Border
            {
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8),
                Child = _inspFullPathText
            };

            var pathBtnsWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, -2, 0, 2) };
            _copyPathBtn = new ActionButton("Copy Path", SvgIcons.Copy, ActionButtonStyle.Surface, 0, 30, 6) { Margin = new Thickness(0, 0, 8, 6) };
            _copyPathBtn.Clicked += async (_, _) => await CopySelectedPathAsync();

            _revealFileBtn = new ActionButton("Open Folder", SvgIcons.Folder, ActionButtonStyle.Surface, 0, 30, 6) { Margin = new Thickness(0, 0, 8, 6) };
            _revealFileBtn.Clicked += (_, _) => RevealSelected();

            pathBtnsWrap.Children.Add(_copyPathBtn);
            pathBtnsWrap.Children.Add(_revealFileBtn);

            // Risk Explanation
            _inspReasonTitle = MakeMetaCaption("RISK & DETECTION SUMMARY");
            _inspReasonBody = new TextBlock
            {
                Text = "Select any file in the list to inspect its executable header check, extension spoofing check, and SHA-256 fingerprint.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17
            };

            // SHA-256 Box + Clean Auto-Sized Copy Button
            var shaCaption = MakeMetaCaption("SHA-256 FILE FINGERPRINT");

            _inspShaText = new TextBlock
            {
                Text = "—",
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap
            };
            _inspHashBox = new Border
            {
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7),
                Child = _inspShaText
            };

            _copyHashBtn = new ActionButton("Copy SHA-256", SvgIcons.Copy, ActionButtonStyle.Surface, 0, 30, 6)
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, -2, 0, 2)
            };
            _copyHashBtn.Clicked += async (_, _) => await CopySelectedHashAsync();

            // Bottom Actions inside Inspector
            var actionBtnsWrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 4, 0, 0)
            };
            _quarantineBtn = new ActionButton("Quarantine File", SvgIcons.Quarantine, ActionButtonStyle.PrimaryBlue, 0, 36, 8)
            {
                IsActionEnabled = false,
                Margin = new Thickness(0, 0, 8, 6)
            };
            _quarantineBtn.Clicked += async (_, _) => await QuarantineSelectedAsync();

            _trustBtn = new ActionButton("Trust File", SvgIcons.ShieldCheck, ActionButtonStyle.Surface, 0, 36, 8)
            {
                IsActionEnabled = false,
                Margin = new Thickness(0, 0, 8, 6)
            };
            _trustBtn.Clicked += async (_, _) => await TrustSelectedAsync();

            actionBtnsWrap.Children.Add(_quarantineBtn);
            actionBtnsWrap.Children.Add(_trustBtn);

            var inspectorStack = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(16, 15, 22, 15),
                Children =
                {
                    _inspBanner,
                    _inspActionBox,
                    metaStack,
                    pathCaption,
                    _inspPathBox,
                    pathBtnsWrap,
                    _inspReasonTitle,
                    _inspReasonBody,
                    shaCaption,
                    _inspHashBox,
                    _copyHashBtn,
                    actionBtnsWrap
                }
            };

            _inspectorCard = new Border
            {
                MinWidth = 320,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Child = UiFactory.ApplySmoothScroll(new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Content = inspectorStack
                })
            };
            Grid.SetColumn(_inspectorCard, 2);

            workspaceGrid.Children.Add(_listContainer);
            workspaceGrid.Children.Add(_inspectorCard);
            Grid.SetRow(workspaceGrid, 4);

            rootGrid.Children.Add(headerStack);
            rootGrid.Children.Add(toolbarGrid);
            rootGrid.Children.Add(_progressCard);
            rootGrid.Children.Add(tabsBarGrid);
            rootGrid.Children.Add(workspaceGrid);

            Content = rootGrid;
            ApplyTheme(ThemeManager.Current);
            UpdateInspector(null);
        }

        private TextBlock MakeMetaCaption(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _metaLabels.Add(tb);
            return tb;
        }

        private StackPanel BuildKeyValBlock(string label, TextBlock valBlock)
        {
            return new StackPanel
            {
                Spacing = 2,
                Children = { MakeMetaCaption(label), valBlock }
            };
        }

        private void SwitchFilterTab(string tabKey)
        {
            _activeFilterTab = tabKey;
            _tabAllFiles.IsSelected = tabKey == "All";
            _tabRisks.IsSelected = tabKey == "Risks";
            _tabActions.IsSelected = tabKey == "Actions";
            RebuildVisibleList();
        }

        public void StartModeScan(ScanModeType mode)
        {
            if (_isScanning) return;
            List<string> targets = mode == ScanModeType.Deep
                ? _scanner.GetDeepScanTargets()
                : _scanner.GetQuickScanTargets();
            ExecuteScan(mode, targets);
        }

        /// <summary>Proof/screenshot hook: Quick/Deep scan of one folder.</summary>
        public void StartProofScan(ScanModeType mode, string targetPath)
        {
            if (_isScanning || string.IsNullOrWhiteSpace(targetPath)) return;
            ExecuteScan(mode, new[] { targetPath });
        }

        public void StartCustomScan(string targetPath)
        {
            if (_isScanning || string.IsNullOrWhiteSpace(targetPath)) return;
            ScanModeType mode = File.Exists(targetPath) ? ScanModeType.SingleFile : ScanModeType.Custom;
            ExecuteScan(mode, new[] { targetPath });
        }

        private async Task PromptFolderScanAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFolder> folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select folder or drive to scan",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                string? path = folders[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    StartCustomScan(path);
                }
            }
        }

        private async Task PromptFileScanAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select file to inspect heuristically",
                AllowMultiple = false
            });

            if (files.Count > 0)
            {
                string? path = files[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    StartCustomScan(path);
                }
            }
        }

        private async void ExecuteScan(ScanModeType mode, IEnumerable<string> targets)
        {
            if (_isScanning) return;

            _isScanning = true;
            _cts = new CancellationTokenSource();
            _allRecords.Clear();
            _renderedRows.Clear();
            _rowsPanel.Children.Clear();
            _selectedRecord = null;
            UpdateInspector(null);

            _totalInspectedCounter = 0;
            _cleanCounter = 0;
            _riskCounter = 0;
            _actionCounter = 0;
            RefreshTabCounts();
            UpdateEmptyState();

            SetScanningButtons(true);
            _progressBar.IsIndeterminate = true;
            StatusMessageChanged?.Invoke(this, $"Scanning ({mode})...");

            var progress = new Progress<ScanProgress>(p =>
            {
                _totalInspectedCounter = p.FilesScanned;
                _cleanCounter = p.CleanCount;
                _riskCounter = p.FindingsCount;
                _actionCounter = p.TrustedOrQuarantinedCount;

                _scanStateText.Text = $"Scanning ({mode}) — {p.FilesScanned:N0} files inspected in {p.ElapsedSeconds:F1}s";
                _scanCountsText.Text = $"{p.CleanCount:N0} clean · {p.FindingsCount:N0} threats · {p.TrustedOrQuarantinedCount:N0} isolated/trusted";
                _currentFileText.Text = p.CurrentFile;

                if (p.RecentBatch != null && p.RecentBatch.Count > 0)
                {
                    foreach (InspectedFileRecord rec in p.RecentBatch)
                    {
                        if (rec.Outcome == InspectedFileOutcome.RiskDetected)
                        {
                            _allRecords.Insert(0, rec);
                        }
                        else
                        {
                            _allRecords.Add(rec);
                        }

                        // During the scan keep row creation light so the UI
                        // stays responsive on fast parallel scans; the full
                        // list is rebuilt when the scan completes.
                        bool risk = rec.Outcome == InspectedFileOutcome.RiskDetected;
                        if (MatchesActiveFilter(rec) && _renderedRows.Count < MaxRenderedRows &&
                            (risk || _renderedRows.Count < 80))
                        {
                            AppendRowControl(rec, insertAtTop: risk);
                        }
                    }
                    UpdateEmptyState();
                }

                RefreshTabCounts();
                LiveStatsUpdated?.Invoke(this, (p.FilesScanned, p.FindingsCount, p.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"Scanning: {p.FilesScanned:N0} files ({p.FindingsCount} threats)");
            });

            try
            {
                ScanSummary summary = await _scanner.RunScanAsync(mode, targets, progress, _cts.Token);

                // Ensure authoritative sync of all records (risks sorted to top)
                _allRecords.Clear();
                foreach (InspectedFileRecord rec in summary.InspectedFiles)
                {
                    if (rec.Outcome == InspectedFileOutcome.RiskDetected)
                        _allRecords.Insert(0, rec);
                    else
                        _allRecords.Add(rec);
                }

                _totalInspectedCounter = summary.FilesScanned;
                _cleanCounter = summary.CleanFilesCount;
                _riskCounter = summary.Findings.Count;
                _actionCounter = summary.TrustedFilesCount;
                RefreshTabCounts();

                // If risks were detected, focus the Detected Risks tab automatically; otherwise show All Scanned Files!
                if (summary.Findings.Count > 0)
                {
                    SwitchFilterTab("Risks");
                }
                else
                {
                    SwitchFilterTab("All");
                }

                if (_renderedRows.Count > 0)
                {
                    SelectRecord(_renderedRows[0].Record);
                }

                string stateTitle = summary.WasCancelled ? "Scan stopped" : "Scan complete";
                double rate = summary.Duration.TotalSeconds > 0.05 ? summary.FilesScanned / summary.Duration.TotalSeconds : summary.FilesScanned;
                _scanStateText.Text = $"{stateTitle} — {summary.FilesScanned:N0} files inspected in {summary.Duration.TotalSeconds:F1}s ({rate:F0} files/sec)";
                _scanCountsText.Text = $"{summary.CleanFilesCount:N0} clean · {summary.Findings.Count:N0} threats ({summary.CriticalCount} critical) · {summary.TrustedFilesCount:N0} isolated/trusted";
                _currentFileText.Text = summary.Findings.Count == 0
                    ? "Verified clean — 0 threats detected. Click any file below to inspect its path, binary format, entropy, and SHA-256."
                    : $"Action recommended — {summary.Findings.Count} threat(s) found. Review each one, then quarantine or trust it.";

                LiveStatsUpdated?.Invoke(this, (summary.FilesScanned, summary.Findings.Count, summary.CriticalCount));
                StatusMessageChanged?.Invoke(this, $"{stateTitle}: {summary.FilesScanned:N0} files scanned, {summary.Findings.Count} threat(s).");

                if (!summary.WasCancelled)
                {
                    if (summary.Findings.Count > 0)
                    {
                        _notifications?.Notify(
                            $"Scan Completed — {summary.Findings.Count} Threat(s) Found",
                            $"Inspected {summary.FilesScanned:N0} files in {summary.Duration.TotalSeconds:F1}s. Review Threats Found, then quarantine or trust each one.",
                            NotificationCategory.ScanEvent,
                            summary.CriticalCount > 0 ? NotificationTone.Danger : NotificationTone.Warning);
                    }
                    else
                    {
                        _notifications?.Notify(
                            "Scan Completed — System Clean",
                            $"Verified {summary.FilesScanned:N0} files in {summary.Duration.TotalSeconds:F1}s with 0 threats detected.",
                            NotificationCategory.ScanEvent,
                            NotificationTone.Success);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _scanStateText.Text = "Scan stopped by user.";
                StatusMessageChanged?.Invoke(this, "Scan stopped.");
            }
            catch (Exception ex)
            {
                _scanStateText.Text = $"Scan error: {ex.Message}";
                StatusMessageChanged?.Invoke(this, "Ready.");
            }
            finally
            {
                _progressBar.IsIndeterminate = false;
                _progressBar.Value = 100;
                SetScanningButtons(false);
                _cts?.Dispose();
                _cts = null;
                _isScanning = false;
            }
        }

        private void SetScanningButtons(bool scanning)
        {
            _quickBtn.IsActionEnabled = !scanning;
            _deepBtn.IsActionEnabled = !scanning;
            _folderBtn.IsActionEnabled = !scanning;
            _fileBtn.IsActionEnabled = !scanning;
            _stopBtn.IsActionEnabled = scanning;
            _stopBtn.IsVisible = scanning; // gone when no scan is running
        }

        private void RefreshTabCounts()
        {
            int risks = 0;
            int actions = 0;
            foreach (InspectedFileRecord r in _allRecords)
            {
                if (r.Outcome == InspectedFileOutcome.RiskDetected) risks++;
                else if (r.Outcome == InspectedFileOutcome.Quarantined || r.Outcome == InspectedFileOutcome.TrustedAllowlist) actions++;
            }

            _tabAllFiles.SetCount(Math.Max(_totalInspectedCounter, _allRecords.Count));
            _tabRisks.SetCount(Math.Max(_riskCounter, risks));
            _tabActions.SetCount(Math.Max(_actionCounter, actions));
        }

        private bool MatchesActiveFilter(InspectedFileRecord rec)
        {
            bool tabMatch = _activeFilterTab switch
            {
                "Risks" => rec.Outcome == InspectedFileOutcome.RiskDetected,
                "Actions" => rec.Outcome == InspectedFileOutcome.Quarantined || rec.Outcome == InspectedFileOutcome.TrustedAllowlist,
                _ => true
            };

            if (!tabMatch) return false;

            string q = (_searchBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(q)) return true;

            return rec.FileName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   rec.FilePath.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   rec.RuleName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   rec.FileCategory.Contains(q, StringComparison.OrdinalIgnoreCase);
        }

        private void RebuildVisibleList()
        {
            _renderedRows.Clear();
            _rowsPanel.Children.Clear();

            foreach (InspectedFileRecord rec in _allRecords)
            {
                if (!MatchesActiveFilter(rec)) continue;
                AppendRowControl(rec, insertAtTop: false);
                if (_renderedRows.Count >= MaxRenderedRows) break;
            }

            UpdateEmptyState();

            if (_selectedRecord != null)
            {
                foreach (FileRowControl r in _renderedRows)
                {
                    r.SetSelected(ReferenceEquals(r.Record, _selectedRecord));
                }
            }
            else if (_renderedRows.Count > 0)
            {
                SelectRecord(_renderedRows[0].Record);
            }
        }

        private void UpdateEmptyState()
        {
            bool empty = _renderedRows.Count == 0;
            _emptyStatePanel.IsVisible = empty;
            if (!empty) return;

            if (_allRecords.Count == 0)
            {
                _emptyTitle.Text = "No files scanned yet";
                _emptySub.Text = "Click Quick Scan, Deep Scan, Scan Folder, or Scan File above to inspect files with full path and risk analysis.";
            }
            else if (_activeFilterTab == "Risks")
            {
                _emptyTitle.Text = "No threats found — clean files stay clean.";
                _emptySub.Text = $"All {_totalInspectedCounter:N0} inspected files passed offline heuristic & signature checks. Switch to 'All Scanned Files' to browse every verified file.";
            }
            else if (_activeFilterTab == "Actions")
            {
                _emptyTitle.Text = "No quarantined or trusted files in this session";
                _emptySub.Text = "Files you isolate into Quarantine or mark as Trusted SHA-256 appear here with their action audit trail.";
            }
            else
            {
                _emptyTitle.Text = "No scanned files match your filter";
                _emptySub.Text = "Clear the search box above to see all inspected files.";
            }
        }

        private void AppendRowControl(InspectedFileRecord rec, bool insertAtTop)
        {
            var row = new FileRowControl(rec);
            row.Clicked += (_, clickedRec) => SelectRecord(clickedRec);
            row.SetSelected(ReferenceEquals(rec, _selectedRecord));

            if (insertAtTop)
            {
                _renderedRows.Insert(0, row);
                _rowsPanel.Children.Insert(0, row);
            }
            else
            {
                _renderedRows.Add(row);
                _rowsPanel.Children.Add(row);
            }
        }

        private void SelectRecord(InspectedFileRecord rec)
        {
            _selectedRecord = rec;
            foreach (FileRowControl row in _renderedRows)
            {
                row.SetSelected(ReferenceEquals(row.Record, rec));
            }

            // Compute SHA-256 lazily when user clicks a clean file that wasn't hashed during fast scan
            if (string.IsNullOrEmpty(rec.Sha256) && File.Exists(rec.FilePath) && rec.FileSizeBytes <= 64 * 1024 * 1024)
            {
                rec.Sha256 = DefinitionsService.ComputeFileSha256(rec.FilePath);
            }

            UpdateInspector(rec);
        }

        private void UpdateInspector(InspectedFileRecord? rec)
        {
            ThemePalette p = ThemeManager.Current;

            if (rec == null)
            {
                _inspBanner.Background = p.SurfaceAltBrush;
                _inspBanner.BorderBrush = p.BorderBrush;
                _inspIconBox.Background = new SolidColorBrush(Color.FromArgb(38, p.Accent.R, p.Accent.G, p.Accent.B));
                _inspRiskIcon.Data = StreamGeometry.Parse(SvgIcons.ShieldCheck);
                _inspRiskIcon.Foreground = p.AccentBrush;
                _inspRiskTitle.Text = "FILE & RISK INSPECTOR";
                _inspRuleSub.Text = "Select any file in the list to view full details";

                _inspActionBox.Background = p.SurfaceAltBrush;
                _inspActionBox.BorderBrush = p.BorderBrush;
                _inspActionValue.Text = "Read-only offline inspection — original files are never altered unless you quarantine them.";

                _inspFileNameVal.Text = "—";
                _inspFormatVal.Text = "—";
                _inspSizeDateVal.Text = "—";
                _inspFullPathText.Text = "No file selected.";
                _inspReasonBody.Text = "Click any row in All Scanned Files, Threats Found, or Quarantined & Trusted to inspect its binary header format, SHA-256, and risk score.";
                _inspShaText.Text = "—";

                _quarantineBtn.IsActionEnabled = false;
                _trustBtn.IsActionEnabled = false;
                _copyPathBtn.IsActionEnabled = false;
                _revealFileBtn.IsActionEnabled = false;
                _copyHashBtn.IsActionEnabled = false;
                return;
            }

            (Color tone, string iconSvg, string headline) = GetVisualTone(rec, p);

            _inspBanner.Background = new SolidColorBrush(Color.FromArgb(30, tone.R, tone.G, tone.B));
            _inspBanner.BorderBrush = new SolidColorBrush(Color.FromArgb(120, tone.R, tone.G, tone.B));
            _inspIconBox.Background = new SolidColorBrush(Color.FromArgb(52, tone.R, tone.G, tone.B));
            _inspRiskIcon.Data = StreamGeometry.Parse(iconSvg);
            _inspRiskIcon.Foreground = new SolidColorBrush(tone);
            _inspRiskTitle.Text = headline;
            _inspRuleSub.Text = string.IsNullOrEmpty(rec.RuleId) ? rec.RuleName : $"{rec.ThreatCategory} · {rec.RuleName} ({rec.RuleId})";

            _inspActionBox.Background = p.SurfaceAltBrush;
            _inspActionBox.BorderBrush = p.BorderBrush;
            _inspActionValue.Text = rec.ActionTaken;

            _inspFileNameVal.Text = rec.FileName;
            _inspFormatVal.Text = $"{rec.FileCategory} · {rec.BinaryFormat}";
            _inspSizeDateVal.Text = $"{InspectedFileRecord.FormatBytes(rec.FileSizeBytes)} · Modified {rec.LastModifiedLocal:yyyy-MM-dd HH:mm}";
            _inspFullPathText.Text = rec.FilePath;
            _inspReasonBody.Text = rec.Reason;

            _inspShaText.Text = string.IsNullOrEmpty(rec.Sha256) ? "Not available (file > 64 MB or locked)" : rec.Sha256;

            bool existsOnDisk = File.Exists(rec.FilePath);
            _quarantineBtn.IsActionEnabled = existsOnDisk && rec.Outcome != InspectedFileOutcome.Quarantined;
            _trustBtn.IsActionEnabled = !string.IsNullOrEmpty(rec.Sha256) && rec.Outcome != InspectedFileOutcome.TrustedAllowlist;
            _copyPathBtn.IsActionEnabled = true;
            _revealFileBtn.IsActionEnabled = existsOnDisk || Directory.Exists(rec.DirectoryPath);
            _copyHashBtn.IsActionEnabled = !string.IsNullOrEmpty(rec.Sha256);
        }

        private static (Color Tone, string IconSvg, string Headline) GetVisualTone(InspectedFileRecord rec, ThemePalette p)
        {
            if (rec.Outcome == InspectedFileOutcome.Quarantined)
            {
                return (p.AccentSecondary, SvgIcons.Quarantine, "QUARANTINED IN VAULT");
            }
            if (rec.Outcome == InspectedFileOutcome.TrustedAllowlist)
            {
                return (p.Accent, SvgIcons.ShieldCheck, "TRUSTED SHA-256 ALLOWLIST");
            }
            if (rec.Outcome == InspectedFileOutcome.RiskDetected && rec.Severity.HasValue)
            {
                return rec.Severity.Value switch
                {
                    ThreatSeverity.Critical => (p.Danger, SvgIcons.ShieldAlert, $"CRITICAL RISK · {rec.RiskScore}/100"),
                    ThreatSeverity.High => (Color.FromRgb(255, 114, 76), SvgIcons.ShieldAlert, $"HIGH RISK · {rec.RiskScore}/100"),
                    ThreatSeverity.Medium => (p.Warning, SvgIcons.WarningTriangle, $"MEDIUM RISK · {rec.RiskScore}/100"),
                    _ => (p.Accent, SvgIcons.WarningTriangle, $"LOW RISK · {rec.RiskScore}/100")
                };
            }
            return (p.Success, SvgIcons.ShieldCheck, "VERIFIED CLEAN · 0/100");
        }

        private async Task QuarantineSelectedAsync()
        {
            if (_selectedRecord == null) return;

            bool confirm = await ModalDialog.ShowConfirmAsync(
                OwnerWindow,
                "Isolate File in Quarantine Vault",
                $"Move '{_selectedRecord.FileName}' from:\n{_selectedRecord.FilePath}\n\ninto SentinelScan's encrypted .qvault container? You can restore it anytime from the Quarantine tab.",
                "Quarantine File");

            if (!confirm) return;

            ThreatSeverity sev = _selectedRecord.Severity ?? ThreatSeverity.Medium;
            string label = string.IsNullOrWhiteSpace(_selectedRecord.RuleName) || _selectedRecord.RuleName == "Verified Clean"
                ? "Manual.UserIsolated"
                : _selectedRecord.RuleName;

            _quarantine.QuarantineFile(_selectedRecord.FilePath, label, sev, out string? err);
            if (!string.IsNullOrEmpty(err))
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Quarantine Failed", err);
                return;
            }

            if (_selectedRecord.LinkedFinding != null)
            {
                _selectedRecord.LinkedFinding.Quarantined = true;
                _riskCounter = Math.Max(0, _riskCounter - 1);
            }

            _selectedRecord.Outcome = InspectedFileOutcome.Quarantined;
            _selectedRecord.ActionTaken = "Isolated in encrypted Quarantine Vault (.qvault) · Removed from active path";
            _actionCounter++;

            RefreshTabCounts();
            RebuildVisibleList();
            UpdateInspector(_selectedRecord);
            StatusMessageChanged?.Invoke(this, $"Isolated '{_selectedRecord.FileName}' into Quarantine Vault.");
        }

        private async Task TrustSelectedAsync()
        {
            if (_selectedRecord == null || string.IsNullOrEmpty(_selectedRecord.Sha256)) return;

            if (_definitions.AddAllowlistHash(_selectedRecord.Sha256))
            {
                if (_selectedRecord.Outcome == InspectedFileOutcome.RiskDetected)
                {
                    _riskCounter = Math.Max(0, _riskCounter - 1);
                }

                _selectedRecord.Outcome = InspectedFileOutcome.TrustedAllowlist;
                _selectedRecord.Severity = null;
                _selectedRecord.RiskScore = 0;
                _selectedRecord.RuleName = "Trusted SHA-256 Signature";
                _selectedRecord.ActionTaken = "Allowed · Added SHA-256 to local Trusted Allowlist (file untouched)";
                _actionCounter++;

                RefreshTabCounts();
                RebuildVisibleList();
                UpdateInspector(_selectedRecord);
                StatusMessageChanged?.Invoke(this, $"Trusted SHA-256 {_selectedRecord.Sha256.Substring(0, 12)}... in local allowlist.");
            }
            else
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "SentinelScan", "This SHA-256 hash is already in your Trusted Allowlist.");
            }
        }

        private async Task CopySelectedPathAsync()
        {
            if (_selectedRecord == null) return;
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top?.Clipboard != null)
            {
                await top.Clipboard.SetTextAsync(_selectedRecord.FilePath);
                StatusMessageChanged?.Invoke(this, "Copied full file path to clipboard.");
            }
        }

        private async Task CopySelectedHashAsync()
        {
            if (_selectedRecord == null || string.IsNullOrEmpty(_selectedRecord.Sha256)) return;
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top?.Clipboard != null)
            {
                await top.Clipboard.SetTextAsync(_selectedRecord.Sha256);
                StatusMessageChanged?.Invoke(this, "Copied SHA-256 digest to clipboard.");
            }
        }

        private void RevealSelected()
        {
            if (_selectedRecord == null) return;
            if (File.Exists(_selectedRecord.FilePath))
            {
                PlatformShellHelper.RevealFile(_selectedRecord.FilePath);
            }
            else if (Directory.Exists(_selectedRecord.DirectoryPath))
            {
                PlatformShellHelper.OpenPathOrUrl(_selectedRecord.DirectoryPath);
            }
        }

        private async Task ExportReportAsync()
        {
            TopLevel? top = TopLevel.GetTopLevel(this);
            if (top == null) return;

            IStorageFile? saveFile = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export Heuristic Scan Report",
                SuggestedFileName = $"SentinelScan_Report_{DateTime.Now:yyyyMMdd_HHmmss}.json",
                DefaultExtension = "json",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("JSON Report") { Patterns = new[] { "*.json" } },
                    new FilePickerFileType("Text Report") { Patterns = new[] { "*.txt" } }
                }
            });

            string? outPath = saveFile?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(outPath)) return;

            try
            {
                if (outPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"SentinelScan v{UpdateCheckerService.CurrentVersionString} — Forensic File & Risk Report");
                    sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"Inspected Records: {_allRecords.Count}");
                    sb.AppendLine(new string('-', 78));
                    foreach (InspectedFileRecord r in _allRecords)
                    {
                        sb.AppendLine($"[{r.Outcome}] {r.FileName} ({r.BinaryFormat}, {InspectedFileRecord.FormatBytes(r.FileSizeBytes)})");
                        sb.AppendLine($"  Path:    {r.FilePath}");
                        sb.AppendLine($"  Action:  {r.ActionTaken}");
                        sb.AppendLine($"  Category: {r.ThreatCategory} | Rule: {r.RuleName} | Entropy: {r.Entropy:F2}");
                        if (!string.IsNullOrEmpty(r.Sha256)) sb.AppendLine($"  SHA-256: {r.Sha256}");
                        sb.AppendLine($"  Detail:  {r.Reason}");
                        sb.AppendLine();
                    }
                    await File.WriteAllTextAsync(outPath, sb.ToString());
                }
                else
                {
                    string json = JsonSerializer.Serialize(_allRecords, new JsonSerializerOptions { WriteIndented = true });
                    await File.WriteAllTextAsync(outPath, json);
                }

                StatusMessageChanged?.Invoke(this, $"Exported forensic scan report to {Path.GetFileName(outPath)}.");
            }
            catch (Exception ex)
            {
                await ModalDialog.ShowInfoAsync(OwnerWindow, "Export Error", ex.Message);
            }
        }

        public override void ApplyTheme(ThemePalette p)
        {
            _titleBlock.Foreground = p.TextPrimaryBrush;
            _subtitleBlock.Foreground = p.TextMutedBrush;

            _searchBox.Background = p.SurfaceBrush;
            _searchBox.BorderBrush = p.BorderBrush;
            _searchBox.Foreground = p.TextPrimaryBrush;

            _progressCard.Background = p.SurfaceBrush;
            _progressCard.BorderBrush = p.BorderBrush;
            _scanStateText.Foreground = p.TextPrimaryBrush;
            _scanCountsText.Foreground = p.AccentBrush;
            _currentFileText.Foreground = p.TextMutedBrush;
            _progressBar.Foreground = p.AccentBrush;

            _quickBtn.RefreshColors();
            _deepBtn.RefreshColors();
            _folderBtn.RefreshColors();
            _fileBtn.RefreshColors();
            _stopBtn.RefreshColors();
            _exportBtn.RefreshColors();

            _tabAllFiles.RefreshAppearance();
            _tabRisks.RefreshAppearance();
            _tabActions.RefreshAppearance();

            _listContainer.Background = p.SurfaceBrush;
            _listContainer.BorderBrush = p.BorderBrush;
            _listHeaderBar.Background = p.SurfaceAltBrush;
            _listHeaderBar.BorderBrush = p.BorderBrush;
            _listHeaderLeft.Foreground = p.TextMutedBrush;
            _listHeaderRight.Foreground = p.TextMutedBrush;

            _emptyIcon.Foreground = p.TextMutedBrush;
            _emptyTitle.Foreground = p.TextPrimaryBrush;
            _emptySub.Foreground = p.TextMutedBrush;

            foreach (FileRowControl r in _renderedRows)
            {
                r.ApplyTheme(p);
            }

            _inspectorCard.Background = p.SurfaceBrush;
            _inspectorCard.BorderBrush = p.BorderBrush;
            _inspRiskTitle.Foreground = p.TextPrimaryBrush;
            _inspRuleSub.Foreground = p.TextMutedBrush;
            _inspActionValue.Foreground = p.TextPrimaryBrush;
            _inspFileNameVal.Foreground = p.TextPrimaryBrush;
            _inspFormatVal.Foreground = p.TextSecondaryBrush;
            _inspSizeDateVal.Foreground = p.TextSecondaryBrush;

            _inspPathBox.Background = p.SurfaceAltBrush;
            _inspPathBox.BorderBrush = p.BorderBrush;
            _inspFullPathText.Foreground = p.TextSecondaryBrush;

            _inspReasonBody.Foreground = p.TextSecondaryBrush;

            _inspHashBox.Background = p.SurfaceAltBrush;
            _inspHashBox.BorderBrush = p.BorderBrush;
            _inspShaText.Foreground = p.TextSecondaryBrush;

            foreach (TextBlock lbl in _metaLabels)
            {
                lbl.Foreground = p.TextMutedBrush;
            }

            _copyPathBtn.RefreshColors();
            _revealFileBtn.RefreshColors();
            _copyHashBtn.RefreshColors();
            _quarantineBtn.RefreshColors();
            _trustBtn.RefreshColors();

            UpdateInspector(_selectedRecord);
        }

        private sealed class FileRowControl : Border
        {
            public InspectedFileRecord Record { get; }
            private readonly Border _shieldBox;
            private readonly PathIcon _shieldIcon;
            private readonly PathIcon _fileCatIcon;
            private readonly TextBlock _fileNameBlock;
            private readonly Border _metaChip;
            private readonly TextBlock _metaChipText;
            private readonly TextBlock _fullPathBlock;
            private readonly TextBlock _actionNoteBlock;
            private readonly Border _badgePill;
            private readonly TextBlock _badgeText;
            private bool _isSelected;
            private bool _isHovered;

            public event EventHandler<InspectedFileRecord>? Clicked;

            public FileRowControl(InspectedFileRecord record)
            {
                Record = record;
                BorderThickness = new Thickness(0, 0, 0, 1);
                Padding = new Thickness(14, 10);
                Cursor = new Cursor(StandardCursorType.Hand);
                Transitions = new Transitions
                {
                    new BrushTransition
                    {
                        Property = Border.BackgroundProperty,
                        Duration = TimeSpan.FromMilliseconds(130),
                        Easing = new CubicEaseOut()
                    }
                };

                var grid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
                };

                _shieldIcon = SvgIcons.Create(SvgIcons.ShieldCheck, 17, Brushes.White);
                _shieldBox = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(9),
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _shieldIcon
                };
                Grid.SetColumn(_shieldBox, 0);

                // Middle two-line stack: File Name + Format/Size chip on Line 1, Full Path + What It Did on Line 2
                var topLine = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _fileCatIcon = SvgIcons.Create(SvgIcons.GetIconForCategory(record.FileCategory), 13.5, Brushes.White);
                _fileNameBlock = new TextBlock
                {
                    Text = record.FileName,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 340,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                _metaChipText = new TextBlock
                {
                    Text = $"{record.FileCategory} · {InspectedFileRecord.FormatBytes(record.FileSizeBytes)}",
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _metaChip = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1.5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _metaChipText
                };
                topLine.Children.Add(_fileCatIcon);
                topLine.Children.Add(_fileNameBlock);
                topLine.Children.Add(_metaChip);

                _fullPathBlock = new TextBlock
                {
                    Text = record.FilePath,
                    FontSize = 11.5,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                ToolTip.SetTip(_fullPathBlock, record.FilePath);

                _actionNoteBlock = new TextBlock
                {
                    Text = record.Outcome == InspectedFileOutcome.RiskDetected
                        ? $"{record.RuleName} — {record.ActionTaken}"
                        : record.ActionTaken,
                    FontSize = 11,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                var centerCol = new StackPanel
                {
                    Spacing = 2.5,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { topLine, _fullPathBlock, _actionNoteBlock }
                };
                Grid.SetColumn(centerCol, 1);

                _badgeText = new TextBlock
                {
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _badgePill = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 4),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _badgeText
                };
                Grid.SetColumn(_badgePill, 2);

                grid.Children.Add(_shieldBox);
                grid.Children.Add(centerCol);
                grid.Children.Add(_badgePill);
                Child = grid;

                UiSafeClick.Attach(
                    this,
                    (hovered, _) =>
                    {
                        _isHovered = hovered;
                        ApplyTheme(ThemeManager.Current);
                    },
                    _ => Clicked?.Invoke(this, Record));

                ApplyTheme(ThemeManager.Current);
            }

            public void SetSelected(bool selected)
            {
                _isSelected = selected;
                ApplyTheme(ThemeManager.Current);
            }

            public void ApplyTheme(ThemePalette p)
            {
                BorderBrush = p.BorderBrush;

                (Color tone, string iconSvg, _) = GetVisualTone(Record, p);
                string badgeLabel = Record.Outcome switch
                {
                    InspectedFileOutcome.Quarantined => "QUARANTINED",
                    InspectedFileOutcome.TrustedAllowlist => "TRUSTED",
                    InspectedFileOutcome.RiskDetected => $"{(Record.Severity?.ToString() ?? "RISK").ToUpperInvariant()} · {Record.RiskScore}",
                    _ => "CLEAN · SAFE"
                };

                _shieldBox.Background = new SolidColorBrush(Color.FromArgb(38, tone.R, tone.G, tone.B));
                _shieldIcon.Data = StreamGeometry.Parse(iconSvg);
                _shieldIcon.Foreground = new SolidColorBrush(tone);

                _fileCatIcon.Foreground = p.TextMutedBrush;
                _fileNameBlock.Foreground = p.TextPrimaryBrush;
                _metaChip.Background = p.SurfaceAltBrush;
                _metaChipText.Foreground = p.TextMutedBrush;
                _fullPathBlock.Foreground = p.TextSecondaryBrush;
                _actionNoteBlock.Foreground = Record.Outcome == InspectedFileOutcome.RiskDetected
                    ? new SolidColorBrush(tone)
                    : p.TextMutedBrush;

                _badgePill.Background = new SolidColorBrush(Color.FromArgb(34, tone.R, tone.G, tone.B));
                _badgePill.BorderBrush = new SolidColorBrush(Color.FromArgb(95, tone.R, tone.G, tone.B));
                _badgeText.Text = badgeLabel;
                _badgeText.Foreground = new SolidColorBrush(tone);

                if (_isSelected)
                {
                    Background = new SolidColorBrush(Color.FromArgb(46, p.Accent.R, p.Accent.G, p.Accent.B));
                }
                else if (_isHovered)
                {
                    Background = p.SurfaceAltBrush;
                }
                else
                {
                    Background = Brushes.Transparent;
                }
            }
        }
    }
}
