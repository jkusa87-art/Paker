using Microsoft.Win32;

namespace Paker;

/// <summary>Proste ustawienia programu (flagi) w rejestrze HKCU\Software\Paker\Settings.</summary>
internal static class Settings
{
    private const string Key = @"Software\Paker\Settings";

    private static bool GetBool(string name, bool def)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue(name) is int v ? v != 0 : def; }
        catch { return def; }
    }

    private static void SetBool(string name, bool value)
    {
        try { using var k = Registry.CurrentUser.CreateSubKey(Key); k.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord); }
        catch { }
    }

    /// <summary>Czy kreator pierwszego uruchomienia został już pokazany.</summary>
    public static bool FirstRunDone
    {
        get => GetBool("FirstRunDone", false);
        set => SetBool("FirstRunDone", value);
    }

    /// <summary>Tryb prostego widoku: większe przyciski, mniej opcji.</summary>
    public static bool SimpleView
    {
        get => GetBool("SimpleView", false);
        set => SetBool("SimpleView", value);
    }

    /// <summary>Powiadomienie (dymek) po zakończeniu długiej operacji, gdy okno jest w tle.</summary>
    public static bool NotifyOnDone
    {
        get => GetBool("NotifyOnDone", true);
        set => SetBool("NotifyOnDone", value);
    }
}
