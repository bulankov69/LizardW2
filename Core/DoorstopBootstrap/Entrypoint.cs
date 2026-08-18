using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Doorstop;

public static class Entrypoint
{
    private static int _once;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadLibraryW(string lpLibFileName);

    private static string ProcessExecutablePath()
    {
#if NET6_0_OR_GREATER
        return Environment.ProcessPath ?? string.Empty;
#else
        try
        {
            return Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
#endif
    }

    private static IEnumerable<string> CandidateDllPaths()
    {
        string baseDir = AppContext.BaseDirectory;
        string exeDir = Path.GetDirectoryName(ProcessExecutablePath()) ?? baseDir;
        string asmDir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? baseDir;
        yield return Path.Combine(baseDir, "Lizard.dll");
        yield return Path.Combine(exeDir, "Lizard.dll");
        yield return Path.Combine(asmDir, "Lizard.dll");
    }

    private static void Bootstrap()
    {
        if (Interlocked.Exchange(ref _once, 1) != 0)
            return;

        foreach (string dll in CandidateDllPaths())
        {
            try
            {
                if (!File.Exists(dll))
                    continue;

                nint h = LoadLibraryW(dll);
                if (h != 0)
                    return;
            }
            catch
            {
                // ignore; try next candidate path
            }
        }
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
