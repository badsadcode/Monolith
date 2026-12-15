using System.Text.Json;

namespace Monolith.App;

/// <summary>
/// User preferences that survive restarts, in %APPDATA%\Monolith\settings.json.
/// Missing or unreadable files fall back to defaults; a broken file is never fatal.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Select with the right mouse button (old-school Blender). Default: right.</summary>
    public bool SelectWithRight { get; set; } = true;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Monolith", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"[settings] could not read {FilePath}: {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"[settings] could not write {FilePath}: {ex.Message}");
        }
    }
}
