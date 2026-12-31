using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Paker;

/// <summary>
/// Standard aktualizacji rodziny Paker (w programach na Electronie: desktop/wznowienie.js, wzór dla C#: PakerEditor/Wznowienie.cs). Menedżer albo instalator
/// prosi otwarty program, żeby się zamknął; po aktualizacji wracają te same archiwa. W czasie pakowania i innej pracy program odmawia i nikt go nie zabija.
///   &lt;program&gt;.gotowy            – program działa i rozumie prośbę
///   &lt;program&gt;-&lt;cokolwiek&gt;.zamknij – prośba; program kasuje ją, gdy teraz nie może się zamknąć
///   &lt;prośba&gt;.&lt;numer procesu&gt;    – to okno jest gotowe i czeka na pozostałe okna tego samego programu
/// </summary>
internal static class Wznowienie
{
    private static readonly string Id = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "Paker");
    private static readonly DateTime Started = DateTime.UtcNow;
    private static readonly HashSet<string> Refused = new();
    private static FileSystemWatcher? _watcher;
    private static int _busy;

    private static string Folder => Environment.GetEnvironmentVariable("PAKER_WZNOWIENIE") is { Length: > 0 } test ? test
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Paker", "aktualizacja");
    private static string Ready => Path.Combine(Folder, Id + ".gotowy");

    /// <summary>save: zapamiętaj stan (false = teraz nie można zamknąć); discard: inne okno odmówiło; close: zamknij to okno.</summary>
    public static void Listen(Func<bool> save, Action discard, Action close)
    {
        if (AppEnv.IsPackaged || _watcher != null) return; // wersję ze sklepu aktualizuje sam sklep
        try
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, Id + "-*.zamknij.*")) if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddMinutes(-2)) Drop(old);
            _watcher = new FileSystemWatcher(Folder, Id + "-*.zamknij") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            _watcher.Created += (_, _) => _ = Check(save, discard, close);
            _watcher.EnableRaisingEvents = true;
            File.WriteAllText(Ready, Environment.ProcessId.ToString());
        }
        catch { /* brak dostępu: aktualizacja działa jak dawniej */ }
    }

    /// <summary>Koniec programu: ostatnie okno zabiera znak gotowości.</summary>
    public static void Stop()
    {
        if (_watcher == null) return;
        try { _watcher.Dispose(); if (Others().Count == 0) Drop(Ready); } catch { }
    }

    private static async Task Check(Func<bool> save, Action discard, Action close)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            var request = Directory.GetFiles(Folder, Id + "-*.zamknij").FirstOrDefault(f =>
                f.EndsWith(".zamknij") && !Refused.Contains(f) && File.GetLastWriteTimeUtc(f) >= Started.AddSeconds(-1) && File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddMinutes(-2));
            if (request == null) return;
            bool ok = false;
            try { ok = save(); } catch { }
            string mark = request + "." + Environment.ProcessId;
            if (ok)
            {
                File.WriteAllText(mark, "");
                for (var until = Stopwatch.StartNew(); until.Elapsed.TotalSeconds < 18; await Task.Delay(120))
                {
                    if (Others().All(p => File.Exists(request + "." + p))) { Drop(Ready); close(); return; }
                    if (!File.Exists(request)) break; // inne okno odmówiło
                }
            }
            Refused.Add(request); Drop(request); Drop(mark); discard();
        }
        catch { try { discard(); } catch { } }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    /// <summary>Inne działające okna tego samego programu.</summary>
    private static List<int> Others()
    {
        var list = new List<int>();
        foreach (var p in Process.GetProcessesByName(Id))
            using (p)
                try { if (p.Id != Environment.ProcessId && string.Equals(p.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) list.Add(p.Id); }
                catch { /* konto innego użytkownika albo właśnie się kończy */ }
        return list;
    }

    private static void Drop(string? f) { try { if (f != null) File.Delete(f); } catch { } }

    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr h);

    /// <summary>Okno bez pracy, okienka i pytania na wierzchu.</summary>
    public static bool Idle(Form form) => Application.OpenForms.Count == 1 && IsWindowEnabled(form.Handle);

    // ───────── zapamiętane okna: jeden plik na okno (archiwum, folder w nim) ─────────

    private static string Kept => Path.Combine(ShellIntegration.DataDir, "Wznowienie");

    /// <summary>Zwraca plik ze stanem; puste okno też wraca, więc archive może być puste.</summary>
    public static string Write(string archive, string folder)
    {
        Directory.CreateDirectory(Kept);
        var file = Path.Combine(Kept, Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllLines(file, new[] { archive, folder });
        return file;
    }
    public static void Forget(string? file) => Drop(file);

    /// <summary>Stan dla tego okna. Gdy czeka kilka, dla pozostałych uruchamia kolejne okna. null = zwykły start.</summary>
    public static (string archive, string folder)? Claim(bool more)
    {
        if (!Directory.Exists(Kept)) return null;
        (string, string)? mine = null; int left = 0;
        foreach (var f in Directory.GetFiles(Kept, "*.txt").OrderBy(File.GetCreationTimeUtc))
        {
            if (mine != null) { left++; continue; }
            try
            {
                var own = f + "." + Environment.ProcessId; File.Move(f, own); // kto przeniesie, ten otwiera
                var l = File.ReadAllLines(own); bool fresh = File.GetLastWriteTimeUtc(own) > DateTime.UtcNow.AddDays(-1); Drop(own);
                if (fresh && l.Length > 1 && (l[0].Length == 0 || File.Exists(l[0]))) mine = (l[0], l[1]);
            }
            catch { /* drugie okno było szybsze */ }
        }
        if (more) for (; left > 0; left--) try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "/wznow") { UseShellExecute = false }); } catch { }
        return mine;
    }
}
