using Paker.Core;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;

// Uprawnienie do instalowania pobranej aktualizacji – tylko w wersji z GitHuba (w Sklepie Play aktualizuje Sklep).
#if !PLAY_STORE
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.RequestInstallPackages)]
#endif

namespace Paker.Droid;

/// <summary>Aktualizacje z GitHub Releases (plik Paker-*.apk w najnowszym wydaniu).</summary>
internal static class AndroidUpdater
{
    private sealed record Release(Version Version, string Notes, string PageUrl, string? ApkUrl, long Size, string? Sha256);

    public static string Repo { get; } =
        typeof(AndroidUpdater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateRepo")?.Value is { Length: > 0 } r
            ? r : "jkusa87-art/Paker";

    public static string Current
    {
        get
        {
            try
            {
                var ctx = Application.Context;
                return ctx.PackageManager!.GetPackageInfo(ctx.PackageName!, 0)!.VersionName ?? "1.0.0";
            }
            catch { return "1.0.0"; }
        }
    }

    private static Version Parse(string s) =>
        Version.TryParse(s.Trim().TrimStart('v', 'V').Split('-', '+')[0], out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    private static ISharedPreferences Prefs => Application.Context.GetSharedPreferences("paker", FileCreationMode.Private)!;

    private static HttpClient Client()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Paker-Android", Current));
        return c;
    }

    private static async Task<Release?> GetLatest()
    {
        using var c = Client();
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var resp = await c.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        if (!resp.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        string? url = null, sha = null; long size = 0;
        if (root.TryGetProperty("assets", out var assets))
            foreach (var a in assets.EnumerateArray())
            {
                var n = a.GetProperty("name").GetString() ?? "";
                if (!n.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                url = a.GetProperty("browser_download_url").GetString();
                size = a.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                if (a.TryGetProperty("digest", out var d) && d.GetString() is { } dg && dg.StartsWith("sha256:")) sha = dg[7..];
                break;
            }
        return new Release(Parse(tag), root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
            root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : $"https://github.com/{Repo}/releases/latest", url, size, sha);
    }

    public static async void CheckInBackground(Activity a)
    {
        try
        {
            var last = Prefs.GetLong("lastCheck", 0);
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - last < 20 * 3600) return;
            var r = await GetLatest();
            Prefs.Edit()!.PutLong("lastCheck", DateTimeOffset.UtcNow.ToUnixTimeSeconds())!.Apply();
            if (r == null || r.ApkUrl == null || r.Version <= Parse(Current)) return;
            if (Prefs.GetString("skipped", "") == r.Version.ToString()) return;
            if (!a.IsFinishing) Offer(a, r, manual: false);
        }
        catch { }
    }

    public static async void CheckManually(Activity a)
    {
        Toast.MakeText(a, L.T("Sprawdzanie aktualizacji…"), ToastLength.Short)?.Show();
        try
        {
            var r = await GetLatest();
            if (r == null) { await Dialogs.Info(a, L.T("Aktualizacje"), L.T("Nie udało się sprawdzić (brak internetu?).")); return; }
            if (r.Version <= Parse(Current) || r.ApkUrl == null) { await Dialogs.Info(a, L.T("Aktualizacje"), L.F("Masz najnowszą wersję ({0}).", Current)); return; }
            Offer(a, r, manual: true);
        }
        catch (Exception e) { await Dialogs.Info(a, L.T("Aktualizacje"), L.T("Błąd: ") + e.Message); }
    }

    private static void Offer(Activity a, Release r, bool manual)
    {
        var b = new AlertDialog.Builder(a)
            .SetTitle(L.F("Nowa wersja Pakera: {0}", r.Version.ToString(3)))!
            .SetMessage(L.F("Masz wersję {0}.\n\n", Current) + (string.IsNullOrWhiteSpace(r.Notes) ? "" : r.Notes))!
            .SetPositiveButton(L.T("Zaktualizuj"), async (_, _) => await Install(a, r))!
            .SetNegativeButton(L.T("Później"), (_, _) => { })!;
        if (!manual) b.SetNeutralButton(L.T("Pomiń tę wersję"), (_, _) => Prefs.Edit()!.PutString("skipped", r.Version.ToString())!.Apply());
        b.Show();
    }

    private static async Task Install(Activity a, Release r)
    {
        // Android 8+: użytkownik musi raz pozwolić Pakerowi instalować aplikacje
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && !a.PackageManager!.CanRequestPackageInstalls())
        {
            await Dialogs.Info(a, L.T("Jedno pozwolenie"),
                L.T("Za chwilę otworzą się ustawienia. Włącz „Zezwalaj z tego źródła” dla Pakera, wróć i ponownie kliknij „Zaktualizuj”."));
            var i = new Intent(Android.Provider.Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse("package:" + a.PackageName));
            a.StartActivity(i);
            return;
        }
        var busy = new Busy(a, L.T("Pobieranie aktualizacji"));
        try
        {
            var file = Path.Combine(a.CacheDir!.AbsolutePath, "update", "Paker.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await Task.Run(async () =>
            {
                using var c = Client();
                c.Timeout = TimeSpan.FromMinutes(30);
                using var resp = await c.GetAsync(r.ApkUrl, HttpCompletionOption.ResponseHeadersRead, busy.Cts.Token);
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? r.Size;
                using var src = await resp.Content.ReadAsStreamAsync(busy.Cts.Token);
                using var dst = File.Create(file);
                var buf = new byte[1 << 16]; long done = 0; int n;
                while ((n = await src.ReadAsync(buf, busy.Cts.Token)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), busy.Cts.Token);
                    done += n;
                    if (total > 0) busy.Set((int)(done * 100 / total), $"{Ui.Size(done)} z {Ui.Size(total)}");
                }
            });
            if (r.Sha256 != null)
            {
                using var fs = File.OpenRead(file);
                if (!Convert.ToHexString(SHA256.HashData(fs)).Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(L.T("Suma kontrolna się nie zgadza – plik uszkodzony."));
            }
            busy.Dispose();
            var install = new Intent(Intent.ActionView);
            install.SetDataAndType(Storage.ProviderUri(a, file), "application/vnd.android.package-archive");
            install.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
            a.StartActivity(install);
        }
        catch (System.OperationCanceledException) { }
        catch (Exception e) { busy.Dispose(); await Dialogs.Info(a, L.T("Aktualizacja"), L.T("Nie udało się pobrać: ") + e.Message); }
        finally { busy.Dispose(); }
    }
}
