using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher.Services;
using WinForms = System.Windows.Forms;

namespace LizardLauncher.Views;

public partial class GameListView : System.Windows.Controls.UserControl
{
    private static readonly string[] SortPropertyByColumnIndex =
    {
        nameof(GameCandidate.Title),
        nameof(GameCandidate.SourceKind),
        nameof(GameCandidate.Architecture),
        nameof(GameCandidate.MetadataVersion),
        nameof(GameCandidate.LizardFilesPresent),
    };

    public ILauncherShell? Shell { get; set; }

    /// <summary>Fired when the user picks UI language from the combo (main window persists and refreshes).</summary>
    public event Action<UiLanguage>? LanguagePreferenceChanged;

    private bool _suppressLanguageCombo;
    private string? _sortPropertyName;
    private ListSortDirection _sortDirection = ListSortDirection.Ascending;
    private string _titleSearchSubstring = "";

    public GameListView()
    {
        InitializeComponent();
    }

    /// <summary>ListView AddHandler(GridViewColumnHeader.ClickEvent, …) throws; header hook via tunneling + visual walk.</summary>
    private void GamesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        for (DependencyObject? d = e.OriginalSource as DependencyObject;
             d != null;
             d = VisualTreeHelper.GetParent(d))
        {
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
        GamesList.ItemsSource = games;

        ICollectionView view = CollectionViewSource.GetDefaultView(GamesList.ItemsSource);
        if (view.CanFilter)
            view.Filter = FilterGamesByTitle;
        view.Refresh();
    }

    public void ApplyUiStrings()
    {
        ScanButton.Content = Ui.T("Btn.Scan");
        AddFolderButton.Content = Ui.T("Btn.AddFolder");
        LanguageLabelText.Text = Ui.T("Lang.Label");
        ListHintText.Text = Ui.T("List.Hint");
        SearchLabelText.Text = Ui.T("Search.Label");
        SearchBox.ToolTip = Ui.T("Search.Tooltip");
        if (GamesList.View is GridView gv)
        {
            if (gv.Columns.Count >= 5)
            {
                gv.Columns[0].Header = Ui.T("Col.Game");
                gv.Columns[1].Header = Ui.T("Col.Source");
                gv.Columns[2].Header = Ui.T("Col.Arch");
                gv.Columns[3].Header = Ui.T("Col.Meta");
                gv.Columns[4].Header = Ui.T("Col.Mod");
            }
        }
    }

    /// <returns>True if header was a normal data column and sort was applied.</returns>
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

        view.SortDescriptions.Clear();
        view.SortDescriptions.Add(new SortDescription(key, _sortDirection));
        return true;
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
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _titleSearchSubstring = (SearchBox.Text ?? "").Trim();
        RefreshGamesView();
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

    /// <summary>Same as the Scan button: default locations, replaces the list.</summary>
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
                Shell.Games.Add(x);

            await LauncherSavedFolders.MergeSavedFoldersIntoGamesAsync(Shell.Games).ConfigureAwait(true);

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
                Shell.Games.Add(g);
            }

            System.Windows.MessageBox.Show(Window.GetWindow(this),
                list.Count == 0
                    ? Ui.T("Msg.FolderEmpty")
                    : Ui.Format("Msg.FolderAdded", list.Count),
                Ui.T("Msg.FolderTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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
