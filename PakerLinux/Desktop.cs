using System.Diagnostics;
using Paker.Core;

namespace Paker.Linux;

/// <summary>
/// Integracja z pulpitem Linuksa: otwieranie plików (xdg-open), program domyślny (xdg-mime)
/// i polecenia w menu menedżerów plików: Nautilus (GNOME), Nemo (Cinnamon), Dolphin (KDE / SteamOS), Caja (MATE).
/// Wszystko instalowane w katalogu domowym użytkownika – bez uprawnień administratora.
/// </summary>
internal static class Desktop
{
    public const string AppId = "io.github.jkusa87_art.Paker";

    /// <summary>Typy MIME archiwów, które Paker otwiera.</summary>
    public static readonly string[] MimeTypes =
    {
        "application/zip", "application/x-zip-compressed", "application/vnd.rar", "application/x-rar", "application/x-rar-compressed",
        "application/x-7z-compressed", "application/x-tar", "application/x-compressed-tar", "application/x-bzip-compressed-tar",
        "application/x-xz-compressed-tar", "application/x-zstd-compressed-tar", "application/gzip", "application/x-gzip",
        "application/x-bzip2", "application/x-bzip", "application/x-xz", "application/zstd", "application/x-zstd", "application/x-lzip",
        "application/x-arj", "application/x-lha",
    };

    /// <summary>Polecenie uruchamiające Pakera (AppImage, Flatpak albo zwykła instalacja).</summary>
    public static string LaunchCommand
    {
        get
        {
            var appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            if (!string.IsNullOrEmpty(appImage)) return Quote(appImage);
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID"))) return "flatpak run " + AppId;
            if (File.Exists("/usr/bin/paker")) return "/usr/bin/paker";
            return Quote(Environment.ProcessPath ?? "paker");
        }
    }

    public static bool IsFlatpak => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID"));

    /// <summary>macOS – ten sam program (Avalonia), ale bez integracji z pulpitem Linuksa (xdg, menu menedżerów plików).</summary>
    public static bool IsMac => OperatingSystem.IsMacOS();

    /// <summary>Czy dostępne są polecenia w menu menedżera plików i ustawianie programu domyślnego (tylko Linux poza Flatpakiem).</summary>
    public static bool HasDesktopIntegration => !IsFlatpak && !IsMac;

    private static string Quote(string s) => s.Contains(' ') ? "\"" + s + "\"" : s;

    private static string DataHome
    {
        get
        {
            var x = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            return string.IsNullOrEmpty(x) ? Path.Combine(Settings.Home, ".local", "share") : x;
        }
    }

    /// <summary>Otwiera plik lub folder w domyślnym programie systemu.</summary>
    public static void Open(string path)
    {
        try
        {
            if (IsMac) { Process.Start(new ProcessStartInfo("open") { ArgumentList = { path }, UseShellExecute = false }); return; }
            if (IsFlatpak) Run("xdg-open", path);
            else Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { path }, UseShellExecute = false });
        }
        catch { }
    }

    /// <summary>Pokazuje plik w menedżerze plików (zaznaczony, jeśli się da).</summary>
    public static void Reveal(string path)
    {
        if (IsMac)
        {
            try { Process.Start(new ProcessStartInfo("open") { ArgumentList = { "-R", path }, UseShellExecute = false }); } catch { }
            return;
        }
        try
        {
            var uri = new Uri(path).AbsoluteUri;
            var p = Process.Start(new ProcessStartInfo("dbus-send")
            {
                ArgumentList = { "--session", "--dest=org.freedesktop.FileManager1", "--type=method_call", "/org/freedesktop/FileManager1",
                                 "org.freedesktop.FileManager1.ShowItems", $"array:string:{uri}", "string:" },
                UseShellExecute = false, RedirectStandardError = true,
            });
            p?.WaitForExit(3000);
            if (p == null || p.ExitCode != 0) Open(Path.GetDirectoryName(path) ?? path);
        }
        catch { Open(Path.GetDirectoryName(path) ?? path); }
    }

    public static void OpenUrl(string url) => Open(url);

    private static int Run(string file, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return -1;
            p.WaitForExit(10000);
            return p.ExitCode;
        }
        catch { return -1; }
    }

    /// <summary>Ustawia Pakera jako program domyślny dla archiwów. Zwraca true, gdy się udało.</summary>
    public static bool SetAsDefault()
    {
        if (IsMac) return false; // macOS: Finder → Informacje → „Otwórz za pomocą” → „Zmień wszystkie…”
        EnsureDesktopEntry();
        var args = new List<string> { "default", AppId + ".desktop" };
        args.AddRange(MimeTypes);
        return Run("xdg-mime", args.ToArray()) == 0;
    }

    /// <summary>
    /// Gdy Paker działa z AppImage albo z rozpakowanego tar.gz, system nie zna jego pliku .desktop – zakładamy go
    /// w ~/.local/share/applications, żeby działały „Otwórz za pomocą” i program domyślny. (Paczki .deb/.rpm/Flatpak mają własny.)
    /// </summary>
    public static void EnsureDesktopEntry()
    {
        if (IsFlatpak || File.Exists($"/usr/share/applications/{AppId}.desktop")) return;
        try
        {
            var dir = Path.Combine(DataHome, "applications");
            Directory.CreateDirectory(dir);
            var icon = InstallIcon();
            File.WriteAllText(Path.Combine(dir, AppId + ".desktop"),
                "[Desktop Entry]\nType=Application\nName=Paker\n" +
                $"Comment={L.T("Darmowy archiwizator ZIP, RAR i 7z – bez reklam i wersji próbnej.")}\n" +
                $"Exec={LaunchCommand} %F\nIcon={icon}\nTerminal=false\nCategories=Utility;Archiving;Compression;\n" +
                $"MimeType={string.Join(";", MimeTypes)};\nStartupWMClass=paker\n");
            Run("update-desktop-database", dir);
        }
        catch { }
    }

    private static string InstallIcon()
    {
        try
        {
            var dir = Path.Combine(DataHome, "icons", "hicolor", "512x512", "apps");
            Directory.CreateDirectory(dir);
            var dest = Path.Combine(dir, AppId + ".png");
            var local = Path.Combine(AppContext.BaseDirectory, "paker.png");
            if (File.Exists(local)) File.Copy(local, dest, true);
            else
            {
                using var src = Avalonia.Platform.AssetLoader.Open(new Uri("avares://paker/Assets/paker.png"));
                using var fs = File.Create(dest);
                src.CopyTo(fs);
            }
            return AppId;
        }
        catch { return "package-x-generic"; }
    }

    // ───────────── polecenia w menu menedżerów plików ─────────────

    private static string NautilusDir => Path.Combine(DataHome, "nautilus", "scripts");
    private static string CajaDir => Path.Combine(Settings.Home, ".config", "caja", "scripts");
    private static string NemoDir => Path.Combine(DataHome, "nemo", "actions");
    private static string DolphinDir => Path.Combine(DataHome, "kio", "servicemenus");

    private static (string File, string Label, string Arg, bool OnlyArchives)[] Actions => new[]
    {
        ("extract-here", L.T("Wypakuj tutaj"), "--extract-here", true),
        ("extract-folder", L.T("Wypakuj do osobnego folderu"), "--extract-folder", true),
        ("add", L.T("Dodaj do archiwum…"), "--add", false),
        ("zip", L.T("Spakuj do ZIP"), "--zip", false),
        ("7z", L.T("Spakuj do 7z"), "--7z", false),
    };

    public static bool FileManagerMenuInstalled =>
        File.Exists(Path.Combine(DolphinDir, "paker.desktop")) || File.Exists(Path.Combine(NemoDir, "paker-extract-here.nemo_action"))
        || Directory.Exists(Path.Combine(NautilusDir, "Paker"));

    /// <summary>Dodaje polecenia Pakera do menu Nautilus, Nemo, Caja i Dolphin (pod prawym przyciskiem myszy).</summary>
    public static void InstallFileManagerMenu()
    {
        if (IsMac) return;
        EnsureDesktopEntry();
        var cmd = LaunchCommand;
        var archiveMimes = string.Join(";", MimeTypes);

        // Nautilus / Caja: skrypty w podmenu „Skrypty → Paker”
        foreach (var root in new[] { NautilusDir, CajaDir })
        {
            try
            {
                var dir = Path.Combine(root, "Paker");
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                foreach (var a in Actions)
                {
                    var f = Path.Combine(dir, a.Label.TrimEnd('…'));
                    File.WriteAllText(f,
                        "#!/bin/sh\n# Paker – polecenie menu menedżera plików\n" +
                        "IFS='\n'\n" +
                        $"exec {cmd} {a.Arg} $NAUTILUS_SCRIPT_SELECTED_FILE_PATHS $CAJA_SCRIPT_SELECTED_FILE_PATHS\n");
                    File.SetUnixFileMode(f, (UnixFileMode)0b111_101_101);
                }
            }
            catch { }
        }

        // Nemo (Cinnamon)
        try
        {
            Directory.CreateDirectory(NemoDir);
            foreach (var a in Actions)
            {
                File.WriteAllText(Path.Combine(NemoDir, $"paker-{a.File}.nemo_action"),
                    "[Nemo Action]\n" +
                    $"Name={a.Label}\nComment=Paker\nExec={cmd} {a.Arg} %F\nIcon-Name={AppId}\n" +
                    "Selection=notnone\n" + (a.OnlyArchives ? $"Mimetypes={archiveMimes};\n" : "Extensions=any;\n") +
                    "Quote=double\n");
            }
        }
        catch { }

        // Dolphin (KDE Plasma, także SteamOS w trybie pulpitu)
        try
        {
            Directory.CreateDirectory(DolphinDir);
            var archives = Actions.Where(a => a.OnlyArchives).ToArray();
            var all = Actions.Where(a => !a.OnlyArchives).ToArray();
            string Section(string id, (string File, string Label, string Arg, bool OnlyArchives) a) =>
                $"[Desktop Action {a.File}]\nName={a.Label}\nIcon={AppId}\nExec={cmd} {a.Arg} %F\n\n";
            var dirMenu = Path.Combine(DolphinDir, "paker.desktop");
            File.WriteAllText(dirMenu,
                "[Desktop Entry]\nType=Service\nX-KDE-ServiceTypes=KonqPopupMenu/Plugin\n" +
                $"MimeType={archiveMimes};\nX-KDE-Submenu=Paker\n" +
                $"Actions={string.Join(";", archives.Select(a => a.File))};\n\n" +
                string.Concat(archives.Select(a => Section("a", a))));
            var allMenu = Path.Combine(DolphinDir, "paker-pack.desktop");
            File.WriteAllText(allMenu,
                "[Desktop Entry]\nType=Service\nX-KDE-ServiceTypes=KonqPopupMenu/Plugin\n" +
                "MimeType=all/all;\nX-KDE-Submenu=Paker\n" +
                $"Actions={string.Join(";", all.Select(a => a.File))};\n\n" +
                string.Concat(all.Select(a => Section("b", a))));
            // Plasma 6 wymaga, by pliki menu były wykonywalne
            File.SetUnixFileMode(dirMenu, (UnixFileMode)0b111_101_101);
            File.SetUnixFileMode(allMenu, (UnixFileMode)0b111_101_101);
        }
        catch { }
    }

    public static void UninstallFileManagerMenu()
    {
        foreach (var d in new[] { Path.Combine(NautilusDir, "Paker"), Path.Combine(CajaDir, "Paker") })
            try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
        try { foreach (var f in Directory.Exists(NemoDir) ? Directory.GetFiles(NemoDir, "paker-*.nemo_action") : Array.Empty<string>()) File.Delete(f); } catch { }
        foreach (var f in new[] { "paker.desktop", "paker-pack.desktop" })
            try { File.Delete(Path.Combine(DolphinDir, f)); } catch { }
    }
}
