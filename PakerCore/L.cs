using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Paker.Core;

/// <summary>
/// Tłumaczenia interfejsu. Kluczem jest tekst polski (język źródłowy programu),
/// tłumaczenia leżą w plikach Lang/&lt;kod&gt;.json osadzonych w PakerCore.
/// Aby dodać język: skopiuj Lang/en.json, przetłumacz wartości i dopisz kod do <see cref="Languages"/>.
/// </summary>
public static class L
{
    /// <summary>Obsługiwane języki: kod ISO 639-1 i nazwa własna.</summary>
    public static readonly (string Code, string Name)[] Languages =
    {
        ("pl", "Polski"), ("en", "English"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
        ("it", "Italiano"), ("pt", "Português"), ("nl", "Nederlands"), ("cs", "Čeština"), ("sk", "Slovenčina"),
        ("uk", "Українська"), ("ru", "Русский"), ("tr", "Türkçe"), ("zh", "中文"),
    };

    private static Dictionary<string, string>? _dict;     // tłumaczenia bieżącego języka
    private static Dictionary<string, string>? _fallback; // angielski – gdy brakuje tłumaczenia

    /// <summary>Kod aktywnego języka (np. "pl", "en").</summary>
    public static string Language { get; private set; } = "pl";

    /// <summary>Język systemu, jeśli jest obsługiwany, w przeciwnym razie angielski.</summary>
    public static string SystemLanguage
    {
        get
        {
            var c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            return Languages.Any(l => l.Code == c) ? c : "en";
        }
    }

    /// <summary>Ustawia język. null / "" / "auto" = język systemu.</summary>
    public static void Init(string? code)
    {
        code = string.IsNullOrWhiteSpace(code) || code == "auto" ? SystemLanguage : code.ToLowerInvariant();
        if (!Languages.Any(l => l.Code == code)) code = "en";
        Language = code;
        _dict = code == "pl" ? null : Load(code);
        _fallback = code is "pl" or "en" ? null : Load("en");
        try
        {
            // Formaty dat i liczb zgodne z wybranym językiem
            if (!CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals(code, StringComparison.OrdinalIgnoreCase))
            {
                var ci = CultureInfo.GetCultureInfo(code == "zh" ? "zh-CN" : code);
                CultureInfo.DefaultThreadCurrentUICulture = ci;
                CultureInfo.CurrentUICulture = ci;
            }
        }
        catch { }
    }

    private static Dictionary<string, string>? Load(string code)
    {
        try
        {
            var asm = typeof(L).Assembly;
            using var s = asm.GetManifestResourceStream($"Lang/{code}.json");
            if (s == null) return null;
            return JsonSerializer.Deserialize<Dictionary<string, string>>(s);
        }
        catch { return null; }
    }

    /// <summary>Tłumaczy tekst (podany po polsku).</summary>
    public static string T(string pl)
    {
        if (_dict != null && _dict.TryGetValue(pl, out var v) && !string.IsNullOrEmpty(v)) return v;
        if (_fallback != null && _fallback.TryGetValue(pl, out var e) && !string.IsNullOrEmpty(e)) return e;
        return pl;
    }

    /// <summary>Tłumaczy tekst z miejscami {0}, {1}… i wstawia argumenty.</summary>
    public static string F(string pl, params object?[] args)
    {
        var fmt = T(pl);
        try { return string.Format(CultureInfo.CurrentCulture, fmt, args); }
        catch (FormatException) { return string.Format(CultureInfo.CurrentCulture, pl, args); }
    }
}
