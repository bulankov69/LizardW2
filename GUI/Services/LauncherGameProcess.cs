using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Windows;
using LizardLauncher.Localization;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

internal static class LauncherGameProcess
{
    public static bool TryStart(GameCandidate game, bool quietLaunch, out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(game.ExePath) || !File.Exists(game.ExePath))
        {
            errorMessage = Ui.T("Msg.ExeMissing");
            return false;
        }

        try
        {
            var workDir = Path.GetDirectoryName(game.ExePath);
            var psi = new ProcessStartInfo
            {
                FileName = game.ExePath,
                WorkingDirectory = string.IsNullOrEmpty(workDir) ? game.GameRoot : workDir,
            };
            if (quietLaunch)
            {
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
                {
                    if (entry.Key is not string sk)
                        continue;
                    psi.Environment[sk] = entry.Value?.ToString() ?? "";
                }

                psi.Environment["LIZARD_QUIET_LAUNCH"] = "1";
            }
            else
            {
                psi.UseShellExecute = true;
            }

            if (DeferredInjectLaunch.ShouldUseDeferredInject(game))
                return DeferredInjectLaunch.TryStartAndInject(psi, game, out errorMessage);

            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = Ui.Format("Msg.LaunchError", ex.Message);
            return false;
        }
    }

    public static void ShowLaunchError(Window? owner, string message)
    {
        System.Windows.MessageBox.Show(owner, message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
