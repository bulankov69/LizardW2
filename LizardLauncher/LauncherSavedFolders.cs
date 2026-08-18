using System.Collections.ObjectModel;
using System.Text.Json;

namespace LizardLauncher;

internal static class LauncherSavedFolders
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.custom-folders.json");

    public static IReadOnlyList<string> LoadPaths()
    {
        try
        {
            if (!File.Exists(FilePath))
                return Array.Empty<string>();
            var json = File.ReadAllText(FilePath);
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return list ?? new List<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>Remember a folder chosen in the picker (deduped by full path).</summary>
    public static void RememberFolder(string chosenPath)
    {
        try
        {
            var normalized = NormalizePath(chosenPath);
            if (string.IsNullOrEmpty(normalized))
                return;

            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in LoadPaths())
            {
                var n = NormalizePath(p);
                if (!string.IsNullOrEmpty(n))
                    set.Add(n);
            }

            set.Add(normalized);
            Persist(set.ToList());
        }
        catch
        {
            // ignore persistence errors
        }
    }

    public static async Task MergeFolderIntoGamesAsync(
        string folderPath,
        ObservableCollection<Models.GameCandidate> games)
    {
        var normalized = NormalizePath(folderPath);
        if (string.IsNullOrEmpty(normalized) || !Directory.Exists(normalized))
            return;

        var discovery = new Services.GameDiscoveryService();
        var list = await Task.Run(() => discovery.ScanFolder(normalized)).ConfigureAwait(true);
        foreach (var g in list)
        {
            if (games.Any(x => string.Equals(x.GameRoot, g.GameRoot, StringComparison.OrdinalIgnoreCase)))
                continue;
            games.Add(g);
        }
    }

    /// <summary>After base scan clears the list; re-scan every saved folder and merge entries.</summary>
    public static async Task MergeSavedFoldersIntoGamesAsync(ObservableCollection<Models.GameCandidate> games)
    {
        foreach (var p in LoadPaths())
            await MergeFolderIntoGamesAsync(p, games).ConfigureAwait(true);
    }

    private static void Persist(List<string> orderedUnique)
    {
        orderedUnique.Sort(StringComparer.OrdinalIgnoreCase);
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(orderedUnique, JsonOptions));
    }

    private static string? NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        try
        {
            return Path.GetFullPath(path.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }
        catch
        {
            return null;
        }
    }
}
