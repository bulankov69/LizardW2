using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Navigation;
using System.Windows.Threading;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher.Services;
using LizardLauncher.Views;

namespace LizardLauncher;

public partial class MainWindow : Window, ILauncherShell
{
    private readonly ObservableCollection<GameCandidate> _games = new();
    private readonly LizardInstallService _install = new();
    private readonly GameListView _listView;
    private readonly GameDetailView _detailView;
    private bool _statusLineShowsScan;
    private int _lastScanCount;
    private readonly DispatcherTimer _runningPollTimer;

    public MainWindow()
    {
        InitializeComponent();
        _listView = new GameListView { Shell = this };
        _detailView = new GameDetailView { Shell = this };
        _listView.BindGames(_games);
        _listView.LanguagePreferenceChanged += OnListLanguagePreferenceChanged;
        ShellContent.Content = _listView;

        _runningPollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _runningPollTimer.Tick += RunningPollTimer_OnTick;
    }

    public ObservableCollection<GameCandidate> Games => _games;

    public LizardInstallService InstallService => _install;

    public void OpenGame(GameCandidate game)
    {
        _detailView.Configure(game);
        ShellContent.Content = _detailView;
    }

    public void BackToList()
    {
        ShellContent.Content = _listView;
    }

    public void ReplaceGame(GameCandidate updated)
    {
        for (var i = 0; i < _games.Count; i++)
        {
            if (!string.Equals(_games[i].GameRoot, updated.GameRoot, StringComparison.OrdinalIgnoreCase))
                continue;
            _games[i] = updated;
            return;
        }
    }

    public void NotifyLanguageChanged()
    {
        RelocalizeGames();
        _listView.ApplyUiStrings();
        _detailView.RefreshFromShell();
        _detailView.ApplyUiStrings();
    }

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        var saved = LanguageStorage.TryLoad();
        if (saved.HasValue)
            Ui.SetLanguage(saved.Value);

        ApplyChromeStrings();
        _listView.SyncLanguageFromModel();
        _listView.ApplyUiStrings();
        RefreshPayloadStatus();

        if (!DisclaimerStorage.IsDismissed())
        {
            var disclaimer = new DisclaimerWindow { Owner = this };
            disclaimer.ShowDialog();
        }

        await _listView.RunDefaultScanAsync();

        GameRunningProbe.Refresh(_games);
        _runningPollTimer.Start();

        await CheckForUpdatesAsync();
    }

    private void MainWindow_OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _runningPollTimer.Stop();
    }

    private void RunningPollTimer_OnTick(object? sender, EventArgs e)
    {
        GameRunningProbe.Refresh(_games);
        _detailView.RefreshFromShell();
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var latest = await GitHubReleaseChecker.TryGetLatestReleaseAsync().ConfigureAwait(true);
            if (latest == null)
                return;

            if (!LooseVersionParser.TryParse(LauncherVersion.Display, out var local))
                return;

            if (latest.ParsedVersion <= local)
                return;

            var url = latest.ZipBrowserUrl ?? latest.HtmlUrl;
            var dlg = new UpdateAvailableWindow(latest.TagDisplay, LauncherVersion.Display) { Owner = this };
            if (dlg.ShowDialog() != true)
                return;

            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private void OnListLanguagePreferenceChanged(UiLanguage lang)
    {
        Ui.SetLanguage(lang);
        LanguageStorage.Save(lang);
        ApplyChromeStrings();
        NotifyLanguageChanged();
        if (_statusLineShowsScan)
            SetScanStatusLine(_lastScanCount);
        else
            RefreshPayloadStatus();
    }

    private void ApplyChromeStrings()
    {
        Title = Ui.T("Window.Title");
        AppTitleText.Text = Ui.T("App.ShortName");
        AppTaglineText.Text = Ui.T("App.Tagline");
        BuildGithubFooter();
    }

    private void BuildGithubFooter()
    {
        const string authorUrl = "https://github.com/PotJoke";
        const string repoUrl = "https://github.com/PotJoke/LizardW2Hack";

        GithubFooter.Inlines.Clear();
        var accent = (System.Windows.Media.Brush)FindResource("Brush.Accent");
        var muted = (System.Windows.Media.Brush)FindResource("Brush.Muted");
        GithubFooter.Inlines.Add(new Run(Ui.T("Github.Prefix") + " ") { Foreground = muted });
        var linkAuthor = new Hyperlink(new Run("PotJoke"))
        {
            NavigateUri = new Uri(authorUrl),
            Foreground = accent
        };
        linkAuthor.ToolTip = Ui.T("Github.AuthorTooltip");
        linkAuthor.RequestNavigate += Github_RequestNavigate;
        GithubFooter.Inlines.Add(linkAuthor);
        GithubFooter.Inlines.Add(new Run(" · ") { Foreground = muted });
        var linkRepo = new Hyperlink(new Run("LizardW2Hack"))
        {
            NavigateUri = new Uri(repoUrl),
            Foreground = accent
        };
        linkRepo.ToolTip = Ui.T("Github.RepoTooltip");
        linkRepo.RequestNavigate += Github_RequestNavigate;
        GithubFooter.Inlines.Add(linkRepo);
        GithubFooter.Inlines.Add(new Run("  ·  ") { Foreground = muted });
        GithubFooter.Inlines.Add(new Run(Ui.Format("Github.LauncherVersion", LauncherVersion.Display))
            { Foreground = accent, FontWeight = FontWeights.SemiBold });
    }

    private static void Github_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        Process.Start(new ProcessStartInfo(e.Uri!.AbsoluteUri) { UseShellExecute = true });
    }

    public void SetScanStatusLine(int count)
    {
        _statusLineShowsScan = true;
        _lastScanCount = count;
        PayloadStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        var tail = _install.Payload.ReleaseRoot != null
            ? Ui.Format("Status.ArtifactsShort", _install.Payload.ReleaseRoot)
            : "";
        PayloadStatusText.Text = Ui.Format("Status.ScanResult", count, tail);
    }

    private void RefreshPayloadStatus()
    {
        _statusLineShowsScan = false;
        var p = _install.Payload;
        if (p.ReleaseRoot == null)
        {
            PayloadStatusText.Text = Ui.T("Status.PayloadMissing");
            PayloadStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Danger");
            return;
        }

        var x64 = p.X64Dir != null ? "x64 ✓" : "x64 —";
        var x86 = p.X86Dir != null ? "x86 ✓" : "x86 —";
        PayloadStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        PayloadStatusText.Text = Ui.Format("Status.PayloadOk", p.ReleaseRoot, x64, x86);
    }

    private void RelocalizeGames()
    {
        var snapshot = _games.ToList();
        _games.Clear();
        foreach (var g in snapshot)
            _games.Add(CloneLocalized(g));
    }

    private static GameCandidate CloneLocalized(GameCandidate g) =>
        new()
        {
            SourceKind = g.SourceKind,
            Title = g.Title,
            GameRoot = g.GameRoot,
            ExePath = g.ExePath,
            Architecture = g.Architecture,
            Is64Bit = g.Is64Bit,
            MetadataVersion = g.MetadataVersion,
            CompatibilitySummary = g.ScriptingKind == GameScriptingKind.Mono
                ? Ui.T("Meta.MonoScripting")
                : Il2CppMetadataReader.SummarizeCompatibility(g.MetadataVersion),
            ScriptingKind = g.ScriptingKind,
            MetadataPath = g.MetadataPath,
            MonoManagedDirectory = g.MonoManagedDirectory,
            LizardFilesPresent = g.LizardFilesPresent,
            IsFavorite = g.IsFavorite,
            IsRunning = g.IsRunning,
        };
}
