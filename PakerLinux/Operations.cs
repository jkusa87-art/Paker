using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Paker.Core;

namespace Paker.Linux;

/// <summary>Okno postępu długiej operacji (wypakowywanie, pakowanie, testowanie) z przyciskiem Anuluj.</summary>
internal sealed class ProgressWindow : Window
{
    private readonly ProgressBar _bar = new() { Minimum = 0, Maximum = 100, Height = 18, Width = 440 };
    private readonly TextBlock _file = new() { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 440, Foreground = Brushes.Gray };
    private readonly TextBlock _stats = new() { FontSize = 12, Foreground = Brushes.Gray };
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly string _title;
    public readonly CancellationTokenSource Cts = new();
    public bool AllowClose;

    public ProgressWindow(string title, string subject)
    {
        _title = title;
        Title = title; Icon = Ui.AppIcon; SizeToContent = SizeToContent.WidthAndHeight; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var cancel = new Button { Content = L.T("Anuluj"), MinWidth = 100, HorizontalAlignment = HorizontalAlignment.Right, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => { Cts.Cancel(); cancel.IsEnabled = false; cancel.Content = L.T("Anulowanie…"); };
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(18), Spacing = 18,
            Children =
            {
                new Image { Source = Ui.Logo, Width = 72, Height = 72, VerticalAlignment = VerticalAlignment.Top },
                new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = title + "…", FontSize = 16, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = subject, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 440, Foreground = Brushes.Gray },
                        _bar, _stats, _file, cancel,
                    }
                }
            }
        };
        Closing += (_, e) => { if (!AllowClose) { e.Cancel = true; Cts.Cancel(); } };
    }

    public void Report(ProgressInfo p)
    {
        _bar.Value = p.Percent;
        Title = $"{p.Percent}% – {_title}";
        _file.Text = p.CurrentFile;
        var secs = Math.Max(0.5, _sw.Elapsed.TotalSeconds);
        var speed = p.BytesDone / secs;
        var left = speed > 0 && p.BytesTotal > p.BytesDone ? TimeSpan.FromSeconds((p.BytesTotal - p.BytesDone) / speed) : TimeSpan.Zero;
        _stats.Text = L.F("{0} z {1} plików   •   {2} z {3}   •   {4}/s", p.FilesDone, p.FilesTotal, Ui.Size(p.BytesDone), Ui.Size(p.BytesTotal), Ui.Size((long)speed))
                      + (left > TimeSpan.Zero ? L.F("   •   pozostało ok. {0}", left.ToString(left.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss")) : "");
    }
}

/// <summary>Uruchamianie operacji na archiwach w tle: okno postępu, pytania o hasło i nadpisywanie, obsługa błędów.</summary>
internal static class Operations
{
    /// <summary>Zapamiętane hasła do archiwów w tej sesji (żeby nie pytać kilka razy).</summary>
    public static readonly Dictionary<string, string> Passwords = new();

    /// <summary>
    /// Wykonuje operację z oknem postępu. Gdy archiwum wymaga hasła – pyta i ponawia.
    /// Zwraca true, gdy operacja się udała.
    /// </summary>
    public static async Task<bool> Run(Window? owner, string title, string archiveForPassword, string subject,
        Action<string?, IProgress<ProgressInfo>, CancellationToken, ProgressWindow> work)
    {
        Passwords.TryGetValue(archiveForPassword, out var password);
        bool wrong = false;
        while (true)
        {
            var pw = new ProgressWindow(title, subject);
            if (owner != null) pw.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var progress = new Progress<ProgressInfo>(pw.Report);
            Exception? error = null;
            var shown = owner != null && owner.IsVisible ? pw.ShowDialog(owner) : ShowAndWait(pw);
            var pass = password;
            try { await Task.Run(() => work(pass, progress, pw.Cts.Token, pw)); }
            catch (Exception ex) { error = ex; }
            pw.AllowClose = true;
            pw.Close();
            await shown;

            if (error == null)
            {
                if (password != null) Passwords[archiveForPassword] = password;
                return true;
            }
            if (error is OperationCanceledException || pw.Cts.IsCancellationRequested) return false;
            if (error is PakerException { NeedsPassword: true })
            {
                wrong = !string.IsNullOrEmpty(password);
                password = await Ui.AskPassword(owner, Path.GetFileName(archiveForPassword), wrong);
                if (password == null) return false;
                continue;
            }
            await Ui.Error(owner, error is PakerException ? error.Message : L.T("Nie można otworzyć pliku:\n{0}").Replace("{0}", archiveForPassword) + "\n\n" + error.Message);
            return false;
        }
    }

    /// <summary>Naprawia ZIP albo dokument i mówi, co się udało. Zwraca nowy plik albo null.</summary>
    public static async Task<string?> Repair(Window? owner, string path)
    {
        RepairReport? report = null;
        if (!await Run(owner, L.T("Naprawianie: ") + Path.GetFileName(path), path, Path.GetFileName(path), (_, prog, ct, _) => report = ArchiveRepair.Repair(path, prog, ct)) || report == null) return null;
        await Ui.Info(owner, report.Message());
        return report.OutputPath;
    }

    private static Task ShowAndWait(Window w)
    {
        var tcs = new TaskCompletionSource();
        w.Closed += (_, _) => tcs.TrySetResult();
        w.Show();
        return tcs.Task;
    }

    /// <summary>Wywołanie pytania o nadpisanie z wątku roboczego (blokuje wątek roboczy do odpowiedzi).</summary>
    public static Func<string, OverwriteChoice> ConflictAsker(Func<Window?> owner)
    {
        OverwriteChoice? sticky = null;
        return path =>
        {
            if (sticky is OverwriteChoice s) return s == OverwriteChoice.YesToAll ? OverwriteChoice.Yes : OverwriteChoice.No;
            var c = Dispatcher.UIThread.InvokeAsync(() => Ui.AskOverwrite(owner(), path)).GetAwaiter().GetResult();
            if (c is OverwriteChoice.YesToAll or OverwriteChoice.NoToAll) sticky = c;
            return c switch { OverwriteChoice.YesToAll => OverwriteChoice.Yes, OverwriteChoice.NoToAll => OverwriteChoice.No, _ => c };
        };
    }

    /// <summary>„Wypakuj tutaj” – obok archiwum, inteligentnie (jeden folder główny → bez dodatkowego folderu).</summary>
    public static async Task<string?> ExtractHere(Window? owner, string archive, bool separateFolder)
    {
        string? result = null;
        var ok = await Run(owner, L.T("Wypakowywanie"), archive, Path.GetFileName(archive), (pass, prog, ct, pw) =>
        {
            var o = new ExtractOptions { Password = pass, OnConflict = ConflictAsker(() => pw) };
            if (separateFolder)
            {
                var parent = Path.GetDirectoryName(Path.GetFullPath(archive))!;
                var dest = Path.Combine(parent, ArchiveService.ArchiveBaseName(archive));
                if (File.Exists(dest)) dest += "_";
                ArchiveService.Extract(archive, dest, o, prog, ct);
                result = dest;
            }
            else result = ArchiveService.SmartExtract(archive, o, prog, ct);
        });
        return ok ? result : null;
    }

    /// <summary>Szybkie pakowanie zaznaczonych plików do ZIP/7z obok nich (z menu menedżera plików).</summary>
    public static async Task<string?> QuickPack(Window? owner, IReadOnlyList<string> sources, OutputFormat fmt)
    {
        var first = sources[0];
        var dir = Path.GetDirectoryName(Path.GetFullPath(first.TrimEnd('/')))!;
        var name = sources.Count == 1 ? Path.GetFileNameWithoutExtension(first.TrimEnd('/')) : new DirectoryInfo(dir).Name;
        if (string.IsNullOrEmpty(name)) name = L.T("archiwum");
        var dest = Path.Combine(dir, name + OutputFormats.Extension(fmt));
        for (int i = 2; File.Exists(dest); i++) dest = Path.Combine(dir, $"{name} ({i}){OutputFormats.Extension(fmt)}");
        var ok = await Run(owner, L.T("Pakowanie"), dest, Path.GetFileName(dest), (_, prog, ct, _) =>
            ArchiveService.Create(dest, sources, new CreateOptions { Format = fmt, Level = Settings.Current.LastLevel }, prog, ct));
        return ok ? dest : null;
    }
}
