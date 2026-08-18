using System.Text.Json;
using System.Text.Json.Serialization;

namespace LizardLauncher;

internal static class LauncherSettingsStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string FilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LizardW2Hack",
            "launcher.settings.json");

    private sealed class Model
    {
        [JsonPropertyName("quietLaunch")]
        public bool QuietLaunch { get; set; }

        [JsonPropertyName("installInjectAfterLaunch")]
        public bool InstallInjectAfterLaunch { get; set; }

        [JsonPropertyName("configAutoSave")]
        public bool ConfigAutoSave { get; set; } = true;

        [JsonPropertyName("configAutoReload")]
        public bool ConfigAutoReload { get; set; } = true;
    }

    public static bool LoadQuietLaunch()
    {
        try
        {
            if (!File.Exists(FilePath))
                return false;
            var m = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
            return m?.QuietLaunch ?? false;
        }
        catch
        {
            return false;
        }
    }

    public static void SaveQuietLaunch(bool value)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var model = new Model();
            if (File.Exists(FilePath))
            {
                try
                {
                    var existing = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
                    if (existing != null)
                        model = existing;
                }
                catch
                {
                    // keep defaults, overwrite corrupted file
                }
            }

            model.QuietLaunch = value;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(model, JsonOptions));
        }
        catch { }
    }

    public static bool LoadInstallInjectAfterLaunch()
    {
        try
        {
            if (!File.Exists(FilePath))
                return false;
            var m = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
            return m?.InstallInjectAfterLaunch ?? false;
        }
        catch
        {
            return false;
        }
    }

    public static void SaveInstallInjectAfterLaunch(bool value)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var model = new Model();
            if (File.Exists(FilePath))
            {
                try
                {
                    var existing = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
                    if (existing != null)
                        model = existing;
                }
                catch
                {
                }
            }

            model.InstallInjectAfterLaunch = value;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(model, JsonOptions));
        }
        catch { }
    }

    public static bool LoadConfigAutoSave()
    {
        try
        {
            if (!File.Exists(FilePath))
                return true;
            var m = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
            return m?.ConfigAutoSave ?? true;
        }
        catch
        {
            return true;
        }
    }

    public static void SaveConfigAutoSave(bool value)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var model = new Model();
            if (File.Exists(FilePath))
            {
                try
                {
                    var existing = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
                    if (existing != null)
                        model = existing;
                }
                catch { }
            }

            model.ConfigAutoSave = value;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(model, JsonOptions));
        }
        catch { }
    }

    public static bool LoadConfigAutoReload()
    {
        try
        {
            if (!File.Exists(FilePath))
                return true;
            var m = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
            return m?.ConfigAutoReload ?? true;
        }
        catch
        {
            return true;
        }
    }

    public static void SaveConfigAutoReload(bool value)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var model = new Model();
            if (File.Exists(FilePath))
            {
                try
                {
                    var existing = JsonSerializer.Deserialize<Model>(File.ReadAllText(FilePath));
                    if (existing != null)
                        model = existing;
                }
                catch { }
            }

            model.ConfigAutoReload = value;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(model, JsonOptions));
        }
        catch { }
    }
}
