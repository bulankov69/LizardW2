using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher;
using LizardLauncher.Services;
using WinForms = System.Windows.Forms;

namespace LizardLauncher.Views;

public partial class GameListView : System.Windows.Controls.UserControl
{
    private GameCandidate? _contextMenuGame;

    private static readonly string[] SortPropertyByColumnIndex =
    {
        nameof(GameCandidate.Title),
        nameof(GameCandidate.ScriptingKind),
        nameof(GameCandidate.SourceKind),
        nameof(GameCandidate.Architecture),
        nameof(GameCandidate.MetadataVersion),
        nameof(GameCandidate.LizardFilesPresent),
    };

    public ILauncherShell? Shell { get; set; }

    public event Action<UiLanguage>? LanguagePreferenceChanged;

    private bool _suppressLanguageCombo;
    private string? _sortPropertyName;
    private ListSortDirection _sortDirection = ListSortDirection.Ascending;
    private string _titleSearchSubstring = "";
    private ObservableCollection<GameCandidate>? _gamesSubscription;

    public GameListView()
    {
        InitializeComponent();
    }

    private void GameListView_OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateListStats();
        _ = Dispatcher.InvokeAsync(AdjustGameTitleColumnWidth);
    }

    private void GamesList_SizeChanged(object sender, SizeChangedEventArgs e) => AdjustGameTitleColumnWidth();

    private void AdjustGameTitleColumnWidth()
    {
        if (GamesList.View is not GridView gv || gv.Columns.Count < 6 || GamesList.ActualWidth <= 0)
            return;

        const double chrome = 22;
        double other = gv.Columns[1].Width + gv.Columns[2].Width + gv.Columns[3].Width + gv.Columns[4].Width +
                       gv.Columns[5].Width;
        double available = GamesList.ActualWidth - other - SystemParameters.VerticalScrollBarWidth - chrome;
        if (available < 168)
            available = 168;
        gv.Columns[0].Width = available;
    }

    private void WireCollectionChanged(ObservableCollection<GameCandidate> games)
    {
        if (_gamesSubscription != null)
            _gamesSubscription.CollectionChanged -= GamesCollection_Changed;
        _gamesSubscription = games;
        games.CollectionChanged += GamesCollection_Changed;
    }

    private void GamesCollection_Changed(object? sender, NotifyCollectionChangedEventArgs e) =>
        _ = Dispatcher.InvokeAsync(UpdateListStats);

    private void UpdateListStats()
    {
        var total = Shell?.Games.Count ?? 0;
        var shown = total;
        if (CollectionViewSource.GetDefaultView(GamesList.ItemsSource) is ListCollectionView cv)
            shown = cv.Count;
        ListCountText.Text = Ui.Format("List.Stats", shown, total);
    }

    private void GamesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        for (DependencyObject? d = e.OriginalSource as DependencyObject;
             d != null;
             d = VisualTreeHelper.GetParent(d))
        {
            if (d is Thumb)
                return;

            if (d is GridViewColumnHeader header)
            {
                if (ApplySortForHeader(header))
                    e.Handled = true;
                return;
            }

            if (ReferenceEquals(d, GamesList))
                return;
        }
    }

    internal void SyncLanguageFromModel()
    {
        _suppressLanguageCombo = true;
        try
        {
            LanguageCombo.SelectedIndex = Ui.Language == UiLanguage.Russian ? 1 : 0;
        }
        finally
        {
            _suppressLanguageCombo = false;
        }
    }

    public void BindGames(ObservableCollection<GameCandidate> games)
    {
        WireCollectionChanged(games);
        GamesList.ItemsSource = games;

        ICollectionView view = CollectionViewSource.GetDefaultView(GamesList.ItemsSource);
        if (view.CanFilter)
            view.Filter = FilterGamesByTitle;
        view.Refresh();
        _sortPropertyName = nameof(GameCandidate.Title);
        _sortDirection = ListSortDirection.Ascending;
        ApplySortDescriptions();
        UpdateListStats();
        _ = Dispatcher.InvokeAsync(AdjustGameTitleColumnWidth);
    }

    public void ApplyUiStrings()
    {
        ScanButton.Content = Ui.T("Btn.Scan");
        AddFolderButton.Content = Ui.T("Btn.AddFolder");
        LanguageLabelText.Text = Ui.T("Lang.Label");
        SectionTitleText.Text = Ui.T("List.SectionTitle");
        var hint = Ui.T("List.Hint");
        GamesListHost.ToolTip = hint;
        SectionTitleText.ToolTip = hint;
        SearchLabelText.Text = Ui.T("Search.Label");
        SearchBox.ToolTip = Ui.T("Search.Tooltip");
        ClearSearchButton.ToolTip = Ui.T("Btn.ClearSearch");
        if (GamesList.View is GridView gv)
        {
            if (gv.Columns.Count >= 6)
            {
                gv.Columns[0].Header = Ui.T("Col.Game");
                gv.Columns[1].Header = Ui.T("Col.Runtime");
                gv.Columns[2].Header = Ui.T("Col.Source");
                gv.Columns[3].Header = Ui.T("Col.Arch");
                gv.Columns[4].Header = Ui.T("Col.Meta");
                gv.Columns[5].Header = Ui.T("Col.Mod");
            }
        }

        UpdateListStats();
        _ = Dispatcher.InvokeAsync(AdjustGameTitleColumnWidth);
    }

    private bool ApplySortForHeader(GridViewColumnHeader header)
    {
        if (header.Role != GridViewColumnHeaderRole.Normal)
            return false;
        if (header.Column is null || GamesList.View is not GridView gv)
            return false;

        var idx = gv.Columns.IndexOf(header.Column);
        if (idx < 0 || idx >= SortPropertyByColumnIndex.Length)
            return false;

        var key = SortPropertyByColumnIndex[idx];

        ICollectionView view = CollectionViewSource.GetDefaultView(GamesList.ItemsSource);
        if (view == null || !view.CanSort)
            return false;

        if (_sortPropertyName == key)
            _sortDirection = _sortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
        else
        {
            _sortPropertyName = key;
            _sortDirection = ListSortDirection.Ascending;
        }

        ApplySortDescriptions();
        return true;
    }

    private void ApplySortDescriptions()
    {
        ICollectionView view = CollectionViewSource.GetDefaultView(GamesList.ItemsSource);
        if (view == null || !view.CanSort)
            return;

        var secondary = _sortPropertyName ?? nameof(GameCandidate.Title);
        view.SortDescriptions.Clear();
        view.SortDescriptions.Add(new SortDescription(nameof(GameCandidate.IsFavorite), ListSortDirection.Descending));
        view.SortDescriptions.Add(new SortDescription(secondary, _sortDirection));
    }

    private bool FilterGamesByTitle(object item)
    {
        if (item is not GameCandidate g)
            return false;
        if (_titleSearchSubstring.Length == 0)
            return true;
        return g.Title.Contains(_titleSearchSubstring, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshGamesView()
    {
        if (GamesList.ItemsSource == null)
            return;
        CollectionViewSource.GetDefaultView(GamesList.ItemsSource)?.Refresh();
        UpdateListStats();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _titleSearchSubstring = (SearchBox.Text ?? "").Trim();
        RefreshGamesView();
    }

    private void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            SearchBox.Clear();
            e.Handled = true;
        }
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void GamesList_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        if (GamesList.SelectedItem is GameCandidate g)
        {
            Shell?.OpenGame(g);
            e.Handled = true;
        }
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageCombo || !IsLoaded)
            return;

        var lang = LanguageCombo.SelectedIndex == 1 ? UiLanguage.Russian : UiLanguage.English;
        LanguagePreferenceChanged?.Invoke(lang);
    }

    private void GamesList_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var hit = e.OriginalSource as DependencyObject;
        while (hit != null && hit is not System.Windows.Controls.ListViewItem)
            hit = VisualTreeHelper.GetParent(hit);

        if (hit is System.Windows.Controls.ListViewItem { DataContext: GameCandidate g })
            Shell?.OpenGame(g);
    }

    private void GamesList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _contextMenuGame = null;
        for (DependencyObject? d = e.OriginalSource as DependencyObject;
             d != null;
             d = VisualTreeHelper.GetParent(d))
        {
            if (d is GridViewColumnHeader || d is Thumb)
                return;

            if (d is System.Windows.Controls.ListViewItem lvi && lvi.DataContext is GameCandidate g)
            {
                _contextMenuGame = g;
                GamesList.SelectedItem = g;
                break;
            }
        }
    }

    private GameCandidate? ContextTargetGame() =>
        _contextMenuGame ?? GamesList.SelectedItem as GameCandidate;

    private void GamesContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.ContextMenu cm)
            return;

        var hit = Mouse.DirectlyOver as DependencyObject;
        for (DependencyObject? d = hit; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is GridViewColumnHeader || d is Thumb)
            {
                cm.IsOpen = false;
                return;
            }
        }

        var g = ContextTargetGame();
        if (g == null)
        {
            cm.IsOpen = false;
            return;
        }

        CtxLaunchItem.Header = g.IsRunning ? Ui.T("Ctx.CloseGame") : Ui.T("Ctx.Launch");
        CtxInstallModItem.Header = g.LizardFilesPresent ? Ui.T("Ctx.UninstallMod") : Ui.T("Ctx.InstallMod");
        CtxFavoriteItem.Header = g.IsFavorite ? Ui.T("Ctx.RemoveFavorite") : Ui.T("Ctx.AddFavorite");
    }

    private void CtxLaunchOrClose_Click(object sender, RoutedEventArgs e)
    {
        var g = ContextTargetGame();
        if (g == null)
            return;

        if (g.IsRunning)
        {
            GameClosePrompt.TryCloseWithConfirmation(Window.GetWindow(this), g);
            RefreshGamesView();
            return;
        }

        var quiet = LauncherSettingsStorage.LoadQuietLaunch();
        if (!LauncherGameProcess.TryStart(g, quiet, out var err))
            LauncherGameProcess.ShowLaunchError(Window.GetWindow(this), err!);
    }

    private void CtxInstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null)
            return;

        var g = ContextTargetGame();
        if (g == null)
            return;

        var owner = Window.GetWindow(this);

        if (g.LizardFilesPresent)
        {
            try
            {
                var dialog = new InstallUninstallOptionsDialog(
                    isUninstall: true,
                    deferredInjectAfterLaunch: false,
                    removeHooks: false);
                dialog.Owner = owner;
                if (dialog.ShowDialog() != true)
                    return;

                Shell.InstallService.Uninstall(g, dialog.RemoveHooks);
                System.Windows.MessageBox.Show(owner,
                    Ui.T("Msg.UninstallDone"),
                    Ui.T("Msg.UninstallDoneTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shell.ReplaceGame(g.WithLizardInstalled(false));
                RefreshGamesView();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(owner, ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            return;
        }

        try
        {
            var injectAfterInit = LauncherSettingsStorage.LoadInstallInjectAfterLaunch();
            var dialog = new InstallUninstallOptionsDialog(
                isUninstall: false,
                deferredInjectAfterLaunch: injectAfterInit,
                removeHooks: false);

            dialog.Owner = owner;
            if (dialog.ShowDialog() != true)
                return;

            var injectAfter = dialog.DeferredInjectAfterLaunch;
            LauncherSettingsStorage.SaveInstallInjectAfterLaunch(injectAfter);

            if (!Shell.InstallService.CanInstall(g, out var err, injectAfter))
            {
                System.Windows.MessageBox.Show(owner, err, Ui.T("Msg.CannotInstall"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            Shell.InstallService.Install(g, injectAfter);
            System.Windows.MessageBox.Show(owner,
                Ui.T("Msg.InstallDone"),
                Ui.T("Msg.InstallTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shell.ReplaceGame(g.WithLizardInstalled(true));
            RefreshGamesView();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(owner, ex.Message, Ui.T("Msg.InstallError"), MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CtxFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null)
            return;

        var g = ContextTargetGame();
        if (g == null)
            return;

        var next = !g.IsFavorite;
        LauncherFavoritesStorage.SetFavorite(g.GameRoot, next);
        Shell.ReplaceGame(g.WithFavorite(next));
        RefreshGamesView();
    }

    public async Task RunDefaultScanAsync()
    {
        if (Shell == null)
            return;

        ScanButton.IsEnabled = false;
        AddFolderButton.IsEnabled = false;
        try
        {
            var discovery = new GameDiscoveryService();
            var list = await Task.Run(() => discovery.ScanDefaultLocations()).ConfigureAwait(true);
            Shell.Games.Clear();
            foreach (var x in list)
                Shell.Games.Add(LauncherFavoritesStorage.ApplyStoredFavorite(x));

            await LauncherSavedFolders.MergeSavedFoldersIntoGamesAsync(Shell.Games).ConfigureAwait(true);

            RefreshGamesView();

            if (Window.GetWindow(this) is MainWindow mw)
                mw.SetScanStatusLine(Shell.Games.Count);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ScanError"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ScanButton.IsEnabled = true;
            AddFolderButton.IsEnabled = true;
        }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await RunDefaultScanAsync();

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null)
            return;

        using var dlg = new WinForms.FolderBrowserDialog
        {
            Description = Ui.T("FolderDialog.Hint"),
            UseDescriptionForTitle = true
        };

        if (dlg.ShowDialog() != WinForms.DialogResult.OK)
            return;

        LauncherSavedFolders.RememberFolder(dlg.SelectedPath);

        AddFolderButton.IsEnabled = false;
        ScanButton.IsEnabled = false;
        try
        {
            var discovery = new GameDiscoveryService();
            var list = await Task.Run(() => discovery.ScanFolder(dlg.SelectedPath)).ConfigureAwait(true);
            foreach (var g in list)
            {
                if (Shell.Games.Any(x => string.Equals(x.GameRoot, g.GameRoot, StringComparison.OrdinalIgnoreCase)))
                    continue;
                Shell.Games.Add(LauncherFavoritesStorage.ApplyStoredFavorite(g));
            }

            System.Windows.MessageBox.Show(Window.GetWindow(this),
                list.Count == 0
                    ? Ui.T("Msg.FolderEmpty")
                    : Ui.Format("Msg.FolderAdded", list.Count),
                Ui.T("Msg.FolderTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            RefreshGamesView();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            AddFolderButton.IsEnabled = true;
            ScanButton.IsEnabled = true;
        }
    }
}
