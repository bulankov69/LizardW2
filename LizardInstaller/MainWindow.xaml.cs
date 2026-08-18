using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Navigation;
using LizardInstaller.Localization;
using LizardInstaller.Models;
using LizardInstaller.Services;
using WinForms = System.Windows.Forms;

namespace LizardInstaller;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<GameCandidate> _games = new();
    private readonly LizardInstallService _install = new();
    private bool _suppressLanguageCombo;

    public MainWindow()
    {
        InitializeComponent();
        GamesList.ItemsSource = _games;
    }

    private void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        var saved = LanguageStorage.TryLoad();
        if (saved.HasValue)
            Ui.SetLanguage(saved.Value);

        SyncLanguageCombo();
        ApplyStaticUiStrings();
        RefreshPayloadStatus();
    }

    private void SyncLanguageCombo()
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

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageCombo || !IsLoaded)
            return;

        var lang = LanguageCombo.SelectedIndex == 1 ? UiLanguage.Russian : UiLanguage.English;
        Ui.SetLanguage(lang);
        LanguageStorage.Save(lang);
        ApplyStaticUiStrings();
        RelocalizeGames();
        FillDetails(GamesList.SelectedItem as GameCandidate);
        RefreshPayloadStatus();
    }

    private void ApplyStaticUiStrings()
    {
        Title = Ui.T("Window.Title");
        IntroTextBlock.Text = Ui.T("Intro");
        ScanButton.Content = Ui.T("Btn.Scan");
        AddFolderButton.Content = Ui.T("Btn.AddFolder");
        InstallButton.Content = Ui.T("Btn.Install");
        UninstallButton.Content = Ui.T("Btn.Uninstall");
        CopyHooksCheck.Content = Ui.T("Chk.CopyHooks");
        RemoveHooksCheck.Content = Ui.T("Chk.RemoveHooks");
        LanguageLabelText.Text = Ui.T("Lang.Label");
        DetailSectionTitle.Text = Ui.T("Details.Header");
        DetailFolderLabel.Text = Ui.T("Details.Folder");
        DetailExeLabel.Text = Ui.T("Details.Exe");
        DetailCompatLabel.Text = Ui.T("Details.Compat");

        if (GamesList.View is GridView gv)
            SetGridViewHeaders(gv);

        BuildGithubFooter();
    }

    private void BuildGithubFooter()
    {
        const string authorUrl = "https://github.com/PotJoke";
        const string repoUrl = "https://github.com/PotJoke/LizardW2Hack";

        GithubFooter.Inlines.Clear();
        GithubFooter.Inlines.Add(new Run(Ui.T("Github.Prefix") + " "));
        var linkAuthor = new Hyperlink(new Run("PotJoke"))
        {
            NavigateUri = new Uri(authorUrl)
        };
        linkAuthor.ToolTip = Ui.T("Github.AuthorTooltip");
        linkAuthor.RequestNavigate += Github_RequestNavigate;
        GithubFooter.Inlines.Add(linkAuthor);
        GithubFooter.Inlines.Add(new Run(" · "));
        var linkRepo = new Hyperlink(new Run("LizardW2Hack"))
        {
            NavigateUri = new Uri(repoUrl)
        };
        linkRepo.ToolTip = Ui.T("Github.RepoTooltip");
        linkRepo.RequestNavigate += Github_RequestNavigate;
        GithubFooter.Inlines.Add(linkRepo);
    }

    private static void Github_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        Process.Start(new ProcessStartInfo(e.Uri!.AbsoluteUri) { UseShellExecute = true });
    }

    private static void SetGridViewHeaders(GridView gv)
    {
        if (gv.Columns.Count < 4)
            return;
        gv.Columns[0].Header = Ui.T("Col.Game");
        gv.Columns[1].Header = Ui.T("Col.Arch");
        gv.Columns[2].Header = Ui.T("Col.Meta");
        gv.Columns[3].Header = Ui.T("Col.Mod");
    }

    private void RefreshPayloadStatus()
    {
        var p = _install.Payload;
        if (p.ReleaseRoot == null)
        {
            PayloadStatusText.Text = Ui.T("Status.PayloadMissing");
            PayloadStatusText.Foreground = System.Windows.Media.Brushes.DarkRed;
            return;
        }

        var x64 = p.X64Dir != null ? "x64 ✓" : "x64 —";
        var x86 = p.X86Dir != null ? "x86 ✓" : "x86 —";
        PayloadStatusText.Foreground = System.Windows.Media.Brushes.DarkGreen;
        PayloadStatusText.Text = Ui.Format("Status.PayloadOk", p.ReleaseRoot, x64, x86);
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        AddFolderButton.IsEnabled = false;
        try
        {
            var discovery = new GameDiscoveryService();
            var list = await Task.Run(() => discovery.ScanDefaultLocations()).ConfigureAwait(true);
            _games.Clear();
            foreach (var g in list)
                _games.Add(g);

            PayloadStatusText.Foreground = System.Windows.Media.Brushes.DarkGreen;
            var tail = _install.Payload.ReleaseRoot != null
                ? Ui.Format("Status.ArtifactsShort", _install.Payload.ReleaseRoot)
                : "";
            PayloadStatusText.Text = Ui.Format("Status.ScanResult", list.Count, tail);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, Ui.T("Msg.ScanError"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ScanButton.IsEnabled = true;
            AddFolderButton.IsEnabled = true;
        }
    }

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new WinForms.FolderBrowserDialog
        {
            Description = Ui.T("FolderDialog.Hint"),
            UseDescriptionForTitle = true
        };

        if (dlg.ShowDialog() != WinForms.DialogResult.OK)
            return;

        AddFolderButton.IsEnabled = false;
        ScanButton.IsEnabled = false;
        try
        {
            var discovery = new GameDiscoveryService();
            var list = await Task.Run(() => discovery.ScanFolder(dlg.SelectedPath)).ConfigureAwait(true);
            foreach (var g in list)
            {
                if (_games.Any(x => string.Equals(x.GameRoot, g.GameRoot, StringComparison.OrdinalIgnoreCase)))
                    continue;
                _games.Add(g);
            }

            System.Windows.MessageBox.Show(this,
                list.Count == 0
                    ? Ui.T("Msg.FolderEmpty")
                    : Ui.Format("Msg.FolderAdded", list.Count),
                Ui.T("Msg.FolderTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            AddFolderButton.IsEnabled = true;
            ScanButton.IsEnabled = true;
        }
    }

    private void GamesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var sel = GamesList.SelectedItem as GameCandidate;
        InstallButton.IsEnabled = sel != null && sel.IsIl2Cpp;
        UninstallButton.IsEnabled = sel != null;
        FillDetails(sel);
    }

    private void FillDetails(GameCandidate? sel)
    {
        if (sel == null)
        {
            DetailTitle.Text = "";
            DetailPath.Text = "";
            DetailExe.Text = "";
            DetailCompat.Text = "";
            return;
        }

        DetailTitle.Text = sel.Title;
        DetailPath.Text = sel.GameRoot;
        DetailExe.Text = sel.ExePath;
        DetailCompat.Text =
            $"{sel.CompatibilitySummary}\n{Ui.Format("Details.ProcessArch", sel.Architecture)}\n{Ui.T("Details.Il2Cpp")}";
    }

    private void GamesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (GamesList.SelectedItem is GameCandidate)
            Install_Click(sender, e);
    }

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        if (GamesList.SelectedItem is not GameCandidate game)
            return;

        if (!_install.CanInstall(game, out var err))
        {
            System.Windows.MessageBox.Show(this, err, Ui.T("Msg.CannotInstall"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var hooksExample = Path.Combine(AppContext.BaseDirectory, "LizardHooks.txt.example");
        try
        {
            _install.Install(game, hooksExample, CopyHooksCheck.IsChecked == true);
            System.Windows.MessageBox.Show(this,
                Ui.T("Msg.InstallDone"),
                Ui.T("Msg.InstallTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            ReplaceCandidate(UpdateInstalledFlag(game, true));
            RefreshPayloadStatus();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, Ui.T("Msg.InstallError"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (GamesList.SelectedItem is not GameCandidate game)
            return;

        var r = System.Windows.MessageBox.Show(this,
            Ui.T("Msg.UninstallConfirm"),
            Ui.T("Msg.UninstallTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (r != MessageBoxResult.Yes)
            return;

        try
        {
            _install.Uninstall(game, RemoveHooksCheck.IsChecked == true);
            System.Windows.MessageBox.Show(this,
                Ui.T("Msg.UninstallDone"),
                Ui.T("Msg.UninstallDoneTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            ReplaceCandidate(UpdateInstalledFlag(game, false));
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static GameCandidate UpdateInstalledFlag(GameCandidate g, bool installed) =>
        new()
        {
            Title = g.Title,
            GameRoot = g.GameRoot,
            ExePath = g.ExePath,
            Architecture = g.Architecture,
            Is64Bit = g.Is64Bit,
            MetadataVersion = g.MetadataVersion,
            CompatibilitySummary = Il2CppMetadataReader.SummarizeCompatibility(g.MetadataVersion),
            IsIl2Cpp = g.IsIl2Cpp,
            MetadataPath = g.MetadataPath,
            LizardFilesPresent = installed
        };

    private void RelocalizeGames()
    {
        var selPath = (GamesList.SelectedItem as GameCandidate)?.GameRoot;
        var snapshot = _games.ToList();
        _games.Clear();
        foreach (var g in snapshot)
            _games.Add(CloneLocalized(g));

        if (selPath != null)
            GamesList.SelectedItem = _games.FirstOrDefault(x => x.GameRoot.Equals(selPath, StringComparison.OrdinalIgnoreCase));
    }

    private static GameCandidate CloneLocalized(GameCandidate g) =>
        new()
        {
            Title = g.Title,
            GameRoot = g.GameRoot,
            ExePath = g.ExePath,
            Architecture = g.Architecture,
            Is64Bit = g.Is64Bit,
            MetadataVersion = g.MetadataVersion,
            CompatibilitySummary = Il2CppMetadataReader.SummarizeCompatibility(g.MetadataVersion),
            IsIl2Cpp = g.IsIl2Cpp,
            MetadataPath = g.MetadataPath,
            LizardFilesPresent = g.LizardFilesPresent
        };

    private void ReplaceCandidate(GameCandidate updated)
    {
        for (var i = 0; i < _games.Count; i++)
        {
            if (!string.Equals(_games[i].GameRoot, updated.GameRoot, StringComparison.OrdinalIgnoreCase))
                continue;
            _games[i] = updated;
            GamesList.SelectedItem = updated;
            return;
        }
    }
}
