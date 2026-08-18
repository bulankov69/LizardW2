using LizardLauncher.Localization;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

public sealed class LizardInstallService
{
    public const string Il2CppDoorstopDll = "Doorstop.dll";
    public const string MonoDoorstopDll = "Doorstop.Mono.dll";

    private static readonly string[] SharedPayloadNames =
    {
        "Lizard.dll",
        "LizardMetadataBridge.dll",
        "winhttp.dll"
    };

    private static readonly string[] UninstallFileNames =
    {
        "Lizard.dll",
        "LizardMetadataBridge.dll",
        "winhttp.dll",
        "doorstop_config.ini",
        Il2CppDoorstopDll,
        MonoDoorstopDll,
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

    private static IEnumerable<(string SrcName, string DestName)> CopyPlan(GameScriptingKind scripting)
    {
        foreach (var name in SharedPayloadNames)
            yield return (name, name);

        if (scripting == GameScriptingKind.Mono)
        {
            yield return (MonoDoorstopDll, MonoDoorstopDll);
            yield return ("doorstop_config.mono.ini", "doorstop_config.ini");
        }
        else
        {
            yield return (Il2CppDoorstopDll, Il2CppDoorstopDll);
            yield return ("doorstop_config.ini", "doorstop_config.ini");
        }
    }

    public bool CanInstall(GameCandidate game, out string? error)
    {
        error = null;
        var src = GetSourceFolderForGame(game);
        if (src == null)
        {
            error = game.Is64Bit ? Ui.T("Err.NoX64") : Ui.T("Err.NoX86");
            return false;
        }

        foreach (var (srcName, _) in CopyPlan(game.ScriptingKind))
        {
            var path = Path.Combine(src, srcName);
            if (!File.Exists(path))
            {
                error = Ui.Format("Err.MissingPayloadFile", srcName);
                return false;
            }
        }

        return true;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // best-effort
        }
    }

    public void Install(GameCandidate game, string? hooksExamplePath, bool copyHooksIfMissing)
    {
        if (!CanInstall(game, out var err))
            throw new InvalidOperationException(err);

        var src = GetSourceFolderForGame(game)!;

        if (game.ScriptingKind == GameScriptingKind.Mono)
            TryDeleteFile(Path.Combine(game.GameRoot, Il2CppDoorstopDll));
        else
            TryDeleteFile(Path.Combine(game.GameRoot, MonoDoorstopDll));

        foreach (var (srcName, destName) in CopyPlan(game.ScriptingKind))
        {
            var from = Path.Combine(src, srcName);
            var to = Path.Combine(game.GameRoot, destName);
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
        foreach (var name in UninstallFileNames)
        {
            var path = Path.Combine(game.GameRoot, name);
            TryDeleteFile(path);
        }

        if (removeHooks)
        {
            var hooks = Path.Combine(game.GameRoot, "LizardHooks.txt");
            TryDeleteFile(hooks);
        }
    }
}
