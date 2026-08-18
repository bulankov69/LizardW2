using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Doorstop;

public static class Entrypoint
{
    private static int _once;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadLibraryW(string lpLibFileName);

    private static string LogPath => Path.Combine(AppContext.BaseDirectory, "LizardBootstrap.log");

    private static void Log(string message)
    {
        try
        {
            File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch
        {
            // best-effort logging
        }
    }

    private static IEnumerable<string> CandidateDllPaths()
    {
        string baseDir = AppContext.BaseDirectory;
        string exeDir = Path.GetDirectoryName(Environment.ProcessPath ?? string.Empty) ?? baseDir;
        string asmDir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? baseDir;
        yield return Path.Combine(baseDir, "Lizard.dll");
        yield return Path.Combine(exeDir, "Lizard.dll");
        yield return Path.Combine(asmDir, "Lizard.dll");
    }

    private static void Bootstrap()
    {
        if (Interlocked.Exchange(ref _once, 1) != 0)
            return;

        Log("Bootstrap entered.");

        foreach (string dll in CandidateDllPaths())
        {
            try
            {
                if (!File.Exists(dll))
                {
                    Log($"Not found: {dll}");
                    continue;
                }

                if (NativeLibrary.TryLoad(dll, out nint h1) && h1 != 0)
                {
                    Log($"Loaded via NativeLibrary: {dll}, handle=0x{h1:X}");
                    return;
                }

                nint h2 = LoadLibraryW(dll);
                if (h2 != 0)
                {
                    Log($"Loaded via LoadLibraryW: {dll}, handle=0x{h2:X}");
                    return;
                }

                Log($"LoadLibraryW failed: {dll}, win32={Marshal.GetLastWin32Error()}");
            }
            catch (Exception ex)
            {
                Log($"Exception while loading {dll}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        Log("Bootstrap finished without loading Lizard.dll");
    }

    public static void Start() => Bootstrap();

    public static void Main() => Bootstrap();
    public static void Initialize() => Bootstrap();
    public static void Run() => Bootstrap();
    public static void Load() => Bootstrap();
    public static void Awake() => Bootstrap();
    public static void OnInitialize() => Bootstrap();
    public static void OnApplicationStart() => Bootstrap();
}
