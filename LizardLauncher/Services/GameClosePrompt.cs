using LizardLauncher.Localization;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

internal static class GameClosePrompt
{
    public static void TryCloseWithConfirmation(System.Windows.Window? owner, GameCandidate game)
    {
        if (!GameRunningProbe.IsExeRunning(game.ExePath))
        {
            System.Windows.MessageBox.Show(owner,
                Ui.T("Msg.CloseGameNotRunning"),
                Ui.T("Msg.CloseGameTitle"),
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        var r = System.Windows.MessageBox.Show(owner,
            Ui.T("Msg.CloseGameConfirm"),
            Ui.T("Msg.CloseGameTitle"),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (r != System.Windows.MessageBoxResult.Yes)
            return;

        if (!GameRunningProbe.TryKillGame(game.ExePath, out var err))
        {
            System.Windows.MessageBox.Show(owner,
                string.IsNullOrEmpty(err) ? Ui.T("Msg.CloseGameNotRunning") : err,
                Ui.T("Msg.Error"),
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        game.IsRunning = false;
    }
}
