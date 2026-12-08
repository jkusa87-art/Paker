using Paker.Core;
using UIKit;

namespace Paker.iOS;

/// <summary>Pakowanie wybranych plików do ZIP (także z hasłem) albo 7z – wynik w Plikach: Na moim iPhonie → Paker.</summary>
internal static class Packing
{
    public static async Task Pack(UIViewController vc, List<string> files, string? tempToDelete = null)
    {
        try
        {
            var suggested = files.Count == 1 ? Path.GetFileNameWithoutExtension(files[0]) : L.T("Archiwum");
            var name = await Ui.Prompt(vc, L.T("Spakuj"), L.F("Pakujesz: {0} {1}", files.Count, files.Count == 1 ? L.T("element") : L.T("elementy/elementów")) + "\n\n" + L.T("Nazwa archiwum"),
                suggested, L.T("Archiwum"), ok: L.T("Dalej"));
            if (name == null) return;
            name = LanProtocol.SafeFileName(string.IsNullOrWhiteSpace(name) ? L.T("Archiwum") : name.Trim());

            var formats = new[] { OutputFormat.Zip, OutputFormat.SevenZip, OutputFormat.TarGz };
            var f = await Ui.Choose(vc, L.T("Format"), null,
                new[] { L.T("ZIP (otworzy każdy telefon i komputer)"), L.T("7z (mniejszy plik)"), "TAR.GZ", L.T("ZIP z hasłem (AES-256)") });
            if (f < 0) return;
            string? password = null;
            var format = f == 3 ? OutputFormat.Zip : formats[f];
            if (f == 3)
            {
                password = await Ui.Prompt(vc, L.T("Hasło"), L.T("Hasło (opcjonalnie, szyfrowanie AES-256)"), "", L.T("Hasło"), secure: true);
                if (string.IsNullOrEmpty(password)) return;
                var again = await Ui.Prompt(vc, L.T("Powtórz hasło:"), null, "", L.T("Hasło"), secure: true);
                if (again != password) { await Ui.Alert(vc, L.T("Błąd"), L.T("Hasła nie są takie same.")); return; }
            }

            var dest = Ui.Unique(Path.Combine(Ui.Documents, name + OutputFormats.Extension(format)));
            var (ok, _) = await Ui.Run(vc, L.T("Pakowanie"), (busy, ct) =>
            {
                ArchiveService.Create(dest, files, new CreateOptions { Format = format, Level = 5, Password = password }, busy.Progress, ct);
                return true;
            });
            if (!ok) { Ui.TryDelete(dest); return; }
            await AfterCreated(vc, dest);
        }
        finally { Ui.TryDelete(tempToDelete); }
    }

    /// <summary>Co dalej z gotowym plikiem: udostępnić, wysłać na komputer, pokazać w Plikach.</summary>
    public static async Task AfterCreated(UIViewController vc, string dest)
    {
        var c = await Ui.Choose(vc, L.F("Gotowe: {0} ({1})", Path.GetFileName(dest), Ui.Size(new FileInfo(dest).Length)), null,
            new[] { L.T("📤  Udostępnij (wyślij)"), L.T("💻  Wyślij na inne urządzenie"), L.T("📁  Pokaż pliki Pakera") });
        if (c == 0) Ui.Share(vc, dest);
        else if (c == 1) await Transfer.ShareOnNetwork(vc, dest, Path.GetFileName(dest));
        else if (c == 2) Ui.ShowInFiles(Ui.Documents);
    }
}
