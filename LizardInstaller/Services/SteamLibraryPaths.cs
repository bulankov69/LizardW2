using System.Text.RegularExpressions;

namespace LizardInstaller.Services;

internal static class SteamLibraryPaths
{
    private static readonly Regex PathRegex = new(
        "\"path\"\\s+\"([^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(2));

    public static IEnumerable<string> EnumerateSteamRoots()
    {
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrEmpty(pf86))
        {
            var steam = Path.Combine(pf86, "Steam");
            if (Directory.Exists(steam))
                yield return steam;
        }

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(pf))
        {
            var steamAlt = Path.Combine(pf, "Steam");
            if (Directory.Exists(steamAlt))
                yield return steamAlt;
        }
    }

    public static IEnumerable<string> EnumerateLibraryFoldersFromVdf()
    {
        foreach (var steam in EnumerateSteamRoots())
        {
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf))
                continue;

            string text;
            try
            {
                text = File.ReadAllText(vdf);
            }
            catch
            {
                continue;
            }

            foreach (Match m in PathRegex.Matches(text))
            {
                var raw = m.Groups[1].Value.Replace(@"\\", @"\", StringComparison.Ordinal);
                if (Directory.Exists(raw))
                    yield return raw;
            }
        }
    }

    public static IEnumerable<string> EnumerateSteamCommonRoots()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in EnumerateLibraryFoldersFromVdf())
        {
            var common = Path.Combine(root, "steamapps", "common");
            if (seen.Add(common) && Directory.Exists(common))
                yield return common;
        }

        foreach (var steam in EnumerateSteamRoots())
        {
            var common = Path.Combine(steam, "steamapps", "common");
            if (seen.Add(common) && Directory.Exists(common))
                yield return common;
        }
    }
}
