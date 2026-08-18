using System.Windows;
using LizardLauncher.Localization;

namespace LizardLauncher.Views;

public partial class InstallUninstallOptionsDialog : Window
{
    public bool DeferredInjectAfterLaunch => DeferredInjectInstallCheckBox.IsChecked == true;

    public bool RemoveHooks => RemoveHooksCheckBox.IsChecked == true;

    public InstallUninstallOptionsDialog(bool isUninstall, bool deferredInjectAfterLaunch, bool removeHooks)
    {
        InitializeComponent();

        DeferredInjectInstallCheckBox.Content = Ui.T("Chk.DeferredInjectInstall");
        RemoveHooksCheckBox.Content = Ui.T("Chk.RemoveHooks");

        TitleTextBlock.Text = isUninstall ? Ui.T("Msg.UninstallDoneTitle") : Ui.T("Msg.InstallTitle");
        MessageTextBlock.Text = isUninstall ? Ui.T("Msg.UninstallOptions") : Ui.T("Msg.InstallOptions");
        Title = TitleTextBlock.Text;

        DeferredInjectInstallCheckBox.IsChecked = deferredInjectAfterLaunch;
        RemoveHooksCheckBox.IsChecked = removeHooks;

        // Only show relevant options for the action.
        DeferredInjectInstallCheckBox.IsEnabled = !isUninstall;
        RemoveHooksCheckBox.IsEnabled = isUninstall;

        OkButton.Content = isUninstall ? Ui.T("Btn.Uninstall") : Ui.T("Btn.Install");
        CancelButton.Content = Ui.T("Btn.Cancel");

        if (!isUninstall)
            RemoveHooksCheckBox.IsChecked = false;
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}

