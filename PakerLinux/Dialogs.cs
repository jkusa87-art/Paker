using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Paker.Core;

namespace Paker.Linux;

/// <summary>Okno „Dodaj do archiwum”: nazwa, folder, format, stopień kompresji, hasło.</summary>
internal sealed class CreateArchiveDialog : Window
{
    private readonly TextBox _name = new() { Width = 300 };
    private readonly TextBox _folder = new() { Width = 300 };
    private readonly ComboBox _format = new() { Width = 300 };
    private readonly ComboBox _level = new() { Width = 300 };
    private readonly TextBox _pass = new() { PasswordChar = '•', Width = 300 };
    private readonly TextBox _pass2 = new() { PasswordChar = '•', Width = 300 };
    private readonly CheckBox _contentsOnly = new() { Content = L.T("Pakuj tylko zawartość folderu (bez folderu nadrzędnego w archiwum)") };
    private readonly CheckBox _reveal = new() { Content = L.T("Pokaż archiwum w menedżerze plików po spakowaniu"), IsChecked = false };
    private readonly TextBlock _note = new() { Foreground = Brushes.Gray, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 470 };
    private static readonly OutputFormat[] Formats = { OutputFormat.Zip, OutputFormat.SevenZip, OutputFormat.Tar, OutputFormat.TarGz, OutputFormat.TarBz2, OutputFormat.GZip };
    private static readonly int[] Levels = { 0, 1, 3, 6, 9 };

    public string? DestPath { get; private set; }
    public CreateOptions Options { get; } = new();
    public bool RevealAfter => _reveal.IsChecked == true;

    public CreateArchiveDialog(IReadOnlyList<string> sources)
    {
        Title = L.T("Dodaj do archiwum – ") + (sources.Count == 1 ? Path.GetFileName(sources[0].TrimEnd('/')) : L.F("{0} elementów", sources.Count));
        Icon = Ui.AppIcon; SizeToContent = SizeToContent.WidthAndHeight; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var first = sources[0].TrimEnd('/');
        var dir = Path.GetDirectoryName(Path.GetFullPath(first)) ?? Settings.Home;
        var baseName = sources.Count == 1 ? (Directory.Exists(first) ? Path.GetFileName(first) : Path.GetFileNameWithoutExtension(first)) : new DirectoryInfo(dir).Name;
        _folder.Text = dir;

        foreach (var f in Formats) _format.Items.Add(OutputFormats.DisplayName(f));
        var last = Enum.TryParse<OutputFormat>(Settings.Current.LastFormat, out var lf) ? lf : OutputFormat.Zip;
        _format.SelectedIndex = Array.IndexOf(Formats, last);
        foreach (var l in new[] { "Bez kompresji (najszybciej)", "Najszybsza", "Szybka", "Normalna", "Ultra (najmniejszy plik)" }) _level.Items.Add(L.T(l));
        _level.SelectedIndex = Math.Max(0, Array.IndexOf(Levels, Settings.Current.LastLevel));
        if (_level.SelectedIndex < 0) _level.SelectedIndex = 3;
        _name.Text = baseName + OutputFormats.Extension(last);
        _contentsOnly.IsVisible = sources.Count == 1 && Directory.Exists(first);

        _format.SelectionChanged += (_, _) =>
        {
            var f = Formats[Math.Max(0, _format.SelectedIndex)];
            var n = _name.Text ?? "";
            var b = ArchiveService.ArchiveBaseName(n);
            if (b == L.T("archiwum") && n.Length > 0) b = Path.GetFileNameWithoutExtension(n);
            _name.Text = b + OutputFormats.Extension(f);
            UpdateNote();
        };

        var browse = new Button { Content = L.T("Przeglądaj…") };
        browse.Click += async (_, _) =>
        {
            var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = L.T("Wybierz folder docelowy") });
            if (r.Count > 0 && r[0].TryGetLocalPath() is { } p) _folder.Text = p;
        };
        var ok = new Button { Content = L.T("Pakuj"), MinWidth = 100, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        var cancel = new Button { Content = L.T("Anuluj"), MinWidth = 100, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        cancel.Click += (_, _) => Close();
        ok.Click += async (_, _) => await Accept();

        Grid Row(string label, Control c, Control? extra = null)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("160,Auto,Auto"), Margin = new Thickness(0, 3) };
            var t = new TextBlock { Text = L.T(label), VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(t); Grid.SetColumn(c, 1); g.Children.Add(c);
            if (extra != null) { extra.Margin = new Thickness(6, 0, 0, 0); Grid.SetColumn(extra, 2); g.Children.Add(extra); }
            return g;
        }

        Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 4,
            Children =
            {
                Row("Nazwa archiwum:", _name),
                Row("Folder docelowy:", _folder, browse),
                Row("Format:", _format),
                Row("Stopień kompresji:", _level),
                new TextBlock { Text = L.T("Szyfrowanie (ZIP: AES-256)"), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 2) },
                Row("Hasło:", _pass),
                Row("Powtórz hasło:", _pass2),
                _note, _contentsOnly, _reveal,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0), Children = { ok, cancel } },
            }
        };
        UpdateNote();
    }

    private void UpdateNote()
    {
        var f = Formats[Math.Max(0, _format.SelectedIndex)];
        bool zip = f == OutputFormat.Zip;
        _pass.IsEnabled = _pass2.IsEnabled = zip;
        _note.Text = zip ? L.T("Archiwum z hasłem (AES-256) otworzysz Pakerem, 7-Zipem, WinRARem i Bandizipem.")
                         : L.T("Szyfrowanie hasłem jest dostępne tylko dla formatu ZIP.");
    }

    private async Task Accept()
    {
        var name = (_name.Text ?? "").Trim();
        if (name.Length == 0) { await Ui.Error(this, L.T("Podaj nazwę archiwum.")); return; }
        if (name.Contains('/') || name.Contains('\0')) { await Ui.Error(this, L.T("Nieprawidłowa nazwa pliku.")); return; }
        if ((_pass.Text ?? "") != (_pass2.Text ?? "")) { await Ui.Error(this, L.T("Hasła się różnią.")); return; }
        var f = Formats[Math.Max(0, _format.SelectedIndex)];
        var dest = Path.Combine((_folder.Text ?? "").Trim(), name);
        if (File.Exists(dest) && !await Ui.YesNo(this, L.F("Plik „{0}” już istnieje. Zastąpić go?", name))) return;
        Options.Format = f;
        Options.Level = Levels[Math.Max(0, _level.SelectedIndex)];
        Options.Password = f == OutputFormat.Zip && !string.IsNullOrEmpty(_pass.Text) ? _pass.Text : null;
        Options.ContentsOnly = _contentsOnly.IsVisible && _contentsOnly.IsChecked == true;
        Settings.Current.LastFormat = f.ToString();
        Settings.Current.LastLevel = Options.Level;
        Settings.Save();
        DestPath = dest;
        Close();
    }
}

/// <summary>Kreator pierwszego uruchomienia: język, wygląd, program domyślny, menu menedżera plików.</summary>
internal sealed class FirstRunWindow : Window
{
    public FirstRunWindow()
    {
        Title = L.T("Witamy w Pakerze"); Icon = Ui.AppIcon; SizeToContent = SizeToContent.WidthAndHeight; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var lang = new ComboBox { Width = 330 };
        var codes = new List<string> { "auto" };
        lang.Items.Add(L.T("Automatycznie (język systemu)"));
        foreach (var (code, name) in L.Languages) { codes.Add(code); lang.Items.Add(name); }
        lang.SelectedIndex = Math.Max(0, codes.IndexOf(Settings.Current.Language));

        var light = new RadioButton { Content = L.T("Jasny"), GroupName = "t" };
        var dark = new RadioButton { Content = L.T("Ciemny"), GroupName = "t" };
        var sys = new RadioButton { Content = L.T("Jak system"), GroupName = "t" };
        (Settings.Current.Theme switch { "light" => light, "dark" => dark, _ => sys }).IsChecked = true;

        var def = new CheckBox { Content = new TextBlock { Text = L.T("Ustaw Paker jako domyślny program dla archiwów (.zip, .rar, .7z)"), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 }, IsChecked = Desktop.HasDesktopIntegration, IsVisible = !Desktop.IsMac };
        var menu = new CheckBox { Content = new TextBlock { Text = L.T("Dodaj polecenia Pakera do menu menedżera plików (Nautilus, Nemo, Dolphin, Caja)"), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 }, IsChecked = Desktop.HasDesktopIntegration, IsVisible = Desktop.HasDesktopIntegration };

        var ok = new Button { Content = L.T("Gotowe"), MinWidth = 110, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        var skip = new Button { Content = L.T("Pomiń"), MinWidth = 110, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        skip.Click += (_, _) => Close();
        ok.Click += (_, _) =>
        {
            var newLang = codes[Math.Max(0, lang.SelectedIndex)];
            var langChanged = newLang != Settings.Current.Language;
            Settings.Current.Language = newLang;
            Settings.Current.Theme = dark.IsChecked == true ? "dark" : light.IsChecked == true ? "light" : "system";
            App.ApplyTheme();
            if (def.IsVisible && def.IsChecked == true) Desktop.SetAsDefault();
            if (menu.IsVisible && menu.IsChecked == true) Desktop.InstallFileManagerMenu();
            Settings.Save();
            if (langChanged) { L.Init(newLang); RestartRequested = true; }
            Close();
        };

        Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 14, Width = 500,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 16,
                    Children =
                    {
                        new Image { Source = Ui.Logo, Width = 64, Height = 64 },
                        new StackPanel
                        {
                            VerticalAlignment = VerticalAlignment.Center, Spacing = 2,
                            Children =
                            {
                                new TextBlock { Text = L.T("Dzień dobry! Ustawmy Pakera w kilka sekund."), FontSize = 16, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 400 },
                                new TextBlock { Text = L.T("Wszystko zmienisz później w menu Narzędzia i Wygląd."), Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, MaxWidth = 400 },
                            }
                        }
                    }
                },
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("140,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 12,
                    Children =
                    {
                        new TextBlock { Text = L.T("Język:"), VerticalAlignment = VerticalAlignment.Center },
                        Cell(lang, 0, 1),
                        Cell(new TextBlock { Text = L.T("Wygląd:"), VerticalAlignment = VerticalAlignment.Center }, 1, 0),
                        Cell(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { light, dark, sys } }, 1, 1),
                    }
                },
                def, menu,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, skip } },
            }
        };
        Closed += (_, _) => { Settings.Current.FirstRunDone = true; Settings.Save(); };
    }

    public bool RestartRequested { get; private set; }

    private static Control Cell(Control c, int row, int col) { Grid.SetRow(c, row); Grid.SetColumn(c, col); return c; }
}
