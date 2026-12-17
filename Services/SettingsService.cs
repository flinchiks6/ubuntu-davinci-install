using System.Globalization;
using System.Text.Json;

namespace UbuntuDavinciInstaller.Services;

public sealed class AppSettings
{
    public int Theme { get; set; }                 // 0 system, 1 light, 2 dark
    public string Language { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
    public double UiScale { get; set; } = 1.0;
    public string FastbootPath { get; set; } = "";
}

public static class AppInfo
{
    /// <summary>GitHub "owner/repo" used for update checks. Leave empty to disable.</summary>
    public const string Repository = "flinchiks6/ubuntu-davinci-install";
    public static string Version =>
        typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
}

public static class SettingsService
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "UbuntuDavinciInstaller", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* corrupt settings: fall back to defaults */ }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* non-critical */ }
    }
}
