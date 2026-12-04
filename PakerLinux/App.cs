using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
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
        Styles.Add(new FluentTheme());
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
                desktop.MainWindow = new MainWindow(cmd.Files.FirstOrDefault());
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
