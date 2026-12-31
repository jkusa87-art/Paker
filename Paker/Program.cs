using System.IO.Pipes;
using Paker.Core;

namespace Paker;

internal static class Program
{
    /// <summary>Polecenia, które Eksplorator wywołuje osobno dla każdego zaznaczonego pliku – zbieramy je w jedno.</summary>
    private static readonly HashSet<string> MultiCommands = new(StringComparer.OrdinalIgnoreCase)
        { "/add", "/zip", "/7z", "/extract-here", "/extract-folder", "/send" };

    [STAThread]
    private static void Main(string[] args)
    {
        L.Init(Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Paker\Settings")?.GetValue("Language") as string);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Theme.InitProcess();
        Application.ThreadException += (_, e) => Ui.Error(null, L.T("Nieoczekiwany błąd:\n") + e.Exception.Message);

        string? cmd = args.Length > 0 && args[0].StartsWith('/') ? args[0].ToLowerInvariant() : null;
        // „--dest=folder” – folder docelowy archiwum (menu po przeciągnięciu prawym przyciskiem myszy)
        var rest = (cmd == null ? args : args.Skip(1)).Where(a => a.Length > 0).ToList();
        var destArg = rest.FirstOrDefault(a => a.StartsWith("--dest=", StringComparison.OrdinalIgnoreCase));
        if (destArg != null)
        {
            rest.Remove(destArg);
            var d = destArg[7..].Trim('"');
            if (Directory.Exists(d)) CreateArchiveForm.DestinationFolder = d;
        }
        var files = ExpandLists(rest).ToList();

        // Wersja ze sklepu: polecenia instalatora (rejestr, Eksplorator) nie mają zastosowania.
        if (AppEnv.IsPackaged && cmd is "/setup" or "/register" or "/unregister" or "/restart-explorer" or "/settings" or "/set-default")
            return;

        if (cmd != null && MultiCommands.Contains(cmd))
        {
            var all = Aggregate(cmd, files);
            if (all == null) return; // pliki przekazane do pierwszej instancji
            files = all;
        }

        // Przy wielu zaznaczonych częściach archiwum wieloczęściowego rozpakowujemy tylko pierwszą.
        if (cmd is "/extract-here" or "/extract-folder" or "/extract-to" or "/test" && files.Count > 1)
            files = files.Where(f => !ArchiveService.IsSecondaryVolume(f)).ToList();

        // Osobne okienka (pakowanie, wypakowywanie, wysyłanie) kończą się same, więc do tego czasu aktualizacja musi poczekać.
        if (cmd is not (null or "/wznow" or "/setup" or "/register" or "/unregister" or "/restart-explorer" or "/set-default")) Wznowienie.Listen(() => false, () => { }, () => { });
        try
        {
            switch (cmd)
            {
                case null:
                case "/wznow": // kolejne okno po aktualizacji (Wznowienie.cs)
                    RunMain(files, cmd == null);
                    break;
                case "/add":
                    CreateArchiveForm.ShowAndCreate(null, files);
                    break;
                case "/zip":
                    CreateArchiveForm.QuickCreate(files, OutputFormat.Zip);
                    break;
                case "/7z":
                    CreateArchiveForm.QuickCreate(files, OutputFormat.SevenZip);
                    break;
                case "/extract-here":
                    foreach (var f in files) ExtractHere(f, smart: true);
                    break;
                case "/extract-folder":
                    foreach (var f in files) ExtractHere(f, smart: false);
                    break;
                case "/extract-to":
                    foreach (var f in files) ExtractTo(f);
                    break;
                case "/test":
                    foreach (var f in files) TestOnly(f);
                    break;
                case "/repair":
                    foreach (var f in files) Ui.Repair(null, f);
                    break;
                case "/send": // „Wyślij przez Paker” – na telefon w tej samej sieci
                    SendForm.Run(null, files);
                    break;
                case "/receive": // „Odbierz plik” – z telefonu (kod pokazuje telefon); opcjonalnie folder docelowy
                    // "%V" dla katalogu głównego dysku ("C:\") dociera jako C:" – naprawiamy
                    ReceiveForm.Run(null, files.Select(a => a.Trim('"')).Select(a => a.Length == 2 && a[1] == ':' ? a + "\\" : a).FirstOrDefault(Directory.Exists));
                    break;
                case "/setup": // wywoływane przez instalator
                    ShellIntegration.ApplyFromArgs(files);
                    break;
                case "/set-default": // wywoływane przez instalator
                    ShellIntegration.ChooseDefaultFor(null, new[] { ".zip", ".rar", ".7z" }, blockUntilDone: true);
                    break;
                case "/restart-explorer": // wywoływane przez instalator
                    ShellIntegration.RestartExplorer();
                    break;
                case "/register":
                    ShellIntegration.Apply(IntegrationSettings.Load());
                    break;
                case "/unregister":
                    ShellIntegration.Unregister();
                    break;
                case "/settings":
                    using (var f = new IntegrationForm { StartPosition = FormStartPosition.CenterScreen, ShowInTaskbar = true }) f.ShowDialog();
                    break;
                default:
                    Ui.Info(null,
                        L.T("Użycie:\n") +
                        L.T("Paker.exe [archiwum]\n") +
                        L.T("Paker.exe /add | /zip | /7z  pliki…\n") +
                        L.T("Paker.exe /extract-here | /extract-folder | /extract-to | /test  archiwum…\n") +
                        L.T("Paker.exe /send  pliki…  (wyślij na inne urządzenie)\n") +
                        L.T("Paker.exe /receive [folder]  (odbierz z innego urządzenia)\n") +
                        "Paker.exe /settings | /register | /unregister");
                    break;
            }
        }
        catch (Exception ex)
        {
            Ui.Error(null, ex.Message);
        }
        finally { Wznowienie.Stop(); }
    }

    /// <summary>
    /// „--list=plik” – lista ścieżek (jedna w wierszu, UTF-8) przekazana przez rozszerzenie menu Eksploratora
    /// w wersji MSIX; plik tymczasowy jest usuwany po odczytaniu.
    /// </summary>
    private static IEnumerable<string> ExpandLists(IEnumerable<string> args)
    {
        foreach (var a in args)
        {
            if (a.StartsWith("--list=", StringComparison.OrdinalIgnoreCase))
            {
                var path = a[7..].Trim('"');
                string[] lines;
                try { lines = File.ReadAllLines(path); } catch { continue; }
                try { File.Delete(path); } catch { }
                foreach (var l in lines) if (l.Trim().Length > 0) yield return l.Trim();
            }
            else yield return a;
        }
    }

    private static void RunMain(List<string> files, bool first = true)
    {
        var form = new MainForm();
        form.ListenForUpdate(files.Count == 0 ? Wznowienie.Claim(first) : null);
        if (files.Count > 0)
        {
            form.Shown += (_, _) =>
            {
                if (files.Count == 1 && File.Exists(files[0]) && ArchiveService.LooksLikeArchive(files[0])) form.OpenArchive(files[0]);
                else form.Pack(files);
            };
        }
        Application.Run(form);
    }

    private static void ExtractHere(string archive, bool smart)
    {
        string? pw = null;
        string? result = null;
        Ui.Run(null, L.T("Wypakowywanie: ") + Path.GetFileName(archive), Path.GetFileName(archive), ref pw, (p, pf, prog, ct) =>
        {
            var o = new ExtractOptions { Password = p, OnConflict = Ui.ConflictAsker(pf, OverwriteMode.Ask) };
            if (smart) result = ArchiveService.SmartExtract(archive, o, prog, ct);
            else
            {
                var dest = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archive))!, ArchiveService.ArchiveBaseName(archive));
                ArchiveService.Extract(archive, dest, o, prog, ct);
                result = dest;
            }
        }, lift: LiftMode.Shrink);
    }

    private static void ExtractTo(string archive)
    {
        var suggested = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archive))!, ArchiveService.ArchiveBaseName(archive));
        using var f = new ExtractForm(suggested, false) { StartPosition = FormStartPosition.CenterScreen, ShowInTaskbar = true };
        if (f.ShowDialog() != DialogResult.OK || f.Destination.Length == 0) return;
        string dest = f.Destination, title = Path.GetFileName(archive);
        bool keep = f.KeepFolders; var mode = f.Mode;
        string? pw = null;
        if (Ui.Run(null, L.T("Wypakowywanie: ") + title, title, ref pw, (p, pf, prog, ct) =>
                ArchiveService.Extract(archive, dest, new ExtractOptions { Password = p, KeepFolders = keep, OnConflict = Ui.ConflictAsker(pf, mode) }, prog, ct), lift: LiftMode.Shrink)
            && f.OpenAfter)
            Ui.OpenInExplorer(dest);
    }

    private static void TestOnly(string archive)
    {
        string? pw = null;
        (int ok, List<string> errors) res = default;
        var name = Path.GetFileName(archive);
        if (!Ui.Run(null, L.T("Testowanie: ") + name, name, ref pw, (p, pf, prog, ct) => res = ArchiveService.Test(archive, p, prog, ct))) return;
        res.errors ??= new();
        if (res.errors.Count == 0) Ui.Info(null, L.F("{0}\n\nArchiwum jest poprawne. Sprawdzono plików: {1}.", name, res.ok));
        else MessageBox.Show(L.F("{0}\n\nWykryto błędy ({1}):\n", name, res.errors.Count) + string.Join("\n", res.errors.Take(15)), Ui.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        if (res.errors.Count > 0 && ArchiveRepair.CanRepair(archive) && Ui.Confirm(null, L.T("Zapisać obok nowy plik z tym, co jest nieuszkodzone?\n\nOryginał się nie zmieni."))) Ui.Repair(null, archive);
    }

    /// <summary>
    /// Zbiera ścieżki z wielu procesów uruchomionych jednocześnie przez Eksploratora (zaznaczenie wielu plików).
    /// Pierwszy proces zostaje „liderem” i zwraca pełną listę; pozostałe przekazują swoje pliki i zwracają null.
    /// </summary>
    private static List<string>? Aggregate(string cmd, List<string> mine)
    {
        var name = $"Paker_{cmd.TrimStart('/')}_{Environment.UserName}_{System.Diagnostics.Process.GetCurrentProcess().SessionId}";
        using var mutex = new Mutex(true, @"Local\" + name, out bool leader);
        if (!leader)
        {
            for (int attempt = 0; attempt < 25; attempt++)
            {
                try
                {
                    using var client = new NamedPipeClientStream(".", name, PipeDirection.Out);
                    client.Connect(150);
                    using var w = new StreamWriter(client);
                    foreach (var f in mine) w.WriteLine(f);
                    return null;
                }
                catch { Thread.Sleep(80); }
            }
            return mine; // lider już skończył zbierać – działamy samodzielnie
        }

        var all = new List<string>(mine);
        var deadline = DateTime.UtcNow.AddMilliseconds(700);
        while (true)
        {
            var left = deadline - DateTime.UtcNow;
            if (left <= TimeSpan.Zero) break;
            using var server = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            var wait = server.WaitForConnectionAsync();
            try
            {
                if (!wait.Wait(left)) break;
            }
            catch { break; }
            using var r = new StreamReader(server);
            string? line;
            while ((line = r.ReadLine()) != null) if (line.Length > 0) all.Add(line);
            deadline = DateTime.UtcNow.AddMilliseconds(500);
        }
        try { mutex.ReleaseMutex(); } catch { }
        return all.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
