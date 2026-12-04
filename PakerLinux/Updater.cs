using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Paker.Core;

namespace Paker.Linux;

/// <summary>
/// Sprawdzanie aktualizacji w GitHub Releases – tylko na żądanie (Pomoc → Sprawdź aktualizacje…).
/// Na Linuksie aktualizację instaluje się z paczki (.deb/.rpm/AppImage) albo przez Flatpak, więc otwieramy stronę wydania.
/// </summary>
internal static class Updater
{
    public static string Repo =>
        typeof(Updater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateRepo")?.Value is { Length: > 0 } r
            ? r : "jkusa87-art/Paker";

    public static Version Current
    {
        get { var v = typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0); return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
    }

    public static async Task CheckInteractive(Window owner)
    {
        if (Desktop.IsFlatpak)
        {
            // wersja Flatpak nie ma dostępu do sieci – aktualizuje ją system
            await Ui.Info(owner, L.T("Zaktualizuj Pakera w Centrum oprogramowania (Discover / GNOME Software) albo poleceniem: flatpak update"));
            return;
        }
        try
        {
            using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Paker-Linux", Current.ToString()));
            c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var resp = await c.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            if (!resp.IsSuccessStatusCode)
            {
                await Ui.Error(owner, L.T("Nie udało się sprawdzić aktualizacji (brak połączenia z internetem albo nie opublikowano jeszcze żadnej wersji)."));
                return;
            }
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            var url = doc.RootElement.GetProperty("html_url").GetString() ?? $"https://github.com/{Repo}/releases/latest";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest) || latest <= Current)
            {
                await Ui.Info(owner, L.F("Masz najnowszą wersję Pakera ({0}).", Current));
                return;
            }
            var msg = L.F("Dostępna jest nowa wersja Pakera: {0}", latest) + "\n\n" + L.F("Masz wersję {0}.\n\n", Current)
                      + (Desktop.IsFlatpak ? L.T("Zaktualizuj Pakera w Centrum oprogramowania (Discover / GNOME Software) albo poleceniem: flatpak update")
                                           : L.T("Pobierz nową paczkę ze strony wydania i zainstaluj ją jak poprzednio."));
            if (await Ui.YesNo(owner, msg, "Paker")) Desktop.OpenUrl(url);
        }
        catch (Exception ex)
        {
            await Ui.Error(owner, L.T("Nie udało się sprawdzić aktualizacji:\n") + ex.Message);
        }
    }
}
