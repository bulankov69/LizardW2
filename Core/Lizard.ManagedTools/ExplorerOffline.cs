using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Mono.Cecil;

namespace Lizard.ManagedTools;

/// <summary>One row from offline metadata / managed assembly Explorer search.</summary>
public sealed class MetadataExplorerHitDto
{
    public string ReturnType { get; set; } = "";
    public string QualifiedMethod { get; set; } = "";
    public string ParamList { get; set; } = "";
    public string RvaText { get; set; } = "";
    public bool IsStatic { get; set; }
    public string MemberKind { get; set; } = "function";
}

/// <summary>
/// Loads <c>LizardMetadataBridge.dll</c> (built from Core) and runs offline Il2CPP metadata search (same logic as in-game Explorer).
/// </summary>
public static class MetadataExplorerBridge
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly object Gate = new();
    private static string? _loadedFrom;
    private static IntPtr _lib;
    private static SearchFn? _search;
    private static FreeFn? _free;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SearchFn(
        IntPtr metadataPathUtf8,
        IntPtr gameAssemblyPathUtf8OrEmpty,
        IntPtr needleUtf8,
        int maxResults,
        out IntPtr outJsonUtf8,
        out IntPtr outErrorUtf8);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void FreeFn(IntPtr ptr);

    private static void EnsureLoaded(string dllPath)
    {
        lock (Gate)
        {
            if (_lib != IntPtr.Zero &&
                string.Equals(_loadedFrom, dllPath, StringComparison.OrdinalIgnoreCase))
                return;

            if (_lib != IntPtr.Zero)
            {
                NativeLibrary.Free(_lib);
                _lib = IntPtr.Zero;
                _loadedFrom = null;
                _search = null;
                _free = null;
            }

            try
            {
                _lib = NativeLibrary.Load(dllPath);
            }
            catch (BadImageFormatException ex)
            {
                throw new InvalidOperationException(
                    "This LizardMetadataBridge.dll targets a different CPU architecture than the current process. " +
                    "Use the x64 bridge with a 64-bit host or the x86 bridge with a 32-bit host.",
                    ex);
            }

            _loadedFrom = dllPath;
            _search = Marshal.GetDelegateForFunctionPointer<SearchFn>(
                NativeLibrary.GetExport(_lib, "LizardMetadata_SearchIl2Cpp"));
            _free = Marshal.GetDelegateForFunctionPointer<FreeFn>(
                NativeLibrary.GetExport(_lib, "LizardMetadata_Free"));
        }
    }

    /// <summary>Caller should offload to a thread pool thread when calling from UI (e.g. <c>Task.Run</c>).</summary>
    public static (bool Ok, List<MetadataExplorerHitDto>? Hits, string? Error) Search(
        string bridgeDllFullPath,
        string metadataPath,
        string gameAssemblyPathOrEmpty,
        string needle,
        int maxResults = 400)
    {
        if (string.IsNullOrWhiteSpace(bridgeDllFullPath) || !File.Exists(bridgeDllFullPath))
            return (false, null, "Bridge DLL not found.");

        if (string.IsNullOrWhiteSpace(metadataPath) || !File.Exists(metadataPath))
            return (false, null, "global-metadata.dat path is missing.");

        if (!ExplorerOfflineNorm.TryNeedle(needle, out var q, out var needleErr))
            return (false, null, needleErr);

        maxResults = ExplorerOfflineNorm.ClampMax(maxResults);

        EnsureLoaded(bridgeDllFullPath);
        var search = _search ?? throw new InvalidOperationException("LizardMetadata_SearchIl2Cpp not loaded.");
        var free = _free ?? throw new InvalidOperationException("LizardMetadata_Free not loaded.");

        IntPtr pMeta = Marshal.StringToCoTaskMemUTF8(metadataPath);
        IntPtr pGa = string.IsNullOrEmpty(gameAssemblyPathOrEmpty)
            ? IntPtr.Zero
            : Marshal.StringToCoTaskMemUTF8(gameAssemblyPathOrEmpty);
        IntPtr pNeedle = Marshal.StringToCoTaskMemUTF8(q);
        try
        {
            int ok;
            IntPtr pJson;
            IntPtr pErr;
            try
            {
                ok = search(pMeta, pGa, pNeedle, maxResults, out pJson, out pErr);
            }
            catch (AccessViolationException ex)
            {
                return (false, null, ex.Message);
            }

            if (ok == 0)
            {
                string? err = pErr == IntPtr.Zero ? "Search failed." : Marshal.PtrToStringUTF8(pErr);
                if (pErr != IntPtr.Zero)
                    free(pErr);
                return (false, null, err);
            }

            if (pJson == IntPtr.Zero)
                return (false, null, "Empty JSON response.");

            string? json;
            try
            {
                json = Marshal.PtrToStringUTF8(pJson);
            }
            finally
            {
                free(pJson);
            }

            if (string.IsNullOrEmpty(json))
                return (true, new List<MetadataExplorerHitDto>(), null);

            try
            {
                var hits = JsonSerializer.Deserialize<List<MetadataExplorerHitDto>>(json, JsonOpts);
                return (true, hits ?? new List<MetadataExplorerHitDto>(), null);
            }
            catch (JsonException ex)
            {
                return (false, null, ex.Message);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(pMeta);
            if (pGa != IntPtr.Zero)
                Marshal.FreeCoTaskMem(pGa);
            Marshal.FreeCoTaskMem(pNeedle);
        }
    }
}

/// <summary>Offline search across Unity Mono <c>*_Data/Managed/*.dll</c> (Cecil read-only).</summary>
public static class MonoManagedExplorerSearch
{
    public static (bool Ok, List<MetadataExplorerHitDto>? Hits, string? Error) Search(string? managedDirectory, string needle,
        int maxResults = 400)
    {
        if (string.IsNullOrWhiteSpace(managedDirectory) || !Directory.Exists(managedDirectory))
            return (false, null, "Managed assemblies folder not found.");

        if (!ExplorerOfflineNorm.TryNeedle(needle, out var q, out var needleErr))
            return (false, null, needleErr);

        maxResults = ExplorerOfflineNorm.ClampMax(maxResults);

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

                            if (t.HasMethods)
                            {
                                foreach (var method in t.Methods)
                                {
                                    var methodTypeFull = TypeExplorerName(t);
                                    var methodQualified = $"{methodTypeFull}::{method.Name}";
                                    var paramList = FormatParameters(method);
                                    var retName = method.ReturnType.FullName ?? "";
                                    var methodHaystack = $"{methodQualified} {paramList} {retName} {method.FullName}";
                                    if (methodHaystack.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                                        continue;

                                    var methodDedupe = $"{asm.Name.Name}|{method.FullName}";
                                    if (!seen.Add(methodDedupe))
                                        continue;

                                    hits.Add(new MetadataExplorerHitDto
                                    {
                                        ReturnType = ShortTypeDisplay(method.ReturnType),
                                        QualifiedMethod = methodQualified,
                                        ParamList = paramList,
                                        RvaText = method.RVA > 0
                                            ? $"RVA=0x{method.RVA.ToString("X", CultureInfo.InvariantCulture)}"
                                            : "",
                                        IsStatic = method.IsStatic,
                                        MemberKind = "function",
                                    });

                                    if (hits.Count >= maxResults)
                                        return (true, hits, null);
                                }
                            }

                            if (t.HasFields)
                            {
                                foreach (var field in t.Fields)
                                {
                                    var fieldTypeFull = TypeExplorerName(t);
                                    var fieldQualified = $"{fieldTypeFull}::{field.Name}";
                                    var typeName = field.FieldType.FullName ?? "";
                                    var fieldHaystack = $"{fieldQualified} {typeName} {field.FullName}";
                                    if (fieldHaystack.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                                        continue;

                                    var fieldDedupe = $"{asm.Name.Name}|{field.FullName}";
                                    if (!seen.Add(fieldDedupe))
                                        continue;

                                    hits.Add(new MetadataExplorerHitDto
                                    {
                                        ReturnType = ShortTypeDisplay(field.FieldType),
                                        QualifiedMethod = fieldQualified,
                                        ParamList = "",
                                        RvaText = "FIELD",
                                        IsStatic = field.IsStatic,
                                        MemberKind = "field",
                                    });

                                    if (hits.Count >= maxResults)
                                        return (true, hits, null);
                                }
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

file static class ExplorerOfflineNorm
{
    /// <summary>Empty trimmed needle is allowed: Il2CPP bridge lists the first maxResults methods in metadata order; Mono lists from the start of scanned assemblies.</summary>
    public static bool TryNeedle(string needle, out string q, out string? err)
    {
        q = needle.Trim();
        err = null;
        return true;
    }

    public static int ClampMax(int maxResults) =>
        maxResults < 1 ? 1 : maxResults > 2000 ? 2000 : maxResults;
}
