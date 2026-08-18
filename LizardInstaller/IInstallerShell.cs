using System.Collections.ObjectModel;
using LizardInstaller.Models;
using LizardInstaller.Services;

namespace LizardInstaller;

public interface IInstallerShell
{
    ObservableCollection<GameCandidate> Games { get; }
    LizardInstallService InstallService { get; }
    void OpenGame(GameCandidate game);
    void BackToList();
    void ReplaceGame(GameCandidate updated);
    void NotifyLanguageChanged();
}
