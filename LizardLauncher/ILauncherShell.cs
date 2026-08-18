using System.Collections.ObjectModel;
using LizardLauncher.Models;
using LizardLauncher.Services;

namespace LizardLauncher;

public interface ILauncherShell
{
    ObservableCollection<GameCandidate> Games { get; }
    LizardInstallService InstallService { get; }
    void OpenGame(GameCandidate game);
    void BackToList();
    void ReplaceGame(GameCandidate updated);
    void NotifyLanguageChanged();
}
