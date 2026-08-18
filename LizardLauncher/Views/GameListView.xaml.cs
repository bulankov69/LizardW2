using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher.Services;
using WinForms = System.Windows.Forms;

namespace LizardLauncher.Views;

public partial class GameListView : System.Windows.Controls.UserControl
{
    public ILauncherShell? Shell { get; set; }

    public GameListView()
    {
        InitializeComponent();
    }

    public void BindGames(ObservableCollection<GameCandidate> games)
    {
        GamesList.ItemsSource = games;
    }

    public void ApplyUiStrings()
    {
        ScanButton.Content = Ui.T("Btn.Scan");
        AddFolderButton.Content = Ui.T("Btn.AddFolder");
        ListHintText.Text = Ui.T("List.Hint");
        if (GamesList.View is GridView gv)
        {
            if (gv.Columns.Count >= 4)
            {
                gv.Columns[0].Header = Ui.T("Col.Game");
                gv.Columns[1].Header = Ui.T("Col.Arch");
                gv.Columns[2].Header = Ui.T("Col.Meta");
                gv.Columns[3].Header = Ui.T("Col.Mod");
            }
        }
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
