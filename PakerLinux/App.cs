using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Paker.Core;

namespace Paker.Linux;

internal sealed class App : Application
{
    public static string[] Args = Array.Empty<string>();

    public override void Initialize()
    {
        Name = "Paker";
        // wspólna paleta Paker: tło, karty, linie i pomarańcz
        static Avalonia.Media.Color C(string h) => Avalonia.Media.Color.Parse(h);
        Styles.Add(new FluentTheme
        {
            Palettes =
            {
                [ThemeVariant.Light] = new ColorPaletteResources { Accent = C("#f97316"), RegionColor = C("#f6f7fa") },
                [ThemeVariant.Dark] = new ColorPaletteResources { Accent = C("#f97316"), RegionColor = C("#0b101b") },
            }
        });
        // napis na pomarańczowym przycisku: ciemny, czytelny w obu trybach
        foreach (var state in new[] { "", ":pointerover", ":pressed" })
            Styles.Add(new Style(x => (state == "" ? x.OfType<Button>().Class("accent") : x.OfType<Button>().Class("accent").Class(state)).Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>())
            {
                Setters = { new Setter(Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, new Avalonia.Media.SolidColorBrush(C("#101828"))) }
            });
        Styles.Add(new StyleInclude(new Uri("avares://paker/")) { Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") });
        // wyrównanie liczb do prawej w kolumnach rozmiaru
        Styles.Add(new Style(x => x.OfType<DataGridCell>().Class("right"))
        {
            Setters = { new Setter(HorizontalContentAlignmentProperty, Avalonia.Layout.HorizontalAlignment.Right) }
        });
        // przyciski paska narzędzi: przezroczyste także gdy nieaktywne (jak w wersji Windows)
        Styles.Add(new Style(x => x.OfType<Button>().Class("tool").Class(":disabled").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>())
        {
            Setters = { new Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, Avalonia.Media.Brushes.Transparent) }
        });
        Styles.Add(new Style(x => x.OfType<Button>().Class("tool").Class(":disabled"))
        {
            Setters = { new Setter(Visual.OpacityProperty, 0.45) }
        });
        ApplyTheme();
    }

    private static readonly AvaloniaProperty HorizontalContentAlignmentProperty = ContentControl.HorizontalContentAlignmentProperty;

    public static void ApplyTheme()
    {
        if (Current == null) return;
        Current.RequestedThemeVariant = Settings.Current.Theme switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var cmd = Cli.Parse(Args);
            if (cmd.Action == null)
            {
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
                var main = new MainWindow(cmd.Files.FirstOrDefault());
                desktop.MainWindow = main;
                // macOS: Finder przekazuje pliki (podwójne kliknięcie, „Otwórz za pomocą”, upuszczenie na ikonę w Docku)
                // zdarzeniem systemowym, a nie w argumentach programu.
                if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
                {
                    activatable.Activated += (_, e) =>
                    {
                        if (e is not FileActivatedEventArgs fa) return;
                        var paths = fa.Files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
                        if (paths.Count == 0) return;
                        Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                        {
                            main.Activate();
                            if (paths.Count == 1 && File.Exists(paths[0]) && ArchiveService.LooksLikeArchive(paths[0])) await main.OpenArchive(paths[0]);
                            else await main.Pack(paths);
                        });
                    };
                }
            }
            else
            {
                // polecenie z menu menedżera plików – bez głównego okna, tylko okno postępu
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                _ = Cli.RunAsync(cmd).ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() => desktop.Shutdown(t.Result)));
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Uruchamia Pakera ponownie (np. po zmianie języka).</summary>
    public static void Restart(string? openPath)
    {
        try
        {
            var appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            var psi = new ProcessStartInfo(!string.IsNullOrEmpty(appImage) ? appImage : Environment.ProcessPath!) { UseShellExecute = false };
            if (openPath != null) psi.ArgumentList.Add(openPath);
            Process.Start(psi);
        }
        catch { }
        (Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
