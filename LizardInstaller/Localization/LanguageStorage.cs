namespace LizardInstaller.Localization;

internal static class LanguageStorage
{
    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "installer.lang");

    public static UiLanguage? TryLoad()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;
            var text = File.ReadAllText(FilePath).Trim().ToLowerInvariant();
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
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, lang == UiLanguage.Russian ? "ru" : "en");
        }
        catch { }
    }
}
