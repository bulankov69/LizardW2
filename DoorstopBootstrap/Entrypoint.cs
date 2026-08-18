namespace Doorstop;

public static class Entrypoint
{
    private static int _once;

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadLibraryW(string lpLibFileName);

    private static string LogPath => System.IO.Path.Combine(System.AppContext.BaseDirectory, "LizardBootstrap.log");

    private static void Log(string message)
    {
        try
        {
            string line = $"[{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{System.Environment.NewLine}";
            System.IO.File.AppendAllText(LogPath, line);
        }
        catch
        {
            // best-effort logging
        }
    }

    private static string[] CandidatePaths()
    {
        string baseDir = System.AppContext.BaseDirectory;
        string exeDir = System.IO.Path.GetDirectoryName(System.Environment.ProcessPath ?? string.Empty) ?? baseDir;
        string asmDir = System.IO.Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? baseDir;
        return new[]
        {
            System.IO.Path.Combine(baseDir, "Lizard.dll"),
            System.IO.Path.Combine(exeDir, "Lizard.dll"),
            System.IO.Path.Combine(asmDir, "Lizard.dll"),
        };
    }

    private static void Bootstrap()
    {
        if (System.Threading.Interlocked.Exchange(ref _once, 1) != 0)
            return;

        Log("Bootstrap entered.");

        foreach (string dll in CandidatePaths())
        {
            try
            {
                if (!System.IO.File.Exists(dll))
                {
                    Log($"Not found: {dll}");
                    continue;
                }

                if (System.Runtime.InteropServices.NativeLibrary.TryLoad(dll, out nint h1) && h1 != 0)
                {
                    Log($"Loaded via NativeLibrary: {dll}, handle=0x{((long)h1):X}");
                    return;
                }

                nint h2 = LoadLibraryW(dll);
                if (h2 != 0)
                {
                    Log($"Loaded via LoadLibraryW: {dll}, handle=0x{((long)h2):X}");
                    return;
                }

                int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                Log($"LoadLibraryW failed: {dll}, win32={err}");
            }
            catch (System.Exception ex)
            {
                Log($"Exception while loading {dll}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        Log("Bootstrap finished without loading Lizard.dll");
    }

    public static void Start()
    {
        Bootstrap();
    }

    // Different Doorstop builds call different entry names.
    public static void Main() => Bootstrap();
    public static void Initialize() => Bootstrap();
    public static void Run() => Bootstrap();
    public static void Load() => Bootstrap();
    public static void Awake() => Bootstrap();
    public static void OnInitialize() => Bootstrap();
    public static void OnApplicationStart() => Bootstrap();
}
