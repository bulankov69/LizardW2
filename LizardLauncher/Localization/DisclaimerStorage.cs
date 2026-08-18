namespace LizardLauncher.Localization;

internal static class DisclaimerStorage
{
    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.disclaimer-dismissed");

    public static bool IsDismissed()
    {
        try
        {
            return File.Exists(FilePath) && string.Equals(File.ReadAllText(FilePath).Trim(), "1",
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public static void SetDismissed(bool dismissed)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, dismissed ? "1" : "0");
        }
        catch { }
    }
}
