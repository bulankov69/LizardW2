using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LizardLauncher.Localization;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

/// <summary>
/// Layout without winhttp/Doorstop: start the game, wait until the process is ready, then LoadLibrary(Lizard.dll) via LizardInject.
/// Applies to Mono and Il2CPP when only Lizard DLLs are installed (no winhttp). Early Doorstop installs are unchanged.
/// </summary>
internal static class DeferredInjectLaunch
{
    private const int ReplacementProbeMs = 45_000;
    private const int ReplacementProbeStepMs = 250;
    private const int ReplacementInjectRetryMs = 12_000;
    private const int ReplacementInjectRetryStepMs = 300;
    private const int ReplacementInjectWarmupMs = 1_500;

    public static bool ShouldUseDeferredInject(GameCandidate game)
    {
        var root = game.GameRoot;
        if (!File.Exists(Path.Combine(root, "Lizard.dll")))
            return false;
        if (File.Exists(Path.Combine(root, "winhttp.dll")))
            return false;
        return true;
    }

    public static bool TryStartAndInject(ProcessStartInfo psi, GameCandidate game, out string? errorMessage)
    {
        errorMessage = null;
        LauncherDiagnosticsLog.Write(
            "DeferredInject",
            $"Start launch path='{game.ExePath}', root='{game.GameRoot}', workingDir='{psi.WorkingDirectory}', useShellExecute={psi.UseShellExecute}.");
        Process? p;
        try
        {
            p = Process.Start(psi);
        }
        catch (Exception ex)
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Process.Start failed: {ex.GetType().Name}: {ex.Message}");
            errorMessage = Ui.Format("Msg.LaunchError", ex.Message);
            return false;
        }

        if (p == null)
        {
            LauncherDiagnosticsLog.Write("DeferredInject", "Process.Start returned null process.");
            errorMessage = Ui.T("Msg.LaunchProcessNull");
            return false;
        }

        using (p)
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Starter process pid={p.Id} created.");
            if (!p.HasExited)
            {
                try
                {
                    p.WaitForInputIdle(120_000);
                    LauncherDiagnosticsLog.Write("DeferredInject", $"WaitForInputIdle completed for pid={p.Id}.");
                }
                catch
                {
                    // no message loop / elevated — continue with polling
                    LauncherDiagnosticsLog.Write("DeferredInject", $"WaitForInputIdle skipped/failed for pid={p.Id}; continue polling.");
                }
            }

            for (var i = 0; i < 120; i++)
            {
                try
                {
                    p.Refresh();
                }
                catch
                {
                    break;
                }

                if (p.HasExited)
                {
                    LauncherDiagnosticsLog.Write("DeferredInject", $"Starter pid={p.Id} exited while waiting for main window.");
                    if (TryResolveReplacementProcessAndInject(game, p, out errorMessage))
                        return true;
                    return false;
                }

                if (p.MainWindowHandle != IntPtr.Zero)
                    break;
                Thread.Sleep(500);
            }

            Thread.Sleep(500);

            try
            {
                p.Refresh();
            }
            catch
            {
                // ignore
            }

            if (p.HasExited)
            {
                LauncherDiagnosticsLog.Write("DeferredInject", $"Starter pid={p.Id} exited before injection point.");
                if (TryResolveReplacementProcessAndInject(game, p, out errorMessage))
                    return true;
                return false;
            }

            LauncherDiagnosticsLog.Write("DeferredInject", $"Injecting into starter pid={p.Id}.");
            return TryInjectDll(p.Id, game, out errorMessage);
        }
    }

    private static bool TryResolveReplacementProcessAndInject(GameCandidate game, Process starterProcess, out string? errorMessage)
    {
        errorMessage = null;
        LauncherDiagnosticsLog.Write(
            "DeferredInject",
            $"Resolving replacement for starter pid={starterProcess.Id}, exitCode={TryReadExitCode(starterProcess)}.");
        if (TryFindReplacementProcessId(game, starterProcess.Id, out var replacementPid))
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Replacement process found: pid={replacementPid}. Injecting with retries.");
            var ok = TryInjectReplacementWithRetry(game, starterProcess.Id, replacementPid, out var finalPid, out var injectError);
            if (ok && finalPid > 0)
            {
                LauncherDiagnosticsLog.Write("DeferredInject", $"Replacement inject success pid={finalPid}.");
                return true;
            }

            errorMessage = string.IsNullOrWhiteSpace(injectError)
                ? Ui.Format("Msg.DeferredInjectGameExitedEarlyDetail",
                    starterProcess.Id.ToString(CultureInfo.InvariantCulture),
                    TryReadExitCode(starterProcess),
                    $"yes (pid {(finalPid > 0 ? finalPid : replacementPid).ToString(CultureInfo.InvariantCulture)})")
                : $"{injectError} {Ui.Format("Msg.DeferredInjectGameExitedEarlyDetail",
                    starterProcess.Id.ToString(CultureInfo.InvariantCulture),
                    TryReadExitCode(starterProcess),
                    $"yes (pid {(finalPid > 0 ? finalPid : replacementPid).ToString(CultureInfo.InvariantCulture)})")}";
            LauncherDiagnosticsLog.Write(
                "DeferredInject",
                $"Replacement inject failed lastPid={(finalPid > 0 ? finalPid : replacementPid)}. reason='{injectError ?? "(none)"}'.");
            return false;
        }

        LauncherDiagnosticsLog.Write("DeferredInject", "Replacement process not found.");
        errorMessage = Ui.Format(
            "Msg.DeferredInjectGameExitedEarlyDetail",
            starterProcess.Id.ToString(CultureInfo.InvariantCulture),
            TryReadExitCode(starterProcess),
            "no");
        return false;
    }

    private static bool TryInjectReplacementWithRetry(GameCandidate game, int starterPid, int firstPid, out int finalPid, out string? errorMessage)
    {
        finalPid = firstPid;
        var timeoutAt = Environment.TickCount64 + ReplacementInjectRetryMs;
        var currentPid = firstPid;
        string? lastError = null;

        while (Environment.TickCount64 < timeoutAt)
        {
            LauncherDiagnosticsLog.Write(
                "DeferredInject",
                $"Waiting {ReplacementInjectWarmupMs}ms before inject attempt pid={currentPid}.");
            Thread.Sleep(ReplacementInjectWarmupMs);

            finalPid = currentPid;
            if (TryInjectDll(currentPid, game, out errorMessage))
                return true;

            lastError = errorMessage;
            LauncherDiagnosticsLog.Write(
                "DeferredInject",
                $"Replacement inject attempt failed pid={currentPid}. reason='{errorMessage ?? "(none)"}'. Searching next candidate.");

            if (!TryFindReplacementProcessId(game, starterPid, out var nextPid))
                break;

            if (nextPid == currentPid)
            {
                Thread.Sleep(ReplacementInjectRetryStepMs);
                continue;
            }

            currentPid = nextPid;
            Thread.Sleep(ReplacementInjectRetryStepMs);
        }

        errorMessage = lastError;
        return false;
    }

    private static bool TryFindReplacementProcessId(GameCandidate game, int starterPid, out int replacementPid)
    {
        replacementPid = 0;
        var exeName = Path.GetFileNameWithoutExtension(game.ExePath);
        if (string.IsNullOrWhiteSpace(exeName))
            return false;

        var expectedExePath = Path.GetFullPath(game.ExePath);
        var expectedDir = Path.GetDirectoryName(expectedExePath) ?? "";
        var timeoutAt = Environment.TickCount64 + ReplacementProbeMs;

        while (Environment.TickCount64 < timeoutAt)
        {
            var candidates = Process.GetProcessesByName(exeName);
            var fallbackPid = 0;
            foreach (var candidate in candidates)
            {
                using (candidate)
                {
                    if (candidate.Id == starterPid)
                        continue;
                    if (candidate.HasExited)
                        continue;
                    if (!TryGetMainModulePath(candidate, out var candidatePath))
                    {
                        // Fallback if process name matches but module path is currently inaccessible.
                        fallbackPid = candidate.Id;
                        continue;
                    }

                    var normalizedCandidatePath = Path.GetFullPath(candidatePath);
                    if (string.Equals(normalizedCandidatePath, expectedExePath, StringComparison.OrdinalIgnoreCase))
                    {
                        replacementPid = candidate.Id;
                        LauncherDiagnosticsLog.Write(
                            "DeferredInject",
                            $"Replacement candidate matched exact path: pid={replacementPid}, path='{candidatePath}'.");
                        return true;
                    }

                    var candidateDir = Path.GetDirectoryName(normalizedCandidatePath) ?? "";
                    if (string.Equals(candidateDir, expectedDir, StringComparison.OrdinalIgnoreCase))
                    {
                        fallbackPid = candidate.Id;
                    }
                }
            }

            if (fallbackPid > 0)
            {
                replacementPid = fallbackPid;
                LauncherDiagnosticsLog.Write(
                    "DeferredInject",
                    $"Replacement fallback candidate matched by exe name/directory: pid={replacementPid}, expectedPath='{expectedExePath}'.");
                return true;
            }

            Thread.Sleep(ReplacementProbeStepMs);
        }

        return false;
    }

    private static bool TryGetMainModulePath(Process process, out string path)
    {
        path = "";
        try
        {
            var mm = process.MainModule;
            if (mm == null || string.IsNullOrWhiteSpace(mm.FileName))
                return false;
            path = mm.FileName;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string TryReadExitCode(Process process)
    {
        try
        {
            process.Refresh();
            if (process.HasExited)
                return process.ExitCode.ToString(CultureInfo.InvariantCulture);
        }
        catch
        {
            // ignore
        }

        return "?";
    }

    private static bool TryInjectDll(int pid, GameCandidate game, out string? errorMessage)
    {
        errorMessage = null;
        var dllPath = Path.GetFullPath(Path.Combine(game.GameRoot, "Lizard.dll"));
        if (!File.Exists(dllPath))
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Inject aborted: missing dll '{dllPath}'.");
            errorMessage = Ui.T("Msg.DeferredInjectMissingLizardDll");
            return false;
        }

        var injectExe = LizardInstallService.GetInjectToolPath(game.Is64Bit);
        if (!File.Exists(injectExe))
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Inject helper missing: '{injectExe}'.");
            errorMessage = Ui.Format("Err.MissingInjectTool", injectExe);
            return false;
        }

        try
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Starting inject helper='{injectExe}' targetPid={pid} dll='{dllPath}'.");
            using var inj = Process.Start(new ProcessStartInfo
            {
                FileName = injectExe,
                ArgumentList = { pid.ToString(CultureInfo.InvariantCulture), dllPath },
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            });

            if (inj == null)
            {
                LauncherDiagnosticsLog.Write("DeferredInject", "Inject helper start returned null process.");
                errorMessage = Ui.T("Msg.InjectProcessNull");
                return false;
            }

            inj.WaitForExit(45_000);
            if (!inj.HasExited)
            {
                try
                {
                    inj.Kill(entireProcessTree: true);
                }
                catch
                {
                    // ignore
                }

                LauncherDiagnosticsLog.Write("DeferredInject", $"Inject helper timeout for targetPid={pid}.");
                errorMessage = Ui.T("Msg.InjectTimeout");
                return false;
            }

            var stderr = inj.StandardError.ReadToEnd().Trim();
            var stdout = inj.StandardOutput.ReadToEnd().Trim();
            LauncherDiagnosticsLog.Write(
                "DeferredInject",
                $"Inject helper exitCode={inj.ExitCode}, targetPid={pid}, stdout='{stdout}', stderr='{stderr}'.");

            if (inj.ExitCode != 0)
            {
                var tail = string.IsNullOrEmpty(stderr) ? stdout : stderr;
                if (string.IsNullOrEmpty(tail))
                    errorMessage = Ui.Format("Msg.InjectFailedCode", inj.ExitCode);
                else
                    errorMessage = Ui.Format("Msg.InjectFailedDetail", inj.ExitCode, tail);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            LauncherDiagnosticsLog.Write("DeferredInject", $"Inject helper spawn failed: {ex.GetType().Name}: {ex.Message}");
            errorMessage = Ui.Format("Msg.InjectSpawnError", ex.Message);
            return false;
        }
    }
}
