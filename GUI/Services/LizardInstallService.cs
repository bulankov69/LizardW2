using LizardLauncher.Localization;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

public sealed class LizardInstallService
{
    private static readonly string[] PayloadFiles =
    {
        "Lizard.dll",
        "Doorstop.dll",
        "doorstop_config.ini",
        "winhttp.dll"
    };

    public PayloadLayout.ResolvedPayload Payload { get; }

    public LizardInstallService()
    {
        var baseDir = AppContext.BaseDirectory;
        Payload = PayloadLayout.Resolve(baseDir);
    }

    public string? GetSourceFolderForGame(GameCandidate game)
    {
        if (game.Is64Bit)
            return Payload.X64Dir;
        return Payload.X86Dir;
    }

    /// <summary>
    /// Folder under the release root that matches <b>this</b> process bitness (x64 vs Win32 payload).
    /// NativeLibrary / P/Invoke requires this — not the game's architecture.
    /// </summary>
    public string? GetNativePayloadFolderForLauncherProcess() =>
        Environment.Is64BitProcess ? Payload.X64Dir : Payload.X86Dir;

    public bool CanInstall(GameCandidate game, out string? error)
    {
        error = null;
        var src = GetSourceFolderForGame(game);
        if (src == null)
        {
            error = game.Is64Bit ? Ui.T("Err.NoX64") : Ui.T("Err.NoX86");
            return false;
        }

        foreach (var name in PayloadFiles)
        {
            var path = Path.Combine(src, name);
            if (!File.Exists(path))
            {
                error = Ui.Format("Err.MissingPayloadFile", name);
                return false;
            }
        }

        return true;
    }

    public void Install(GameCandidate game, string? hooksExamplePath, bool copyHooksIfMissing)
    {
        if (!CanInstall(game, out var err))
            throw new InvalidOperationException(err);

        var src = GetSourceFolderForGame(game)!;
        foreach (var name in PayloadFiles)
        {
            var from = Path.Combine(src, name);
            var to = Path.Combine(game.GameRoot, name);
            File.Copy(from, to, overwrite: true);
        }

        if (copyHooksIfMissing)
        {
            var hooksTarget = Path.Combine(game.GameRoot, "LizardHooks.txt");
            if (!File.Exists(hooksTarget) && !string.IsNullOrEmpty(hooksExamplePath) && File.Exists(hooksExamplePath))
                File.Copy(hooksExamplePath, hooksTarget, overwrite: false);
        }
    }

    public void Uninstall(GameCandidate game, bool removeHooks)
    {
        foreach (var name in PayloadFiles)
        {
            var path = Path.Combine(game.GameRoot, name);
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch { }
            }
        }

        if (removeHooks)
        {
            var hooks = Path.Combine(game.GameRoot, "LizardHooks.txt");
            if (File.Exists(hooks))
            {
                try
                {
                    File.Delete(hooks);
                }
                catch { }
            }
        }
    }
}
