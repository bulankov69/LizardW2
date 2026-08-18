using System.Globalization;
using LizardLauncher.Models;
using Mono.Cecil;

namespace LizardLauncher.Services;

/// <summary>Offline search across Unity Mono <c>*_Data/Managed/*.dll</c> (Cecil read-only).</summary>
public static class MonoManagedExplorerSearch
{
    public static (bool Ok, List<MetadataExplorerHitDto>? Hits, string? Error) Search(string? managedDirectory, string needle,
        int maxResults = 400)
    {
        if (string.IsNullOrWhiteSpace(managedDirectory) || !Directory.Exists(managedDirectory))
            return (false, null, "Managed assemblies folder not found.");

        var q = needle.Trim();
        if (string.IsNullOrEmpty(q))
            return (false, null, "Empty query.");

        maxResults = Math.Clamp(maxResults, 1, 2000);

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managedDirectory);

        var rp = new ReaderParameters
        {
            AssemblyResolver = resolver,
            ReadingMode = ReadingMode.Deferred,
            ReadSymbols = false,
        };

        var hits = new List<MetadataExplorerHitDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string[] dlls;
        try
        {
            dlls = Directory.GetFiles(managedDirectory, "*.dll", SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }

        Array.Sort(dlls, StringComparer.OrdinalIgnoreCase);
        dlls = dlls.OrderBy(p => IsAssemblyCSharp(p) ? 0 : 1).ToArray();

        foreach (var dllPath in dlls)
        {
            AssemblyDefinition? asm;
            try
            {
                asm = AssemblyDefinition.ReadAssembly(dllPath, rp);
            }
            catch
            {
                continue;
            }

            using (asm)
            {
                foreach (var module in asm.Modules)
                {
                    foreach (var type in module.Types)
                    {
                        foreach (var t in EnumerateNestedTypesDepthFirst(type))
                        {
                            if (string.Equals(t.Name, "<Module>", StringComparison.Ordinal))
                                continue;

                            if (!t.HasMethods)
                                continue;

                            foreach (var method in t.Methods)
                            {
                                var typeFull = TypeExplorerName(t);
                                var qualified = $"{typeFull}::{method.Name}";
                                var paramList = FormatParameters(method);
                                var retName = method.ReturnType.FullName ?? "";
                                var haystack = $"{qualified} {paramList} {retName} {method.FullName}";
                                if (haystack.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                                    continue;

                                var dedupe = $"{asm.Name.Name}|{method.FullName}";
                                if (!seen.Add(dedupe))
                                    continue;

                                hits.Add(new MetadataExplorerHitDto
                                {
                                    ReturnType = ShortTypeDisplay(method.ReturnType),
                                    QualifiedMethod = qualified,
                                    ParamList = paramList,
                                    RvaText = method.RVA > 0
                                        ? $"RVA=0x{method.RVA.ToString("X", CultureInfo.InvariantCulture)}"
                                        : "",
                                });

                                if (hits.Count >= maxResults)
                                    return (true, hits, null);
                            }
                        }
                    }
                }
            }
        }

        return (true, hits, null);
    }

    private static bool IsAssemblyCSharp(string path) =>
        string.Equals(Path.GetFileName(path), "Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<TypeDefinition> EnumerateNestedTypesDepthFirst(TypeDefinition root)
    {
        yield return root;
        if (!root.HasNestedTypes)
            yield break;
        foreach (var nested in root.NestedTypes)
        {
            foreach (var t in EnumerateNestedTypesDepthFirst(nested))
                yield return t;
        }
    }

    /// <summary>Cecil uses '/' in <see cref="TypeDefinition.FullName"/> for nested types; align with Il2CPP-style '.'.</summary>
    private static string TypeExplorerName(TypeDefinition type) =>
        type.FullName.Replace('/', '.');

    private static string FormatParameters(MethodDefinition method)
    {
        if (!method.HasParameters)
            return "";

        return string.Join(", ", method.Parameters.Select(p => p.ParameterType.FullName ?? ""));
    }

    private static string ShortTypeDisplay(TypeReference tr)
    {
        var s = tr.FullName ?? "";
        return s.Length <= 56 ? s : string.Concat(s.AsSpan(0, 53), "...");
    }
}
