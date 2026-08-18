using System.Globalization;
using System.Text;

namespace LizardLauncher.Services;

internal static class LauncherDiagnosticsLog
{
    private static readonly object Sync = new();

    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.diagnostics.log");

    public static void Write(string area, string message)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var line = $"[{ts}] [{area}] {message}";
            lock (Sync)
            {
                File.AppendAllText(FilePath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // diagnostics logging must never break launcher flow
        }
    }
}
