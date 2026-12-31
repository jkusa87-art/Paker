using Paker.Core;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;

namespace Paker;

/// <summary>Informacja o wydaniu z GitHub Releases.</summary>
internal sealed record ReleaseInfo(Version Version, string Tag, string Notes, string PageUrl, string? SetupUrl, string? SetupName, long SetupSize, string? Sha256);

/// <summary>
/// Aktualizacje z GitHub Releases: https://github.com/{repo}/releases/latest.
/// Repozytorium jest wpisywane do programu przy budowaniu (AssemblyMetadata „UpdateRepo”).
/// </summary>
internal static class Updater
{
    private const string SettingsKey = @"Software\Paker\Settings";

    public static string Repo { get; } =
        typeof(Updater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateRepo")?.Value is { Length: > 0 } r
            ? r : "jkusa87-art/Paker";

    public static Version Current { get; } = ParseVersion(Application.ProductVersion) ?? new Version(1, 0, 0);

    public static string ReleasesPage => $"https://github.com/{Repo}/releases/latest";

    private static Version? ParseVersion(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim().TrimStart('v', 'V').Split('+', '-')[0];
        return Version.TryParse(s, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
    }

    // ───────── ustawienia ─────────

    public static bool AutoCheck
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("AutoUpdateCheck") is not int v || v != 0;
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("AutoUpdateCheck", value ? 1 : 0, RegistryValueKind.DWord); }
    }

    private static DateTime LastCheck
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("LastUpdateCheck") is string s && long.TryParse(s, out var t) ? new DateTime(t, DateTimeKind.Utc) : DateTime.MinValue;
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("LastUpdateCheck", value.Ticks.ToString()); }
    }

    private static string? SkippedVersion
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("SkippedVersion") as string;
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); if (value == null) k.DeleteValue("SkippedVersion", false); else k.SetValue("SkippedVersion", value); }
    }

    // ───────── sprawdzanie ─────────

#if WIN7
    private const string SetupPrefix = "Paker-Windows7";
#else
    private const string SetupPrefix = "Paker-Setup";
#endif

    private static HttpClient NewClient()
    {
        var c = new HttpClient(new HttpClientHandler {
#if WIN7 // Windows 7 zna TLS 1.2, ale sam go nie wybiera
            SslProtocols = System.Security.Authentication.SslProtocols.Tls12
#endif
        }) { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Paker", Current.ToString()));
        return c;
    }

    /// <summary>Pobiera informację o najnowszym wydaniu. Zwraca null, gdy brak wydań lub brak sieci.</summary>
    public static async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        using var c = NewClient();
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var resp = await c.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
        if (!resp.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var ver = ParseVersion(tag);
        if (ver == null) return null;
        string? url = null, name = null, sha = null;
        long size = 0;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var a in assets.EnumerateArray())
            {
                var n = a.GetProperty("name").GetString() ?? "";
                if (!n.StartsWith(SetupPrefix, StringComparison.OrdinalIgnoreCase) || !n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                name = n;
                url = a.GetProperty("browser_download_url").GetString();
                size = a.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0;
                if (a.TryGetProperty("digest", out var dg) && dg.GetString() is { } d && d.StartsWith("sha256:")) sha = d[7..];
                break;
            }
        }
        var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        var page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage;
        return new ReleaseInfo(ver, tag, notes, page, url, name, size, sha);
    }

    /// <summary>Automatyczne sprawdzenie przy starcie (najwyżej raz na dobę), bez komunikatów o błędach.</summary>
    public static async void CheckInBackground(Form owner)
    {
        try
        {
            if (!AutoCheck || DateTime.UtcNow - LastCheck < TimeSpan.FromHours(20)) return;
            var info = await GetLatestAsync();
            LastCheck = DateTime.UtcNow;
            if (info == null || info.Version <= Current || info.Tag == SkippedVersion || owner.IsDisposed) return;
            UpdateForm.Show(owner, info, manual: false);
        }
        catch { /* brak internetu itp. – spróbujemy następnym razem */ }
    }

    /// <summary>Ręczne sprawdzenie (Pomoc → Sprawdź aktualizacje).</summary>
    public static async void CheckManually(Form owner)
    {
        Cursor.Current = Cursors.WaitCursor;
        try
        {
            var info = await GetLatestAsync();
            LastCheck = DateTime.UtcNow;
            if (info == null)
                Ui.Info(owner, L.T("Nie udało się sprawdzić aktualizacji (brak połączenia z internetem albo nie opublikowano jeszcze żadnej wersji)."));
            else if (info.Version <= Current)
                Ui.Info(owner, L.F("Masz najnowszą wersję Pakera ({0}).", Current.ToString(3)));
            else
                UpdateForm.Show(owner, info, manual: true);
        }
        catch (Exception ex) { Ui.Error(owner, L.T("Nie udało się sprawdzić aktualizacji:\n") + ex.Message); }
        finally { Cursor.Current = Cursors.Default; }
    }

    public static void Skip(ReleaseInfo info) => SkippedVersion = info.Tag;

    /// <summary>Pobiera instalator nowej wersji do folderu tymczasowego, sprawdzając rozmiar i sumę SHA-256.</summary>
    public static async Task<string> DownloadAsync(ReleaseInfo info, IProgress<int> progress, CancellationToken ct)
    {
        var dir = Path.Combine(Path.GetTempPath(), "Paker", "aktualizacja");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, info.SetupName ?? "Paker-Setup.exe");
        using var c = NewClient();
        c.Timeout = TimeSpan.FromMinutes(30);
        using var resp = await c.GetAsync(info.SetupUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? info.SetupSize;
        using (var src = await resp.Content.ReadAsStreamAsync(ct))
        using (var dst = File.Create(file))
        {
            var buf = new byte[1 << 16];
            long done = 0; int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress.Report((int)(done * 100 / total));
            }
        }
        if (info.SetupSize > 0 && new FileInfo(file).Length != info.SetupSize)
            throw new IOException(L.T("Pobrany plik ma nieprawidłowy rozmiar – spróbuj ponownie."));
        if (info.Sha256 != null)
        {
            using var fs = File.OpenRead(file);
            using var sha = SHA256.Create();
            var hash = Convert.ToHexString(await sha.ComputeHashAsync(fs, ct));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new IOException(L.T("Suma kontrolna pobranego pliku się nie zgadza – plik mógł zostać uszkodzony."));
        }
        return file;
    }

    /// <summary>Uruchamia instalator w trybie cichej aktualizacji i zamyka Pakera. Po instalacji Paker uruchomi się sam.</summary>
    public static void RunInstallerAndExit(string setup)
    {
        foreach (var f in Application.OpenForms.OfType<MainForm>().ToList()) try { f.Keep(); } catch { }
        Wznowienie.Stop();
        Process.Start(new ProcessStartInfo(setup, "/S /UPDATE /RUN") { UseShellExecute = true });
        Application.Exit();
        Environment.Exit(0);
    }
}

/// <summary>Okno „Dostępna nowa wersja”.</summary>
internal sealed class UpdateForm : Form
{
    private readonly ReleaseInfo _info;
    private readonly ProgressBar _bar;
    private readonly Button _update, _later, _skip;
    private readonly Label _status;
    private CancellationTokenSource? _cts;

    private UpdateForm(ReleaseInfo info, bool manual)
    {
        _info = info;
        Text = L.T("Aktualizacja – ") + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(520, 380);

        var logo = new PictureBox { Image = Ui.Logo(LogicalToDeviceUnits(56)), SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(16, 14), Size = new Size(56, 56) };
        var title = new Label
        {
            Text = L.F("Dostępna jest nowa wersja Pakera: {0}", info.Version.ToString(3)),
            Font = new Font("Segoe UI Semibold", 11f), Location = new Point(84, 16), Size = new Size(420, 26)
        };
        var sub = new Label { Text = L.F("Masz wersję {0}. Co nowego:", Updater.Current.ToString(3)), Location = new Point(84, 44), Size = new Size(420, 20), ForeColor = Color.DimGray };
        var notes = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, 80), Size = new Size(488, 190),
            BackColor = SystemColors.Window,
            Text = string.IsNullOrWhiteSpace(info.Notes) ? L.T("(brak opisu zmian)") : info.Notes.Replace("\r\n", "\n").Replace("\n", "\r\n"),
        };
        var link = new LinkLabel { Text = L.T("Strona wydania na GitHubie"), Location = new Point(16, 276), AutoSize = true };
        link.LinkClicked += (_, _) => { try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { } };
        _bar = new ProgressBar { Location = new Point(16, 300), Size = new Size(488, 16), Visible = false };
        _status = new Label { Location = new Point(16, 300), Size = new Size(488, 18), ForeColor = Color.DimGray };

        bool canInstall = info.SetupUrl != null && ShellIntegration.IsInstalled;
        if (!canInstall)
            _status.Text = info.SetupUrl == null ? L.T("To wydanie nie zawiera instalatora – pobierz je ze strony.") : L.T("Używasz wersji przenośnej – pobierz nową wersję ze strony.");

        _update = new Button { Text = canInstall ? L.T("Zaktualizuj teraz") : L.T("Otwórz stronę pobierania"), Location = new Point(16, 334), Size = new Size(170, 32) };
        _later = new Button { Text = L.T("Później"), Location = new Point(312, 334), Size = new Size(92, 32), DialogResult = DialogResult.Cancel };
        _skip = new Button { Text = L.T("Pomiń tę wersję"), Location = new Point(194, 334), Size = new Size(112, 32), Visible = !manual };
        _skip.Click += (_, _) => { Updater.Skip(_info); Close(); };
        _update.Click += async (_, _) =>
        {
            if (!canInstall)
            {
                try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                Close();
                return;
            }
            await DownloadAndInstall();
        };
        var close = new Button { Text = L.T("Zamknij"), Location = new Point(412, 334), Size = new Size(92, 32), DialogResult = DialogResult.Cancel, Visible = false };

        Controls.AddRange(new Control[] { logo, title, sub, notes, link, _bar, _status, _update, _skip, _later });
        CancelButton = _later;
        AcceptButton = _update;
    }

    private async Task DownloadAndInstall()
    {
        _update.Enabled = _skip.Enabled = false;
        _later.Text = L.T("Anuluj");
        _status.Visible = false;
        _bar.Visible = true;
        _cts = new CancellationTokenSource();
        var progress = new Progress<int>(p => { _bar.Value = Math.Clamp(p, 0, 100); Text = L.F("{0}% – Pobieranie aktualizacji", p); });
        try
        {
            var file = await Updater.DownloadAsync(_info, progress, _cts.Token);
            Text = L.T("Instalowanie aktualizacji – ") + Ui.AppName;
            Updater.RunInstallerAndExit(file);
        }
        catch (OperationCanceledException) { Close(); }
        catch (Exception ex)
        {
            _bar.Visible = false;
            _status.Visible = true;
            _status.ForeColor = Color.Firebrick;
            _status.Text = L.T("Nie udało się pobrać aktualizacji: ") + ex.Message;
            _update.Enabled = true;
            _later.Text = L.T("Później");
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _cts?.Cancel();
        base.OnFormClosing(e);
    }

    public static void Show(IWin32Window owner, ReleaseInfo info, bool manual)
    {
        using var f = new UpdateForm(info, manual);
        f.ShowDialog(owner);
    }
}
