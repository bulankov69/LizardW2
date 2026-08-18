using System.Runtime.InteropServices;
using System.Text.Json;
using LizardLauncher.Models;

namespace LizardLauncher.Services;

/// <summary>
/// Loads <c>LizardMetadataBridge.dll</c> from the launcher payload and runs the same offline Il2CPP metadata search as in-game Explorer.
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
                    "This LizardMetadataBridge.dll targets a different CPU architecture than the launcher process. " +
                    "Use the x64 bridge next to a 64-bit launcher build, or the x86 bridge with a 32-bit launcher.",
                    ex);
            }

            _loadedFrom = dllPath;
            _search = Marshal.GetDelegateForFunctionPointer<SearchFn>(
                NativeLibrary.GetExport(_lib, "LizardMetadata_SearchIl2Cpp"));
            _free = Marshal.GetDelegateForFunctionPointer<FreeFn>(
                NativeLibrary.GetExport(_lib, "LizardMetadata_Free"));
        }
    }

    /// <summary>
    /// Runs search on a background thread caller should use <see cref="Task.Run"/> for UI responsiveness.
    /// </summary>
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

        var q = needle.Trim();
        if (string.IsNullOrEmpty(q))
            return (false, null, "Empty query.");

        if (maxResults < 1)
            maxResults = 1;
        if (maxResults > 2000)
            maxResults = 2000;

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
