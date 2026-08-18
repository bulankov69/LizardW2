using System.Diagnostics;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

internal static class GameRunningProbe
{
    public static void Refresh(IEnumerable<GameCandidate> games)
    {
        foreach (var g in games)
        {
            var running = IsExeRunning(g.ExePath);
            if (g.IsRunning != running)
                g.IsRunning = running;
        }
    }

    public static bool IsExeRunning(string? exePath)
    {
        var sink = new List<Process>();
        try
        {
            CollectMatchingProcesses(exePath, sink);
            return sink.Count > 0;
        }
        finally
        {
            foreach (var p in sink)
                p.Dispose();
        }
    }

    /// <summary>Kill all processes whose image path matches <paramref name="exePath"/>.</summary>
    /// <returns>false if none matched or kill threw.</returns>
    public static bool TryKillGame(string? exePath, out string? errorMessage)
    {
        errorMessage = null;
        var sink = new List<Process>();
        try
        {
            CollectMatchingProcesses(exePath, sink);
            if (sink.Count == 0)
                return false;

            foreach (var p in sink)
            {
                try
                {
                    p.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    errorMessage = ex.Message;
                    return false;
                }
            }

            return true;
        }
        finally
        {
            foreach (var p in sink)
                p.Dispose();
        }
    }

    private static void CollectMatchingProcesses(string? exePath, ICollection<Process> sink)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return;

        string full;
        try
        {
            full = Path.GetFullPath(exePath);
        }
        catch
        {
            return;
        }

        var baseName = Path.GetFileNameWithoutExtension(full);
        if (string.IsNullOrEmpty(baseName))
            return;

        Process[] list = Process.GetProcessesByName(baseName);
        foreach (var p in list)
        {
            try
            {
                var path = p.MainModule?.FileName;
                if (string.IsNullOrEmpty(path))
                {
                    p.Dispose();
                    continue;
                }

                string fullProc;
                try
                {
                    fullProc = Path.GetFullPath(path);
                }
                catch
                {
                    p.Dispose();
                    continue;
                }

                if (string.Equals(fullProc, full, StringComparison.OrdinalIgnoreCase))
                    sink.Add(p);
                else
                    p.Dispose();
            }
            catch
            {
                p.Dispose();
            }
        }
    }
}
