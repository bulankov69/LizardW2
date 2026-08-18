using System.Text.Json;
using LizardLauncher.Models;

namespace LizardLauncher;

internal static class LauncherFavoritesStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.favorites.json");

    private static readonly object Gate = new();
    private static HashSet<string>? _roots;

    /// <summary>Caller must hold <see cref="Gate"/>.</summary>
    private static HashSet<string> LoadOrCreateUnderLock()
    {
        if (_roots != null)
            return _roots;
        _roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(FilePath))
                return _roots;
            var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FilePath));
            if (list == null)
                return _roots;
            foreach (var p in list)
            {
                var n = NormalizePath(p);
                if (!string.IsNullOrEmpty(n))
                    _roots.Add(n);
            }
        }
        catch
        {
            _roots.Clear();
        }

        return _roots;
    }

    private static void PersistLocked(HashSet<string> roots)
    {
        var ordered = roots.ToList();
        ordered.Sort(StringComparer.OrdinalIgnoreCase);
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(ordered, JsonOptions));
    }

    public static bool IsFavorite(string gameRoot)
    {
        var n = NormalizePath(gameRoot);
        if (string.IsNullOrEmpty(n))
            return false;
        lock (Gate)
            return LoadOrCreateUnderLock().Contains(n);
    }

    public static void SetFavorite(string gameRoot, bool favorite)
    {
        var n = NormalizePath(gameRoot);
        if (string.IsNullOrEmpty(n))
            return;
        lock (Gate)
        {
            var set = LoadOrCreateUnderLock();
            if (favorite)
                set.Add(n);
            else
                set.Remove(n);
            PersistLocked(set);
        }
    }

    public static GameCandidate ApplyStoredFavorite(GameCandidate g)
    {
        var fav = IsFavorite(g.GameRoot);
        return g.IsFavorite == fav ? g : g.WithFavorite(fav);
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
