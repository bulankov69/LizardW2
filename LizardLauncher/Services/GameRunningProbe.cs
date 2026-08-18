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
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return false;

        string full;
        try
        {
            full = Path.GetFullPath(exePath);
        }
        catch
        {
            return false;
        }

        var baseName = Path.GetFileNameWithoutExtension(full);
        if (string.IsNullOrEmpty(baseName))
            return false;

        Process[]? list = null;
        try
        {
            list = Process.GetProcessesByName(baseName);
            foreach (var p in list)
            {
                try
                {
                    var path = p.MainModule?.FileName;
                    if (string.IsNullOrEmpty(path))
                        continue;
                    string fullProc;
                    try
                    {
                        fullProc = Path.GetFullPath(path);
                    }
                    catch
                    {
                        continue;
                    }

                    if (string.Equals(fullProc, full, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch
                {
                    // Access denied or 32/64-bit WOW mismatch — skip
                }
            }
        }
        finally
        {
            if (list != null)
            {
                foreach (var p in list)
                    p.Dispose();
            }
        }

        return false;
    }
}
