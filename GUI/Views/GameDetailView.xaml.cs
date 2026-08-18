using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using Lizard.ManagedTools;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher.Services;

namespace LizardLauncher.Views;

public partial class GameDetailView : System.Windows.Controls.UserControl
{
    private enum ExplorerMemberFilter
    {
        All,
        Functions,
        Fields,
    }

    public ILauncherShell? Shell { get; set; }

    private GameCandidate? _game;
    private const int LogTailMaxBytes = 384000;

    private ObservableCollection<LizardHookConfigEntry>? _hookModels;
    private LizardHookConfigEntry? _hookBeingEdited;

    private bool _suppressHookRawUi;

    private bool _suppressSignatureCombo;

    private bool _suppressQuietLaunchPersist;
    private bool _suppressConfigAutomationActions;
    private DateTime _hooksFileLastWriteUtc = DateTime.MinValue;
    private readonly DispatcherTimer _configAutoSaveDebounceTimer;
    private readonly DispatcherTimer _configAutoReloadTimer;

    private readonly ObservableCollection<ExplorerHitRowViewModel> _explorerHitRows = new();
    private readonly List<MetadataExplorerHitDto> _explorerHitBank = new();
    private readonly List<MetadataExplorerHitDto> _explorerFilteredHitBank = new();
    private ExplorerMemberFilter _explorerMemberFilter = ExplorerMemberFilter.All;
    private string _explorerReturnTypeFilter = "";
    private int _explorerPageSize = 5;
    private const int ExplorerPageSizeMin = 1;
    private const int ExplorerPageSizeMax = 100;
    private const int ExplorerResultBankCap = 2000;
    private int _explorerPageIndex;
    private bool _explorerLastBrowseMode;
    private bool _explorerSearchInProgress;
    private bool _explorerDidInitialPopulate;
    private ObservableCollection<LizardHookConfigEntry>? _hookModelsObserved;

    public GameDetailView()
    {
        InitializeComponent();
        ExplorerHitsList.ItemsSource = _explorerHitRows;
        Resources["ExplorerConfigToggleTip"] = Ui.T("Explorer.ConfigToggleHint");
        ExplorerPerPageBox.Text = _explorerPageSize.ToString(CultureInfo.InvariantCulture);
        ExplorerPageJumpBox.Text = "1";
        PopulateExplorerMemberFilterItems();

        _configAutoSaveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _configAutoSaveDebounceTimer.Tick += ConfigAutoSaveDebounceTimer_Tick;
        _configAutoReloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _configAutoReloadTimer.Tick += ConfigAutoReloadTimer_Tick;

        HookDisplayNameBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookParamCountBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookReturnLiteralBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookLogLineBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookFieldValueBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookFieldIntervalBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookFieldInstancePtrBox.TextChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookEnabledCheck.Checked += (_, _) => ScheduleAutoSaveFromUiChange();
        HookEnabledCheck.Unchecked += (_, _) => ScheduleAutoSaveFromUiChange();
        HookSignatureCombo.SelectionChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookFieldTypeCombo.SelectionChanged += (_, _) => ScheduleAutoSaveFromUiChange();
        HookFieldUpdateCombo.SelectionChanged += (_, _) => ScheduleAutoSaveFromUiChange();
    }

    private static string GameDir(GameCandidate g) =>
        Path.GetDirectoryName(g.ExePath) ?? g.GameRoot;

    private static string SessionPathFor(GameCandidate g) =>
        Path.Combine(GameDir(g), "LizardSession.log");

    private static string HooksPathFor(GameCandidate g) =>
        Path.Combine(GameDir(g), "LizardHooks.txt");

    private string HooksPath => HooksPathFor(_game!);
    private string SessionLogPath => SessionPathFor(_game!);

    public void Configure(GameCandidate game)
    {
        _game = game;
        _explorerHitBank.Clear();
        _explorerFilteredHitBank.Clear();
        _explorerPageIndex = 0;
        _explorerPageSize = 5;
        _explorerHitRows.Clear();
        _explorerDidInitialPopulate = false;
        _explorerReturnTypeFilter = "";
        ExplorerPagerNavRow.Visibility = Visibility.Collapsed;
        ExplorerBusyHost.Visibility = Visibility.Collapsed;
        ExplorerBusyBar.IsIndeterminate = false;
        ExplorerStatusText.Text = "";
        ExplorerPerPageBox.Text = _explorerPageSize.ToString(CultureInfo.InvariantCulture);
        ExplorerPageJumpBox.Text = "1";
        ExplorerReturnTypeFilterBox.Text = "";
        ApplyUiStrings();
        SyncQuietLaunchCheckFromSettings();
        RefreshSummaryFields();
        RefreshLogs();
        ReloadConfigFromDisk(silent: true);
    }

    public void RefreshFromShell()
    {
        if (_game == null)
            return;

        var g = Shell?.Games.FirstOrDefault(x =>
            x.GameRoot.Equals(_game.GameRoot, StringComparison.OrdinalIgnoreCase));
        if (g != null)
            _game = g;
        RefreshSummaryFields();
    }

    public void ApplyUiStrings()
    {
        BackButton.Content = Ui.T("Btn.Back");
        QuietLaunchCheck.Content = Ui.T("Chk.QuietLaunch");
        CopyPathButton.Content = Ui.T("Btn.CopyPath");
        CopyPathButton.ToolTip = Ui.T("Btn.CopyPath.Tooltip");
        SummaryPathLabel.Text = Ui.T("Details.Folder");
        SummaryExeLabel.Text = Ui.T("Details.Exe");
        SummaryCompatLabel.Text = Ui.T("Details.Compat");
        InfoTab.Header = Ui.T("Tab.Info");
        ConfigTab.Header = Ui.T("Tab.Config");
        ExplorerTab.Header = Ui.T("Tab.Explorer");
        LogsTab.Header = Ui.T("Tab.Logs");
        RefreshLogsButton.Content = Ui.T("Btn.RefreshLogs");
        ClearLogsButton.Content = Ui.T("Btn.ClearLogs");
        OpenLogFolderButton.Content = Ui.T("Btn.OpenGameFolder");
        SaveConfigButton.Content = Ui.T("Btn.SaveConfig");
        ReloadConfigButton.Content = Ui.T("Btn.ReloadConfig");
        FillExampleButton.Content = Ui.T("Btn.FillFromExample");
        RemoveHookButton.Content = Ui.T("Btn.RemoveConfigHook");
        ConfigRawModeCheck.Content = Ui.T("Config.EditAsPlainText");
        UpdateHookEditorHintText();
        HookNativeCaptionLabel.Text = Ui.T("Config.Field.NativeSymbol");
        HookDisplayNameCaptionLabel.Text = Ui.T("Config.Field.DisplayName");
        HookSignatureCaptionLabel.Text = Ui.T("Config.Field.SignatureKind");
        HookParamCountCaptionLabel.Text = Ui.T("Config.Field.ParamCount");
        HookLogLineCaptionLabel.Text = Ui.T("Config.Field.LogLine");
        HookEnabledCheck.Content = Ui.T("Config.EnabledOnStartLabel");
        HookReturnCaptionLabel.Text = Ui.T("Config.Field.ReturnLiteral");
        HookReturnHintText.Text = Ui.T("Config.Field.ReturnHint");
        HookFieldTypeCaptionLabel.Text = Ui.T("Config.Field.Type");
        HookFieldValueCaptionLabel.Text = Ui.T("Config.Field.Value");
        HookFieldUpdateCaptionLabel.Text = Ui.T("Config.Field.Update");
        HookFieldIntervalCaptionLabel.Text = Ui.T("Config.Field.IntervalMs");
        HookFieldInstancePtrCaptionLabel.Text = Ui.T("Config.Field.InstancePtr");

        ExplorerSearchButton.Content = Ui.T("Explorer.Search");
        ExplorerBridgeMissingText.Text = Ui.T("Explorer.BridgeMissing");
        ExplorerColReturn.Header = Ui.T("Explorer.Col.Return");
        ExplorerColMethod.Header = Ui.T("Explorer.Col.Method");
        ExplorerColParams.Header = Ui.T("Explorer.Col.Params");
        ExplorerColRva.Header = Ui.T("Explorer.Col.Rva");
        ExplorerPrevPageButton.Content = Ui.T("Explorer.Btn.PrevPage");
        ExplorerNextPageButton.Content = Ui.T("Explorer.Btn.NextPage");
        ExplorerPageJumpLabel.Text = Ui.T("Explorer.Label.Page");
        ExplorerPerPageLabel.Text = Ui.T("Explorer.Label.PerPage");
        ExplorerPageGoButton.Content = Ui.T("Explorer.Btn.GoPage");
        ExplorerPerPageApplyButton.Content = Ui.T("Explorer.Btn.ApplyPageSize");
        ExplorerMemberFilterLabel.Text = Ui.T("Explorer.Label.MemberFilter");
        ExplorerReturnTypeFilterLabel.Text = Ui.T("Explorer.Label.ReturnFilter");

        PopulateExplorerMemberFilterItems();

        Resources["ExplorerConfigToggleTip"] = Ui.T("Explorer.ConfigToggleHint");

        PopulateSignatureComboItems();
        PopulateFieldCombos();

        if (_game != null)
        {
            LogPathText.Text = SessionPathFor(_game);
            ConfigPathText.Text = HooksPathFor(_game);
        }

        SyncHeroModButton();
        if (_game != null)
            SyncLaunchCloseButton();

        RefreshExplorerUi();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
        ExplorerRefreshPagingInputState();
        UpdateRemoveHookButtonState();
    }

    private void PopulateExplorerMemberFilterItems()
    {
        ExplorerMemberFilterCombo.Items.Clear();
        ExplorerMemberFilterCombo.Items.Add(Ui.T("Explorer.Filter.All"));
        ExplorerMemberFilterCombo.Items.Add(Ui.T("Explorer.Filter.Functions"));
        ExplorerMemberFilterCombo.Items.Add(Ui.T("Explorer.Filter.Fields"));
        ExplorerMemberFilterCombo.SelectedIndex = (int)_explorerMemberFilter;
    }

    private void ApplyExplorerMemberFilter()
    {
        var returnTypeNeedle = _explorerReturnTypeFilter.Trim();
        _explorerFilteredHitBank.Clear();
        foreach (var h in _explorerHitBank)
        {
            bool isField = string.Equals(h.MemberKind, "field", StringComparison.OrdinalIgnoreCase);
            if (_explorerMemberFilter == ExplorerMemberFilter.Functions && isField)
                continue;
            if (_explorerMemberFilter == ExplorerMemberFilter.Fields && !isField)
                continue;
            if (!string.IsNullOrEmpty(returnTypeNeedle) &&
                (h.ReturnType?.Contains(returnTypeNeedle, StringComparison.OrdinalIgnoreCase) != true))
                continue;
            _explorerFilteredHitBank.Add(h);
        }
    }

    private void SyncLaunchCloseButton()
    {
        if (_game is not { } g)
            return;

        if (g.IsRunning)
        {
            LaunchGameButton.Content = Ui.T("Btn.CloseGame");
            LaunchGameButton.Style = (Style)FindResource("Ui.Button.Danger");
        }
        else
        {
            LaunchGameButton.Content = Ui.T("Btn.LaunchGame");
            LaunchGameButton.Style = (Style)FindResource("Ui.Button.LaunchHero");
        }
    }

    private void PopulateSignatureComboItems()
    {
        _suppressSignatureCombo = true;
        try
        {
            HookSignatureCombo.Items.Clear();
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolMethod"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThisMethod"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThisScenes"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThis4"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThis5"));
        }
        finally
        {
            _suppressSignatureCombo = false;
        }

        if (_hookBeingEdited != null)
            PushModelIntoEditors(_hookBeingEdited);
        else if (HooksListBox.SelectedItem is LizardHookConfigEntry sel)
            PushModelIntoEditors(sel);
    }

    private void PopulateFieldCombos()
    {
        HookFieldTypeCombo.Items.Clear();
        HookFieldTypeCombo.Items.Add("bool");
        HookFieldTypeCombo.Items.Add("int32");
        HookFieldTypeCombo.Items.Add("float");
        HookFieldTypeCombo.Items.Add("double");

        HookFieldUpdateCombo.Items.Clear();
        HookFieldUpdateCombo.Items.Add("once");
        HookFieldUpdateCombo.Items.Add("always");
    }

    private void RefreshSummaryFields()
    {
        if (_game is not { } g)
            return;

        GameTitleText.Text = g.IsRunning ? $"{g.Title} — {Ui.T("Game.Running")}" : g.Title;
        ChipSource.Text = g.SourceDisplay;
        ChipArch.Text = g.Architecture;
        ChipMeta.Text = g.IsIl2Cpp
            ? $"{Ui.T("Col.Meta")} {g.MetadataVersionDisplay}"
            : $"{Ui.T("Col.Runtime")}: {g.RuntimeDisplay}";
        ChipMod.Text = $"{Ui.T("Col.Mod")}: {g.LizardInstalledDisplay}";
        ChipModBorder.Style = (System.Windows.Style)FindResource(g.LizardFilesPresent ? "Ui.BadgeAccent" : "Ui.Badge");
        SummaryPathBox.Text = g.GameRoot;
        SummaryExeBox.Text = g.ExePath;
        SummaryCompatBox.Text =
            $"{g.CompatibilitySummary}\n{Ui.Format("Details.ProcessArch", g.Architecture)}\n" +
            (g.IsIl2Cpp ? Ui.T("Details.Il2Cpp") : Ui.T("Details.RuntimeMono"));
        QuietLaunchCheck.Visibility = g.IsRunning ? Visibility.Collapsed : Visibility.Visible;
        LaunchGameButton.IsEnabled =
            g.IsRunning || (!string.IsNullOrWhiteSpace(g.ExePath) && File.Exists(g.ExePath));
        SyncLaunchCloseButton();
        SyncHeroModButton();
        RefreshExplorerUi();
    }

    private void RefreshExplorerUi()
    {
        if (_game is not { } g)
        {
            ExplorerTab.Visibility = Visibility.Collapsed;
            return;
        }

        ExplorerTab.Visibility = Visibility.Visible;

        if (g.IsIl2Cpp)
        {
            ExplorerHintText.Text = Ui.Format("Explorer.Hint", ExplorerResultBankCap);
            string? payloadDir = Shell?.InstallService.GetNativePayloadFolderForLauncherProcess();
            string bridgePath = payloadDir != null
                ? Path.Combine(payloadDir, "LizardMetadataBridge.dll")
                : "";
            bool bridgeOk = !string.IsNullOrEmpty(bridgePath) && File.Exists(bridgePath);
            ExplorerBridgeMissingText.Visibility = bridgeOk ? Visibility.Collapsed : Visibility.Visible;
            ExplorerBridgeMissingText.Text = Ui.T("Explorer.BridgeMissing");
            ExplorerSearchButton.IsEnabled = bridgeOk && !string.IsNullOrEmpty(g.MetadataPath);
            ExplorerQueryBox.IsEnabled = bridgeOk;
        }
        else
        {
            ExplorerHintText.Text = Ui.Format("Explorer.Hint.Mono", ExplorerResultBankCap);
            ExplorerBridgeMissingText.Visibility = Visibility.Collapsed;
            bool managedOk = !string.IsNullOrEmpty(g.MonoManagedDirectory) &&
                               Directory.Exists(g.MonoManagedDirectory);
            ExplorerSearchButton.IsEnabled = managedOk;
            ExplorerQueryBox.IsEnabled = managedOk;
        }

        ExplorerRefreshPagingInputState();
    }

    private static string GameAssemblyPath(GameCandidate g) =>
        Path.Combine(g.GameRoot, "GameAssembly.dll");

    private void AssignHookModels(ObservableCollection<LizardHookConfigEntry>? next)
    {
        if (ReferenceEquals(_hookModelsObserved, next))
            return;

        if (_hookModelsObserved != null)
            _hookModelsObserved.CollectionChanged -= HookModels_CollectionChanged;

        _hookModelsObserved = next;
        _hookModels = next;

        if (next != null)
            next.CollectionChanged += HookModels_CollectionChanged;
    }

    private void HookModels_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        RefreshExplorerHitRowsConfig();

    private void RefreshExplorerHitRowsConfig()
    {
        foreach (var row in _explorerHitRows)
            row.RefreshConfigBindings();
    }

    private bool IsExplorerHookFullNameInConfig(string fullName)
    {
        if (string.IsNullOrEmpty(fullName) || _hookModels == null)
            return false;
        return _hookModels.Any(h => string.Equals(h.FullName, fullName, StringComparison.OrdinalIgnoreCase));
    }

    private bool EnsureVisualHooksForExplorerToggle(out string? errorMessage)
    {
        errorMessage = null;
        if (ConfigRawModeCheck.IsChecked == true)
        {
            var stripped = LizardHooksConfigParser.StripLeadingUtf8Bom(ConfigEditorBox.Text ?? "");
            if (!string.IsNullOrWhiteSpace(stripped))
            {
                errorMessage = Ui.T("Explorer.ConfigNeedVisualMode");
                return false;
            }

            AssignHookModels(new ObservableCollection<LizardHookConfigEntry>());
            HooksListBox.ItemsSource = _hookModels;
            _hookBeingEdited = null;
            SetRawModeCheckOnly(false);
            ReflectHookEditorLayoutFromCheck();
            HooksListBox.SelectedIndex = -1;
            HookEditorPresence();
            RefreshExplorerHitRowsConfig();
            UpdateRemoveHookButtonState();
            ScheduleAutoSaveFromUiChange();
        }

        if (_hookModels == null)
        {
            AssignHookModels(new ObservableCollection<LizardHookConfigEntry>());
            HooksListBox.ItemsSource = _hookModels;
            SetRawModeCheckOnly(false);
            ReflectHookEditorLayoutFromCheck();
            _hookBeingEdited = null;
            HookEditorPresence();
            UpdateRemoveHookButtonState();
        }

        return true;
    }

    private void ToggleExplorerHitInConfig(ExplorerHitRowViewModel row)
    {
        if (!EnsureVisualHooksForExplorerToggle(out var err))
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), err, Ui.T("Msg.Error"), MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var fn = row.HookFullName;
        if (string.IsNullOrEmpty(fn))
            return;

        var existing = _hookModels!.FirstOrDefault(h =>
            string.Equals(h.FullName, fn, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            if (_hookBeingEdited == existing)
            {
                _hookBeingEdited = null;
                HookEditorPresence();
            }

            _hookModels!.Remove(existing);
            RefreshExplorerHitRowsConfig();
            UpdateRemoveHookButtonState();
            return;
        }

        var entry = ExplorerHookPreset.EntryFromExplorerHit(row.Hit);
        _hookModels!.Add(entry);
        HooksListBox.SelectedItem = entry;
        HookEditorPresence();
        RefreshExplorerHitRowsConfig();
        UpdateRemoveHookButtonState();
    }

    private void ExplorerConfigToggleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { DataContext: ExplorerHitRowViewModel row })
        {
            ToggleExplorerHitInConfig(row);
            e.Handled = true;
        }
    }

    private void ExplorerHit_ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.ContextMenu cm)
            return;
        var row = (cm.PlacementTarget as FrameworkElement)?.DataContext as ExplorerHitRowViewModel;
        foreach (var o in cm.Items)
        {
            if (o is not System.Windows.Controls.MenuItem mi)
                continue;
            mi.Tag = row;
            if (row != null)
            {
                mi.Header = row.IsInConfig ? Ui.T("Explorer.Ctx.RemoveFromConfig") : Ui.T("Explorer.Ctx.AddToConfig");
                mi.IsEnabled = true;
            }
            else
            {
                mi.Header = Ui.T("Explorer.Ctx.AddToConfig");
                mi.IsEnabled = false;
            }
        }
    }

    private void ExplorerHit_ContextMenuToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem { Tag: ExplorerHitRowViewModel row })
            ToggleExplorerHitInConfig(row);
    }

    private async void DetailTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DetailTabs.SelectedItem != ExplorerTab)
            return;

        RefreshExplorerHitRowsConfig();
        if (_explorerDidInitialPopulate)
            return;

        try
        {
            await RunExplorerSearchAsync().ConfigureAwait(true);
        }
        catch
        {
            // keep UI stable; user can press Search to retry
        }
        finally
        {
            _explorerDidInitialPopulate = true;
        }
    }

    private async void ExplorerSearch_Click(object sender, RoutedEventArgs e) =>
        await RunExplorerSearchAsync().ConfigureAwait(true);

    private async Task RunExplorerSearchAsync()
    {
        if (_game is not { } g)
            return;

        var query = ExplorerQueryBox.Text?.Trim() ?? "";
        var browse = string.IsNullOrEmpty(query);
        ExplorerTrySyncPageSizeFromPerPageBox();

        _explorerSearchInProgress = true;
        SetExplorerBusy(true);
        ExplorerSearchButton.IsEnabled = false;
        ExplorerQueryBox.IsEnabled = false;
        ExplorerReturnTypeFilterBox.IsEnabled = false;
        ExplorerMemberFilterCombo.IsEnabled = false;
        ExplorerPrevPageButton.IsEnabled = false;
        ExplorerNextPageButton.IsEnabled = false;
        ExplorerRefreshPagingInputState();
        ExplorerStatusText.Text = Ui.T("Explorer.Status.Working");
        try
        {
            _explorerHitBank.Clear();
            _explorerHitRows.Clear();
            _explorerPageIndex = 0;

            (bool Ok, List<MetadataExplorerHitDto>? Hits, string? Error) result = (false, null, null);

            if (g.IsIl2Cpp)
            {
                var payloadDir = Shell?.InstallService.GetNativePayloadFolderForLauncherProcess();
                if (payloadDir == null)
                    return;

                var bridgePath = Path.Combine(payloadDir, "LizardMetadataBridge.dll");
                if (!File.Exists(bridgePath))
                    return;

                var metaPath = g.MetadataPath;
                if (string.IsNullOrEmpty(metaPath))
                    return;

                var gaFull = GameAssemblyPath(g);
                var gaArg = File.Exists(gaFull) ? gaFull : "";
                try
                {
                    result = await Task.Run(() =>
                        MetadataExplorerBridge.Search(bridgePath, metaPath, gaArg, query, ExplorerResultBankCap)).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    ExplorerStatusText.Text = Ui.Format("Explorer.Status.Error", ex.Message);
                    return;
                }
            }
            else
            {
                try
                {
                    result = await Task.Run(() =>
                        MonoManagedExplorerSearch.Search(g.MonoManagedDirectory, query, ExplorerResultBankCap)).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    ExplorerStatusText.Text = Ui.Format("Explorer.Status.Error", ex.Message);
                    return;
                }
            }

            if (!result.Ok)
            {
                ExplorerStatusText.Text = result.Error ?? Ui.T("Explorer.Status.None");
                return;
            }

            var list = result.Hits;
            if (list == null || list.Count == 0)
            {
                ExplorerStatusText.Text = Ui.T("Explorer.Status.None");
                return;
            }

            _explorerHitBank.AddRange(list);
            _explorerLastBrowseMode = browse;
            ApplyExplorerMemberFilter();
            ExplorerClampPageIndex();
            ExplorerApplyPage();
            ExplorerRefreshStatusText();
        }
        finally
        {
            _explorerSearchInProgress = false;
            SetExplorerBusy(false);
            RefreshExplorerUi();
            ExplorerRefreshPagerChrome();
            ExplorerRefreshPagingInputState();
        }
    }

    private void ExplorerTrySyncPageSizeFromPerPageBox()
    {
        if (!int.TryParse(ExplorerPerPageBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
            return;
        if (n < ExplorerPageSizeMin || n > ExplorerPageSizeMax)
            return;
        _explorerPageSize = n;
    }

    private void SetExplorerBusy(bool busy)
    {
        ExplorerBusyHost.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ExplorerBusyBar.IsIndeterminate = busy;
    }

    private int GetExplorerEffectivePageSize() =>
        Math.Clamp(_explorerPageSize, ExplorerPageSizeMin, ExplorerPageSizeMax);

    private void ExplorerClampPageIndex()
    {
        if (_explorerFilteredHitBank.Count == 0)
        {
            _explorerPageIndex = 0;
            return;
        }

        var ps = GetExplorerEffectivePageSize();
        var totalPages = Math.Max(1, (_explorerFilteredHitBank.Count + ps - 1) / ps);
        if (_explorerPageIndex >= totalPages)
            _explorerPageIndex = totalPages - 1;
        if (_explorerPageIndex < 0)
            _explorerPageIndex = 0;
    }

    private void ExplorerApplyPage()
    {
        _explorerHitRows.Clear();
        var ps = GetExplorerEffectivePageSize();
        var start = _explorerPageIndex * ps;
        for (var i = 0; i < ps && start + i < _explorerFilteredHitBank.Count; i++)
        {
            var h = _explorerFilteredHitBank[start + i];
            _explorerHitRows.Add(new ExplorerHitRowViewModel(h, IsExplorerHookFullNameInConfig));
        }

        RefreshExplorerHitRowsConfig();
    }

    private void ExplorerRefreshPagerChrome()
    {
        var ps = GetExplorerEffectivePageSize();
        ExplorerPageJumpBox.Text = (_explorerPageIndex + 1).ToString(CultureInfo.InvariantCulture);

        if (_explorerFilteredHitBank.Count == 0)
        {
            ExplorerPagerNavRow.Visibility = Visibility.Collapsed;
            ExplorerPrevPageButton.IsEnabled = false;
            ExplorerNextPageButton.IsEnabled = false;
            return;
        }

        if (_explorerFilteredHitBank.Count <= ps)
        {
            ExplorerPagerNavRow.Visibility = Visibility.Collapsed;
            ExplorerPrevPageButton.IsEnabled = false;
            ExplorerNextPageButton.IsEnabled = false;
            return;
        }

        ExplorerPagerNavRow.Visibility = Visibility.Visible;
        var totalPages = (_explorerFilteredHitBank.Count + ps - 1) / ps;
        if (_explorerPageIndex >= totalPages)
            _explorerPageIndex = Math.Max(0, totalPages - 1);

        ExplorerPageInfoText.Text = Ui.Format("Explorer.Pager.Line", _explorerPageIndex + 1, totalPages, ps);
        ExplorerPrevPageButton.IsEnabled = _explorerPageIndex > 0;
        ExplorerNextPageButton.IsEnabled = _explorerPageIndex < totalPages - 1;
    }

    private void ExplorerRefreshPagingInputState()
    {
        if (_game is not { } g)
            return;

        bool canUseExplorer;
        if (g.IsIl2Cpp)
        {
            var payloadDir = Shell?.InstallService.GetNativePayloadFolderForLauncherProcess();
            var bridgePath = payloadDir != null ? Path.Combine(payloadDir, "LizardMetadataBridge.dll") : "";
            canUseExplorer = !string.IsNullOrEmpty(bridgePath) && File.Exists(bridgePath) &&
                             !string.IsNullOrEmpty(g.MetadataPath);
        }
        else
        {
            canUseExplorer = !string.IsNullOrEmpty(g.MonoManagedDirectory) &&
                             Directory.Exists(g.MonoManagedDirectory);
        }

        var idle = !_explorerSearchInProgress && canUseExplorer;
        var hasBank = _explorerFilteredHitBank.Count > 0;
        ExplorerMemberFilterCombo.IsEnabled = idle;
        ExplorerReturnTypeFilterBox.IsEnabled = idle;
        ExplorerPerPageBox.IsEnabled = idle;
        ExplorerPerPageApplyButton.IsEnabled = idle;
        ExplorerPageJumpBox.IsEnabled = idle && hasBank;
        ExplorerPageGoButton.IsEnabled = idle && hasBank;
    }

    private void ExplorerRefreshStatusText()
    {
        if (_explorerFilteredHitBank.Count == 0)
        {
            ExplorerStatusText.Text = Ui.T("Explorer.Status.None");
            return;
        }

        var ps = GetExplorerEffectivePageSize();
        var head = _explorerLastBrowseMode
            ? Ui.Format("Explorer.Status.Browse", _explorerFilteredHitBank.Count, ExplorerResultBankCap)
            : Ui.Format("Explorer.Status.Hits", _explorerFilteredHitBank.Count);

        if (_explorerFilteredHitBank.Count > ps)
        {
            var totalPages = (_explorerFilteredHitBank.Count + ps - 1) / ps;
            head += " " + Ui.Format("Explorer.Pager.Line", _explorerPageIndex + 1, totalPages, ps);
        }

        ExplorerStatusText.Text = head;
    }

    private void ExplorerPrevPage_Click(object sender, RoutedEventArgs e)
    {
        if (_explorerPageIndex <= 0)
            return;
        _explorerPageIndex--;
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
    }

    private void ExplorerNextPage_Click(object sender, RoutedEventArgs e)
    {
        var ps = GetExplorerEffectivePageSize();
        var totalPages = (_explorerFilteredHitBank.Count + ps - 1) / ps;
        if (_explorerPageIndex >= totalPages - 1)
            return;
        _explorerPageIndex++;
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
    }

    private void ExplorerPageGo_Click(object sender, RoutedEventArgs e)
    {
        if (_explorerFilteredHitBank.Count == 0)
            return;

        var ps = GetExplorerEffectivePageSize();
        var totalPages = Math.Max(1, (_explorerFilteredHitBank.Count + ps - 1) / ps);
        if (!int.TryParse(ExplorerPageJumpBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var page1))
        {
            ExplorerPageJumpBox.Text = (_explorerPageIndex + 1).ToString(CultureInfo.InvariantCulture);
            return;
        }

        var p = Math.Clamp(page1, 1, totalPages);
        _explorerPageIndex = p - 1;
        ExplorerPageJumpBox.Text = p.ToString(CultureInfo.InvariantCulture);
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
    }

    private void ExplorerPerPageApply_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(ExplorerPerPageBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
        {
            ExplorerStatusText.Text = Ui.Format("Explorer.Status.BadPageSize", ExplorerPageSizeMin, ExplorerPageSizeMax);
            ExplorerPerPageBox.Text = GetExplorerEffectivePageSize().ToString(CultureInfo.InvariantCulture);
            return;
        }

        if (n < ExplorerPageSizeMin || n > ExplorerPageSizeMax)
        {
            ExplorerStatusText.Text = Ui.Format("Explorer.Status.BadPageSize", ExplorerPageSizeMin, ExplorerPageSizeMax);
            ExplorerPerPageBox.Text = GetExplorerEffectivePageSize().ToString(CultureInfo.InvariantCulture);
            return;
        }

        _explorerPageSize = n;
        ExplorerPerPageBox.Text = _explorerPageSize.ToString(CultureInfo.InvariantCulture);
        ExplorerClampPageIndex();
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
    }

    private void ExplorerQueryBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ExplorerSearch_Click(ExplorerSearchButton, new RoutedEventArgs());
        }
    }

    private void ExplorerMemberFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var idx = ExplorerMemberFilterCombo.SelectedIndex;
        if (idx < 0 || idx > 2)
            idx = 0;
        _explorerMemberFilter = (ExplorerMemberFilter)idx;
        ApplyExplorerMemberFilter();
        ExplorerClampPageIndex();
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
        ExplorerRefreshPagingInputState();
    }

    private void ExplorerReturnTypeFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _explorerReturnTypeFilter = ExplorerReturnTypeFilterBox.Text?.Trim() ?? "";
        ApplyExplorerMemberFilter();
        ExplorerClampPageIndex();
        ExplorerApplyPage();
        ExplorerRefreshPagerChrome();
        ExplorerRefreshStatusText();
        ExplorerRefreshPagingInputState();
    }

    private void SyncHeroModButton()
    {
        if (_game is not { } g)
            return;

        bool installed = g.LizardFilesPresent;
        HeroModButton.Content = installed ? Ui.T("Btn.Uninstall") : Ui.T("Btn.Install");
        HeroModButton.Style = (Style)FindResource(installed ? "Ui.Button.Danger" : "Ui.Button.Primary");
        HeroModButton.IsEnabled = installed
            ? true
            : Shell != null &&
              (Shell.InstallService.CanInstall(g, out _, injectAfterLaunch: false) ||
               Shell.InstallService.CanInstall(g, out _, injectAfterLaunch: true));
    }

    private void HeroModButton_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } g)
            return;
        if (g.LizardFilesPresent)
            Uninstall_Click(sender, e);
        else
            Install_Click(sender, e);
    }

    private void SyncQuietLaunchCheckFromSettings()
    {
        _suppressQuietLaunchPersist = true;
        try
        {
            QuietLaunchCheck.IsChecked = LauncherSettingsStorage.LoadQuietLaunch();
        }
        finally
        {
            _suppressQuietLaunchPersist = false;
        }
    }

    private void QuietLaunchCheck_OnChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressQuietLaunchPersist)
            return;
        LauncherSettingsStorage.SaveQuietLaunch(QuietLaunchCheck.IsChecked == true);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Shell?.BackToList();

    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SummaryPathBox.Text))
            return;
        try
        {
            System.Windows.Clipboard.SetText(SummaryPathBox.Text);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void LaunchGame_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } game)
            return;

        if (game.IsRunning)
        {
            GameClosePrompt.TryCloseWithConfirmation(Window.GetWindow(this), game);
            RefreshFromShell();
            return;
        }

        var quiet = QuietLaunchCheck.IsChecked == true;
        if (!LauncherGameProcess.TryStart(game, quiet, out var err))
            LauncherGameProcess.ShowLaunchError(Window.GetWindow(this), err!);
    }

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null || _game is not { } game)
            return;

        var owner = Window.GetWindow(this);
        var dialog = new InstallUninstallOptionsDialog(
            isUninstall: false,
            deferredInjectAfterLaunch: LauncherSettingsStorage.LoadInstallInjectAfterLaunch(),
            removeHooks: false);

        dialog.Owner = owner;
        if (dialog.ShowDialog() != true)
            return;

        var injectAfter = dialog.DeferredInjectAfterLaunch;

        // Persist selected deferred-inject mode so context menu actions stay consistent.
        LauncherSettingsStorage.SaveInstallInjectAfterLaunch(injectAfter);

        if (!Shell.InstallService.CanInstall(game, out var err, injectAfter))
        {
            System.Windows.MessageBox.Show(owner, err, Ui.T("Msg.CannotInstall"), MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            Shell.InstallService.Install(game, injectAfter);
            System.Windows.MessageBox.Show(owner,
                Ui.T("Msg.InstallDone"),
                Ui.T("Msg.InstallTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            var updated = CloneWithInstalled(game, true);
            Shell.ReplaceGame(updated);
            _game = updated;
            RefreshSummaryFields();
            ReloadConfigFromDisk(silent: true);
        _configAutoReloadTimer.Start();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(owner, ex.Message, Ui.T("Msg.InstallError"), MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null || _game is not { } game)
            return;

        var owner = Window.GetWindow(this);
        var dialog = new InstallUninstallOptionsDialog(
            isUninstall: true,
            deferredInjectAfterLaunch: false,
            removeHooks: false);

        dialog.Owner = owner;
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            Shell.InstallService.Uninstall(game, dialog.RemoveHooks);
            System.Windows.MessageBox.Show(owner,
                Ui.T("Msg.UninstallDone"),
                Ui.T("Msg.UninstallDoneTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            var updated = CloneWithInstalled(game, false);
            Shell.ReplaceGame(updated);
            _game = updated;
            RefreshSummaryFields();
            ReloadConfigFromDisk(silent: true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(owner, ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static GameCandidate CloneWithInstalled(GameCandidate g, bool installed) =>
        g.WithLizardInstalled(installed);

    private void RefreshLogs_Click(object sender, RoutedEventArgs e) => RefreshLogs();

    private void ClearLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(SessionLogPath))
                File.WriteAllText(SessionLogPath, "", new UTF8Encoding(false));
            RefreshLogs();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } game)
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = GameDir(game),
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshLogs()
    {
        LogPathText.Text = SessionLogPath;
        try
        {
            if (!File.Exists(SessionLogPath))
            {
                LogContentBox.Text = Ui.T("Log.Missing");
                return;
            }

            var fi = new FileInfo(SessionLogPath);
            if (fi.Length <= LogTailMaxBytes)
            {
                LogContentBox.Text = File.ReadAllText(SessionLogPath, Encoding.UTF8);
                return;
            }

            using var fs = fi.OpenRead();
            var len = (int)Math.Min(LogTailMaxBytes, fi.Length);
            fs.Seek(-len, SeekOrigin.End);
            var buf = new byte[len];
            var n = fs.Read(buf, 0, len);
            var text = Encoding.UTF8.GetString(buf, 0, n);
            LogContentBox.Text = Ui.T("Log.TruncatedHead") + "\n\n" + text;
        }
        catch (Exception ex)
        {
            LogContentBox.Text = Ui.Format("Log.ReadError", ex.Message);
        }
    }

    private void SaveConfig_Click(object sender, RoutedEventArgs e)
    {
        if (TrySaveConfigToDisk(silent: false))
            System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Msg.ConfigSaved"), Ui.T("Msg.ConfigSavedTitle"), MessageBoxButton.OK,
                MessageBoxImage.Information);
    }

    private void ReloadConfig_Click(object sender, RoutedEventArgs e) => ReloadConfigFromDisk(silent: false);

    private void ReloadConfigFromDisk(bool silent)
    {
        try
        {
            if (!File.Exists(HooksPath))
            {
                AssignHookModels(new ObservableCollection<LizardHookConfigEntry>());
                HooksListBox.ItemsSource = _hookModels;
                _hookBeingEdited = null;
                ConfigEditorBox.Text = "";
                SetRawModeCheckOnly(false);
                ReflectHookEditorLayoutFromCheck();
                HooksListBox.SelectedIndex = -1;
                HookEditorPresence();
                RefreshExplorerHitRowsConfig();
                UpdateRemoveHookButtonState();

                if (!silent)
                    System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Config.MissingFile"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                        MessageBoxImage.Information);
                _hooksFileLastWriteUtc = DateTime.MinValue;
                return;
            }

            ApplyHooksConfigFromDiskText(File.ReadAllText(HooksPath, Encoding.UTF8));
            _hooksFileLastWriteUtc = File.GetLastWriteTimeUtc(HooksPath);
        }
        catch (Exception ex)
        {
            if (!silent)
                System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ConfigLoadError"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
        }
    }

    private void ApplyHooksConfigFromDiskText(string utf8Content)
    {
        var stripped = LizardHooksConfigParser.StripLeadingUtf8Bom(utf8Content);
        var hooks = LizardHooksConfigParser.Parse(stripped);
        if (hooks.Count > 0)
        {
            AssignHookModels(new ObservableCollection<LizardHookConfigEntry>(hooks));
            HooksListBox.ItemsSource = _hookModels;
            SetRawModeCheckOnly(false);
            ReflectHookEditorLayoutFromCheck();
            HooksListBox.SelectedIndex = 0;
            RefreshExplorerHitRowsConfig();
            UpdateRemoveHookButtonState();
            return;
        }

        if (string.IsNullOrWhiteSpace(stripped))
        {
            AssignHookModels(new ObservableCollection<LizardHookConfigEntry>());
            HooksListBox.ItemsSource = _hookModels;
            ConfigEditorBox.Text = "";
            SetRawModeCheckOnly(false);
            ReflectHookEditorLayoutFromCheck();
            _hookBeingEdited = null;
            HooksListBox.SelectedIndex = -1;
            HookEditorPresence();
            RefreshExplorerHitRowsConfig();
            UpdateRemoveHookButtonState();
            return;
        }

        AssignHookModels(null);
        HooksListBox.ItemsSource = null;
        ConfigEditorBox.Text = stripped;
        SetRawModeCheckOnly(true);
        ReflectHookEditorLayoutFromCheck();
        _hookBeingEdited = null;
        HookEditorPresence();
        RefreshExplorerHitRowsConfig();
        UpdateRemoveHookButtonState();
    }

    private void SetRawModeCheckOnly(bool plainTextEditing)
    {
        _suppressHookRawUi = true;
        try
        {
            ConfigRawModeCheck.IsChecked = plainTextEditing;
        }
        finally
        {
            _suppressHookRawUi = false;
        }
    }

    private void ReflectHookEditorLayoutFromCheck()
    {
        var raw = ConfigRawModeCheck.IsChecked == true;
        HooksVisualPanel.Visibility = raw ? Visibility.Collapsed : Visibility.Visible;
        ConfigEditorBox.Visibility = raw ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HooksListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyEditorToModel(_hookBeingEdited);
        _hookBeingEdited = HooksListBox.SelectedItem as LizardHookConfigEntry;
        HookEditorPresence();
        UpdateRemoveHookButtonState();
    }

    private void HookSignatureCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSignatureCombo || _hookBeingEdited == null || HookSignatureCombo.SelectedIndex < 0)
            return;
        _hookBeingEdited.Signature = (LizardHookSignatureKind)HookSignatureCombo.SelectedIndex;
    }

    private void HookEditorPresence()
    {
        UpdateHookEditorHintText();
        if (_hookBeingEdited == null)
        {
            HookEditorScroller.Visibility = Visibility.Collapsed;
            HooksSelectHint.Visibility = Visibility.Visible;
            UpdateRemoveHookButtonState();
            return;
        }

        HooksSelectHint.Visibility = Visibility.Collapsed;
        HookEditorScroller.Visibility = Visibility.Visible;
        PushModelIntoEditors(_hookBeingEdited);
        UpdateRemoveHookButtonState();
    }

    private void UpdateHookEditorHintText()
    {
        HooksSelectHint.Text = _hookModels == null || _hookModels.Count == 0
            ? Ui.T("Config.Hint.Empty")
            : Ui.T("Config.Hint.SelectHook");
    }

    private void UpdateRemoveHookButtonState()
    {
        RemoveHookButton.IsEnabled = ConfigRawModeCheck.IsChecked != true &&
                                     _hookModels != null &&
                                     _hookModels.Count > 0 &&
                                     HooksListBox.SelectedItem is LizardHookConfigEntry;
    }

    private void RemoveSelectedHook()
    {
        if (ConfigRawModeCheck.IsChecked == true || _hookModels == null)
            return;
        if (HooksListBox.SelectedItem is not LizardHookConfigEntry selected)
            return;

        var selectedIndex = HooksListBox.SelectedIndex;
        if (_hookBeingEdited == selected)
            _hookBeingEdited = null;
        _hookModels.Remove(selected);

        if (_hookModels.Count > 0)
        {
            var nextIndex = Math.Clamp(selectedIndex, 0, _hookModels.Count - 1);
            HooksListBox.SelectedIndex = nextIndex;
        }
        else
        {
            HooksListBox.SelectedIndex = -1;
            _hookBeingEdited = null;
            HookEditorPresence();
        }

        RefreshExplorerHitRowsConfig();
        ScheduleAutoSaveFromUiChange();
        UpdateRemoveHookButtonState();
    }

    private void RemoveHookButton_Click(object sender, RoutedEventArgs e) =>
        RemoveSelectedHook();

    private void HooksListBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;
        RemoveSelectedHook();
        e.Handled = true;
    }

    private void PushModelIntoEditors(LizardHookConfigEntry h)
    {
        HookDisplayNameBox.Text = h.DisplayName;
        HookEnabledCheck.IsChecked = h.EnabledOnStart;
        HookParamCountBox.Text = h.ParamCount.ToString(CultureInfo.InvariantCulture);
        HookReturnLiteralBox.Text = h.ReturnLiteral;
        HookLogLineBox.Text = h.LogLine;
        HookFullNameBox.Text = h.FullName;
        HookFieldValueBox.Text = h.FieldValue;
        HookFieldIntervalBox.Text = h.FieldIntervalMs.ToString(CultureInfo.InvariantCulture);
        HookFieldInstancePtrBox.Text = h.FieldInstancePtr == 0
            ? ""
            : $"0x{h.FieldInstancePtr:X}";

        HookFieldTypeCombo.SelectedIndex = h.FieldValueType switch
        {
            LizardFieldValueType.Bool => 0,
            LizardFieldValueType.Int32 => 1,
            LizardFieldValueType.Float => 2,
            LizardFieldValueType.Double => 3,
            _ => 1
        };
        HookFieldUpdateCombo.SelectedIndex = h.FieldUpdatePolicy == LizardFieldUpdatePolicy.Once ? 0 : 1;
        bool isField = h.Kind == LizardHookTargetKind.Field;
        MethodEditorPanel.Visibility = isField ? Visibility.Collapsed : Visibility.Visible;
        FieldEditorPanel.Visibility = isField ? Visibility.Visible : Visibility.Collapsed;

        _suppressSignatureCombo = true;
        try
        {
            var idx = (int)h.Signature;
            var comboCount = HookSignatureCombo.Items.Count;
            HookSignatureCombo.SelectedIndex = idx >= 0 && idx < comboCount ? idx : -1;
        }
        finally
        {
            _suppressSignatureCombo = false;
        }
    }

    private void ApplyEditorToModel(LizardHookConfigEntry? h)
    {
        if (h == null)
            return;

        h.DisplayName = HookDisplayNameBox.Text ?? "";
        h.EnabledOnStart = HookEnabledCheck.IsChecked == true;
        if (int.TryParse(HookParamCountBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pc))
            h.ParamCount = Math.Clamp(pc, 0, 64);
        h.ReturnLiteral = string.IsNullOrWhiteSpace(HookReturnLiteralBox.Text)
            ? "false"
            : HookReturnLiteralBox.Text.Trim();
        h.LogLine = HookLogLineBox.Text ?? "";
        if (HookSignatureCombo.SelectedIndex >= 0)
            h.Signature = (LizardHookSignatureKind)HookSignatureCombo.SelectedIndex;
        h.FieldValue = string.IsNullOrWhiteSpace(HookFieldValueBox.Text) ? "0" : HookFieldValueBox.Text.Trim();
        if (int.TryParse(HookFieldIntervalBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv))
            h.FieldIntervalMs = Math.Clamp(iv, 10, 60000);
        h.FieldValueType = HookFieldTypeCombo.SelectedIndex switch
        {
            0 => LizardFieldValueType.Bool,
            2 => LizardFieldValueType.Float,
            3 => LizardFieldValueType.Double,
            _ => LizardFieldValueType.Int32
        };
        h.FieldUpdatePolicy = HookFieldUpdateCombo.SelectedIndex == 0
            ? LizardFieldUpdatePolicy.Once
            : LizardFieldUpdatePolicy.Always;
        var ptrToken = (HookFieldInstancePtrBox.Text ?? "").Trim();
        if (string.IsNullOrEmpty(ptrToken))
            h.FieldInstancePtr = 0;
        else
        {
            try
            {
                h.FieldInstancePtr = ptrToken.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                    ? Convert.ToUInt64(ptrToken[2..], 16)
                    : Convert.ToUInt64(ptrToken, CultureInfo.InvariantCulture);
            }
            catch
            {
                h.FieldInstancePtr = 0;
            }
        }
    }

    private void ConfigRawModeCheck_OnCheckedChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressHookRawUi)
            return;

        var raw = ConfigRawModeCheck.IsChecked == true;
        if (raw)
        {
            ApplyEditorToModel(_hookBeingEdited);
            if (_hookModels != null && _hookModels.Count > 0)
                ConfigEditorBox.Text = LizardHooksConfigParser.Serialize(_hookModels);
            ReflectHookEditorLayoutFromCheck();
            UpdateRemoveHookButtonState();
            return;
        }

        var stripped = LizardHooksConfigParser.StripLeadingUtf8Bom(ConfigEditorBox.Text);
        var hooks = LizardHooksConfigParser.Parse(stripped);
        if (hooks.Count == 0)
        {
            if (!string.IsNullOrWhiteSpace(stripped))
            {
                System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Config.ParsePlainFailed"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                    MessageBoxImage.Information);

                SetRawModeCheckOnly(true);
                ReflectHookEditorLayoutFromCheck();
                UpdateRemoveHookButtonState();
                return;
            }

            AssignHookModels(new ObservableCollection<LizardHookConfigEntry>());
            HooksListBox.ItemsSource = _hookModels;
            _hookBeingEdited = null;
            ReflectHookEditorLayoutFromCheck();
            HooksListBox.SelectedIndex = -1;
            HookEditorPresence();
            RefreshExplorerHitRowsConfig();
            UpdateRemoveHookButtonState();
            ScheduleAutoSaveFromUiChange();
            return;
        }

        AssignHookModels(new ObservableCollection<LizardHookConfigEntry>(hooks));
        HooksListBox.ItemsSource = _hookModels;
        _hookBeingEdited = null;
        ReflectHookEditorLayoutFromCheck();
        HooksListBox.SelectedIndex = 0;
        HookEditorPresence();
        RefreshExplorerHitRowsConfig();
        UpdateRemoveHookButtonState();
        ScheduleAutoSaveFromUiChange();
    }

    private void FillExample_Click(object sender, RoutedEventArgs e)
    {
        var example = Path.Combine(AppContext.BaseDirectory, "LizardHooks.txt.example");
        try
        {
            if (!File.Exists(example))
            {
                System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Msg.ExampleMissing"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            ApplyHooksConfigFromDiskText(File.ReadAllText(example, Encoding.UTF8));
            ScheduleAutoSaveFromUiChange();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static bool IsAutoSaveEnabled() => true;
    private static bool IsAutoReloadEnabled() => true;

    private bool TrySaveConfigToDisk(bool silent)
    {
        try
        {
            string toWrite;
            if (ConfigRawModeCheck.IsChecked == true || _hookModels == null || _hookModels.Count == 0)
                toWrite = ConfigEditorBox.Text;
            else
            {
                ApplyEditorToModel(_hookBeingEdited);
                toWrite = LizardHooksConfigParser.Serialize(_hookModels);
            }

            File.WriteAllText(HooksPath, toWrite, new UTF8Encoding(false));
            _hooksFileLastWriteUtc = File.Exists(HooksPath) ? File.GetLastWriteTimeUtc(HooksPath) : DateTime.MinValue;
            return true;
        }
        catch (Exception ex)
        {
            if (!silent)
                System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ConfigSaveError"), MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void ScheduleAutoSaveFromUiChange()
    {
        if (_suppressConfigAutomationActions || !IsAutoSaveEnabled())
            return;
        _configAutoSaveDebounceTimer.Stop();
        _configAutoSaveDebounceTimer.Start();
    }

    private void ConfigAutoSaveDebounceTimer_Tick(object? sender, EventArgs e)
    {
        _configAutoSaveDebounceTimer.Stop();
        if (_suppressConfigAutomationActions || !IsAutoSaveEnabled())
            return;
        TrySaveConfigToDisk(silent: true);
    }

    private void ConfigAutoReloadTimer_Tick(object? sender, EventArgs e)
    {
        if (_suppressConfigAutomationActions || !IsAutoReloadEnabled() || _game == null)
            return;
        if (!File.Exists(HooksPath))
            return;
        var nowWrite = File.GetLastWriteTimeUtc(HooksPath);
        if (nowWrite <= _hooksFileLastWriteUtc)
            return;

        _suppressConfigAutomationActions = true;
        try
        {
            ReloadConfigFromDisk(silent: true);
        }
        finally
        {
            _suppressConfigAutomationActions = false;
        }
    }

    private void ConfigEditorBox_TextChanged(object sender, TextChangedEventArgs e) =>
        ScheduleAutoSaveFromUiChange();
}
