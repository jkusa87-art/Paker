using System.Text.Json;

namespace Paker.Linux;

/// <summary>Ustawienia w ~/.config/paker/settings.json (zgodnie z XDG).</summary>
internal sealed class Settings
{
    public string Language { get; set; } = "auto";
    /// <summary>"light", "dark" albo "system".</summary>
    public string Theme { get; set; } = "system";
    public bool FirstRunDone { get; set; }
    public bool OpenFolderAfterExtract { get; set; } = true;
    public int LastLevel { get; set; } = 6;
    public string LastFormat { get; set; } = "Zip";
    public string? LastFolder { get; set; }

    public static Settings Current { get; private set; } = new();

    public static string ConfigDir
    {
        get
        {
            var x = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrEmpty(x)) x = Path.Combine(Home, ".config");
            return Path.Combine(x, "paker");
        }
    }

    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string FilePath => Path.Combine(ConfigDir, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch { Current = new Settings(); }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, Json));
        }
        catch { /* brak zapisu ustawień nie może blokować programu */ }
    }
}
