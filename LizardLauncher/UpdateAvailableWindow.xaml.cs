using System.Windows;
using LizardLauncher.Localization;

namespace LizardLauncher;

public partial class UpdateAvailableWindow : Window
{
    private readonly string _remoteTag;
    private readonly string _localVersion;

    public UpdateAvailableWindow(string remoteTag, string localVersion)
    {
        _remoteTag = remoteTag;
        _localVersion = localVersion;
        InitializeComponent();
        Loaded += (_, _) => ApplyTexts();
    }

    private void ApplyTexts()
    {
        Title = Ui.T("Update.WindowTitle");
        TitleLabel.Text = Ui.T("Update.Available.Title");
        BodyText.Text = Ui.Format("Update.Available.Body", _remoteTag, _localVersion);
        LaterButton.Content = Ui.T("Update.Btn.Later");
        DownloadButton.Content = Ui.T("Update.Btn.Download");
    }

    private void Download_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Later_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
