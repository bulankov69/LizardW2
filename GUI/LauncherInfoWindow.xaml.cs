using System.Diagnostics;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Navigation;
using LizardLauncher.Localization;

namespace LizardLauncher;

public partial class LauncherInfoWindow : Window
{
    public LauncherInfoWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyTexts();
    }

    private void ApplyTexts()
    {
        Title = Ui.T("LauncherInfo.WindowTitle");
        TitleLabel.Text = Ui.T("LauncherInfo.Title");
        CloseButton.Content = Ui.T("LauncherInfo.Btn.Close");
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

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
