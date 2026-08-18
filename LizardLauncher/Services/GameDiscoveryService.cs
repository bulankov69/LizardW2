using System.Collections.Concurrent;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

public sealed class GameDiscoveryService
{
    public IReadOnlyList<GameCandidate> ScanDefaultLocations(CancellationToken cancellationToken = default)
    {
        var roots = new List<string>();
        roots.AddRange(SteamLibraryPaths.EnumerateSteamCommonRoots());

        var epic = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Epic Games");
        if (Directory.Exists(epic))
            roots.Add(epic);

        var gog = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "GOG Galaxy", "Games");
        if (Directory.Exists(gog))
            roots.Add(gog);

        var bag = new ConcurrentBag<GameCandidate>();
        Parallel.ForEach(
            roots,
            new ParallelOptions { CancellationToken = cancellationToken },
            root =>
            {
                var kind = ClassifyStorefrontRoot(root);
                foreach (var c in ScanTree(root, kind, cancellationToken))
                    bag.Add(c);
            });

        return Deduplicate(bag);
    }

    public IReadOnlyList<GameCandidate> ScanFolder(string rootFolder, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(rootFolder))
            return Array.Empty<GameCandidate>();

        var bag = new ConcurrentBag<GameCandidate>();
        foreach (var c in ScanTree(rootFolder, GameSourceKind.CustomFolder, cancellationToken))
            bag.Add(c);

        return Deduplicate(bag);
    }

    private static IReadOnlyList<GameCandidate> Deduplicate(ConcurrentBag<GameCandidate> bag)
    {
        var map = new Dictionary<string, GameCandidate>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in bag)
        {
            if (!map.ContainsKey(c.GameRoot))
                map[c.GameRoot] = c;
        }

        return map.Values
            .OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static GameSourceKind ClassifyStorefrontRoot(string rootPath)
    {
        if (string.IsNullOrEmpty(rootPath))
            return GameSourceKind.Other;

        var normalized = rootPath.Replace('\\', '/').TrimEnd('/');

        if (normalized.Contains("/steamapps/common", StringComparison.OrdinalIgnoreCase))
            return GameSourceKind.Steam;

        if (normalized.Contains("/gog galaxy/games", StringComparison.OrdinalIgnoreCase))
            return GameSourceKind.GogGalaxy;

        if (normalized.Contains("/epic games/", StringComparison.OrdinalIgnoreCase) ||
            normalized.EndsWith("/epic games", StringComparison.OrdinalIgnoreCase))
            return GameSourceKind.EpicGames;

        return GameSourceKind.Other;
    }

    private static IEnumerable<GameCandidate> ScanTree(string root, GameSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        foreach (var gameRoot in EnumerateGameRoots(root, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var c = TryBuildCandidate(gameRoot, sourceKind);
            if (c != null)
                yield return c;
        }
    }

    private static List<string> EnumerateGameRoots(string root, CancellationToken cancellationToken)
    {
        var results = new List<string>();
        if (!Directory.Exists(root))
            return results;

        if (File.Exists(Path.Combine(root, "GameAssembly.dll")))
        {
            results.Add(root);
            return results;
        }

        try
        {
            foreach (var sub in Directory.EnumerateDirectories(root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (File.Exists(Path.Combine(sub, "GameAssembly.dll")))
                    results.Add(sub);
            }
        }
        catch { }

        try
        {
            foreach (var sub in Directory.EnumerateDirectories(root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var deep in Directory.EnumerateDirectories(sub))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (File.Exists(Path.Combine(deep, "GameAssembly.dll")))
                        results.Add(deep);
                }
            }
        }
        catch { }

        return results
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static GameCandidate? TryBuildCandidate(string gameRoot, GameSourceKind sourceKind)
    {
        var ga = Path.Combine(gameRoot, "GameAssembly.dll");
        if (!File.Exists(ga))
            return null;

        var metadataPath = FindGlobalMetadata(gameRoot);
        if (metadataPath == null)
            return null;

        var exePath = PickMainExe(gameRoot);
        if (exePath == null || !File.Exists(exePath))
            return null;

        var machine = PeImage.ReadMachine(exePath);
        if (machine is not ushort m)
            return null;

        var is64 = m == PeImage.MachineAmd64;
        var is32 = m == PeImage.MachineI386;
        if (!is64 && !is32)
            return null;

        var metaVer = Il2CppMetadataReader.TryReadVersion(metadataPath);
        var compat = Il2CppMetadataReader.SummarizeCompatibility(metaVer);

        var title = Path.GetFileNameWithoutExtension(exePath);
        var lizardDll = Path.Combine(gameRoot, "Lizard.dll");
        var lizardPresent = File.Exists(lizardDll);

        return new GameCandidate
        {
            SourceKind = sourceKind,
            Title = title,
            GameRoot = gameRoot,
            ExePath = exePath,
            Architecture = PeImage.MachineToArchName(m),
            Is64Bit = is64,
            MetadataVersion = metaVer,
            CompatibilitySummary = compat,
            IsIl2Cpp = true,
            MetadataPath = metadataPath,
            LizardFilesPresent = lizardPresent
        };
    }

    private static string? FindGlobalMetadata(string gameRoot)
    {
        try
        {
            foreach (var dataDir in Directory.EnumerateDirectories(gameRoot, "*_Data"))
            {
                var p = Path.Combine(dataDir, "il2cpp_data", "Metadata", "global-metadata.dat");
                if (File.Exists(p))
                    return p;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static string? PickMainExe(string gameRoot)
    {
        string[] exes;
        try
        {
            exes = Directory.GetFiles(gameRoot, "*.exe");
        }
        catch
        {
            return null;
        }

        static bool IsJunk(string name) =>
            name.Contains("UnityCrashHandler", StringComparison.OrdinalIgnoreCase)
            || name.Contains("crashhandler", StringComparison.OrdinalIgnoreCase)
            || name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
            || name.Contains("setup", StringComparison.OrdinalIgnoreCase);

        var filtered = exes
            .Where(p => !IsJunk(Path.GetFileName(p)))
            .ToList();

        if (filtered.Count == 0)
            return exes.FirstOrDefault();

        var dirName = new DirectoryInfo(gameRoot).Name;
        var matchName = filtered.FirstOrDefault(p =>
            string.Equals(Path.GetFileNameWithoutExtension(p), dirName, StringComparison.OrdinalIgnoreCase));
        if (matchName != null)
            return matchName;

        return filtered
            .Select(p => new FileInfo(p))
            .OrderByDescending(f => f.Length)
            .First()
            .FullName;
    }
}
