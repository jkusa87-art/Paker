using Avalonia;
using Paker.Core;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]
[assembly: System.Runtime.Versioning.SupportedOSPlatform("macos")]

namespace Paker.Linux;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Settings.Load();
        L.Init(Settings.Current.Language);
        // daty i liczby w formacie wybranego języka (gdy użytkownik wybrał język ręcznie albo system nie ma ustawionego LANG)
        if (Settings.Current.Language != "auto" || System.Globalization.CultureInfo.CurrentCulture.Name.Length == 0)
        {
            try
            {
                var ci = System.Globalization.CultureInfo.GetCultureInfo(L.Language == "zh" ? "zh-CN" : L.Language);
                System.Globalization.CultureInfo.DefaultThreadCurrentCulture = ci;
                System.Globalization.CultureInfo.CurrentCulture = ci;
            }
            catch { }
        }

        if (args.Length > 0 && args[0] is "--version" or "-v") { Console.WriteLine($"Paker {Updater.Current}"); return 0; }
        if (args.Length > 0 && args[0] is "--help" or "-h") { Console.WriteLine(Cli.Help); return 0; }
        if (args.Length > 0 && args[0] == "--install-menu") { Desktop.InstallFileManagerMenu(); return 0; }
        if (args.Length > 0 && args[0] == "--uninstall-menu") { Desktop.UninstallFileManagerMenu(); return 0; }

        App.Args = args;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .With(new X11PlatformOptions { WmClass = "paker" })
            .With(new MacOSPlatformOptions { ShowInDock = true })
            .LogToTrace();
}

/// <summary>
/// Polecenia z wiersza poleceń (używane przez menu menedżerów plików):
///   paker plik.zip                  – otwiera archiwum
///   paker --extract-here a.zip …    – wypakowuje obok archiwum
///   paker --extract-folder a.zip …  – wypakowuje do folderu o nazwie archiwum
///   paker --add pliki…              – okno „Dodaj do archiwum”
///   paker --zip / --7z pliki…       – szybkie pakowanie obok plików
/// </summary>
internal static class Cli
{
    public sealed record Command(string? Action, List<string> Files);

    public const string Help =
        "Paker – darmowy archiwizator ZIP, RAR, 7z\n\n" +
        "  paker [archiwum]                 otwórz archiwum\n" +
        "  paker --extract-here PLIKI…      wypakuj obok archiwum\n" +
        "  paker --extract-folder PLIKI…    wypakuj do folderu o nazwie archiwum\n" +
        "  paker --repair PLIKI…            napraw uszkodzony ZIP, DOCX, XLSX, PPTX…\n" +
        "  paker --add PLIKI…               okno „Dodaj do archiwum”\n" +
        "  paker --zip PLIKI… | --7z PLIKI… spakuj obok plików\n" +
        "  paker --install-menu / --uninstall-menu   polecenia w menu menedżera plików\n" +
        "  paker --version";

    public static Command Parse(string[] args)
    {
        string? action = null;
        var files = new List<string>();
        foreach (var a in args)
        {
            if (a is "--extract-here" or "--extract-folder" or "--repair" or "--add" or "--zip" or "--7z") { action = a; continue; }
            if (a.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) { files.Add(new Uri(a).LocalPath); continue; }
            if (a.StartsWith("--")) continue;
            files.Add(a);
        }
        files = files.Where(f => File.Exists(f) || Directory.Exists(f)).Select(Path.GetFullPath).ToList();
        if (files.Count == 0) action = null;
        return new Command(action, files);
    }

    public static async Task<int> RunAsync(Command c)
    {
        try
        {
            switch (c.Action)
            {
                case "--extract-here":
                case "--extract-folder":
                    foreach (var f in c.Files.Where(f => File.Exists(f) && !ArchiveService.IsSecondaryVolume(f)))
                        if (await Operations.ExtractHere(null, f, c.Action == "--extract-folder") == null) return 1;
                    return 0;
                case "--repair":
                    foreach (var f in c.Files.Where(File.Exists))
                        if (await Operations.Repair(null, f) == null) return 1;
                    return 0;
                case "--zip":
                    return await Operations.QuickPack(null, c.Files, OutputFormat.Zip) != null ? 0 : 1;
                case "--7z":
                    return await Operations.QuickPack(null, c.Files, OutputFormat.SevenZip) != null ? 0 : 1;
                case "--add":
                {
                    var dlg = new CreateArchiveDialog(c.Files) { WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterScreen };
                    await Ui.Show(dlg, null);
                    if (dlg.DestPath is not { } dest) return 1;
                    var ok = await Operations.Run(null, L.T("Pakowanie"), dest, Path.GetFileName(dest), (_, prog, ct, _) =>
                        ArchiveService.Create(dest, c.Files, dlg.Options, prog, ct));
                    if (ok && dlg.RevealAfter) Desktop.Reveal(dest);
                    return ok ? 0 : 1;
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            await Ui.Error(null, ex.Message);
            return 1;
        }
    }
}
