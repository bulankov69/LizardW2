using System.Collections.Concurrent;
using LizardLauncher.Localization;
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

    private static IEnumerable<string> EnumeratePotentialGameRoots(string root, CancellationToken cancellationToken)
    {
        var list = new List<string> { root };
        try
        {
            foreach (var sub in Directory.EnumerateDirectories(root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                list.Add(sub);
                foreach (var deep in Directory.EnumerateDirectories(sub))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    list.Add(deep);
                }
            }
        }
        catch { }

        foreach (var p in list)
            yield return p;
    }

    private static List<string> EnumerateGameRoots(string root, CancellationToken cancellationToken)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in EnumeratePotentialGameRoots(root, cancellationToken))
        {
            if (File.Exists(Path.Combine(dir, "GameAssembly.dll")))
                set.Add(dir);
        }

        foreach (var dir in EnumeratePotentialGameRoots(root, cancellationToken))
        {
            if (File.Exists(Path.Combine(dir, "GameAssembly.dll")))
                continue;
            if (HasUnityMonoManaged(dir))
                set.Add(dir);
        }

        return set.ToList();
    }

    private static bool HasUnityMonoManaged(string gameRoot)
    {
        try
        {
            foreach (var dataDir in Directory.EnumerateDirectories(gameRoot, "*_Data", SearchOption.TopDirectoryOnly))
            {
                if (File.Exists(Path.Combine(dataDir, "Managed", "Assembly-CSharp.dll")))
                    return true;
            }
        }
        catch { }

        return false;
    }

    private static GameCandidate? TryBuildCandidate(string gameRoot, GameSourceKind sourceKind)
    {
        if (File.Exists(Path.Combine(gameRoot, "GameAssembly.dll")))
            return TryBuildIl2CppCandidate(gameRoot, sourceKind);

        if (HasUnityMonoManaged(gameRoot))
            return TryBuildMonoCandidate(gameRoot, sourceKind);

        return null;
    }

    private static bool TryPickUnityProcessMachine(string gameRoot, string exePath, string? preferredNativeDll,
        out ushort machine)
    {
        machine = 0;
        if (!string.IsNullOrEmpty(preferredNativeDll) && File.Exists(preferredNativeDll))
        {
            var pm = PeImage.ReadMachine(preferredNativeDll);
            if (pm is ushort p && (p == PeImage.MachineAmd64 || p == PeImage.MachineI386))
            {
                machine = p;
                return true;
            }
        }

        var unityPlayer = Path.Combine(gameRoot, "UnityPlayer.dll");
        if (File.Exists(unityPlayer))
        {
            var um = PeImage.ReadMachine(unityPlayer);
            if (um is ushort u && (u == PeImage.MachineAmd64 || u == PeImage.MachineI386))
            {
                machine = u;
                return true;
            }
        }

        var em = PeImage.ReadMachine(exePath);
        if (em is ushort e && (e == PeImage.MachineAmd64 || e == PeImage.MachineI386))
        {
            machine = e;
            return true;
        }

        return false;
    }

    private static GameCandidate? TryBuildIl2CppCandidate(string gameRoot, GameSourceKind sourceKind)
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

        if (!TryPickUnityProcessMachine(gameRoot, exePath, ga, out var m))
            return null;

        var is64 = m == PeImage.MachineAmd64;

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
            ScriptingKind = GameScriptingKind.Il2Cpp,
            MetadataPath = metadataPath,
            LizardFilesPresent = lizardPresent,
        };
    }

    private static GameCandidate? TryBuildMonoCandidate(string gameRoot, GameSourceKind sourceKind)
    {
        if (!HasUnityMonoManaged(gameRoot))
            return null;

        var exePath = PickMainExe(gameRoot);
        if (exePath == null || !File.Exists(exePath))
            return null;

        if (!TryPickUnityProcessMachine(gameRoot, exePath, preferredNativeDll: null, out var m))
            return null;

        var is64 = m == PeImage.MachineAmd64;

        var title = Path.GetFileNameWithoutExtension(exePath);
        var lizardDll = Path.Combine(gameRoot, "Lizard.dll");
        var lizardPresent = File.Exists(lizardDll);
        var managedDir = PickMonoManagedDirectory(gameRoot);

        return new GameCandidate
        {
            SourceKind = sourceKind,
            Title = title,
            GameRoot = gameRoot,
            ExePath = exePath,
            Architecture = PeImage.MachineToArchName(m),
            Is64Bit = is64,
            MetadataVersion = null,
            CompatibilitySummary = Ui.T("Meta.MonoScripting"),
            ScriptingKind = GameScriptingKind.Mono,
            MetadataPath = null,
            MonoManagedDirectory = managedDir,
            LizardFilesPresent = lizardPresent,
        };
    }

    /// <summary>Preferred Managed folder: contains Assembly-CSharp.dll; otherwise first *_Data/Managed.</summary>
    private static string? PickMonoManagedDirectory(string gameRoot)
    {
        try
        {
            string? fallback = null;
            foreach (var dataDir in Directory.EnumerateDirectories(gameRoot, "*_Data"))
            {
                var managed = Path.Combine(dataDir, "Managed");
                if (!Directory.Exists(managed))
                    continue;
                if (File.Exists(Path.Combine(managed, "Assembly-CSharp.dll")))
                    return managed;
                fallback ??= managed;
            }

            return fallback;
        }
        catch
        {
            return null;
        }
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
