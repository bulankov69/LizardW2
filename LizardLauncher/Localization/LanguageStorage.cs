namespace LizardLauncher.Localization;

internal static class LanguageStorage
{
    private static string LauncherLangPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.lang");

    /// <summary>Legacy filename from older builds; still read if launcher.lang is absent.</summary>
    private static string LegacyInstallerLangPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "installer.lang");

    public static UiLanguage? TryLoad()
    {
        try
        {
            var path = File.Exists(LauncherLangPath) ? LauncherLangPath : LegacyInstallerLangPath;
            if (!File.Exists(path))
                return null;
            var text = File.ReadAllText(path).Trim().ToLowerInvariant();
            return text switch
            {
                "ru" or "russian" => UiLanguage.Russian,
                "en" or "english" => UiLanguage.English,
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    public static void Save(UiLanguage lang)
    {
        try
        {
            var dir = Path.GetDirectoryName(LauncherLangPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(LauncherLangPath, lang == UiLanguage.Russian ? "ru" : "en");
        }
        catch { }
    }
}
