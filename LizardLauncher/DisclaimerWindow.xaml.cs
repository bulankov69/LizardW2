using System.Windows;
using LizardLauncher.Localization;

namespace LizardLauncher;

public partial class DisclaimerWindow : Window
{
    public DisclaimerWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyTexts();
    }

    private void ApplyTexts()
    {
        Title = Ui.T("Disclaimer.WindowTitle");
        TitleLabel.Text = Ui.T("Disclaimer.Heading");
        BodyText.Text = Ui.T("Disclaimer.Body");
        DontShowAgain.Content = Ui.T("Disclaimer.Checkbox");
        OkButton.Content = Ui.T("Disclaimer.Ok");
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (DontShowAgain.IsChecked == true)
            DisclaimerStorage.SetDismissed(true);
        DialogResult = true;
    }
}
