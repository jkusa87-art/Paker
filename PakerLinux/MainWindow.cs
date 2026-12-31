using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Paker.Core;

namespace Paker.Linux;

/// <summary>Wiersz listy plików w archiwum.</summary>
public sealed class Row
{
    public required string Name { get; init; }
    public required string Path { get; init; }
    public bool IsDir { get; init; }
    public long Size { get; init; }
    public long Packed { get; init; }
    public DateTime? Modified { get; init; }
    public string Method { get; init; } = "";
    public long Crc { get; init; }
    public bool Encrypted { get; init; }
    public string SizeText => Ui.Size(Size);
    public string PackedText => IsDir || Packed <= 0 ? "" : Ui.Size(Packed);
    public string TypeText => IsDir ? L.T("Folder plików") : (System.IO.Path.GetExtension(Name).TrimStart('.').ToUpperInvariant() is { Length: > 0 } e ? e : L.T("Plik"));
    public string ModifiedText => Modified?.ToString("g") ?? "";
    public string CrcText => IsDir || Crc == 0 ? "" : Crc.ToString("X8");
    /// <summary>Klucz sortowania: foldery zawsze przed plikami.</summary>
    public string SortName => (IsDir ? "0" : "1") + Name;
}

/// <summary>Główne okno Pakera.</summary>
internal sealed class MainWindow : Window
{
    private ArchiveContents? _archive;
    private string _folder = "";              // bieżący folder w archiwum ("" = korzeń)
    private readonly DataGrid _grid = new() { IsReadOnly = true, CanUserReorderColumns = true, CanUserResizeColumns = true, CanUserSortColumns = true, SelectionMode = DataGridSelectionMode.Extended, GridLinesVisibility = DataGridGridLinesVisibility.None };
    private readonly TextBox _path = new() { IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { Margin = new Thickness(8, 3), FontSize = 12 };
    private readonly TextBlock _formatLabel = new() { Margin = new Thickness(8, 3), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly Panel _empty;
    private readonly List<Control> _needArchive = new();
    private readonly List<Control> _needModify = new();

    public MainWindow(string? openPath = null)
    {
        Title = "Paker"; Icon = Ui.AppIcon; Width = 1000; Height = 640; MinWidth = 640; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // ── kolumny listy ──
        _grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = L.T("Nazwa"), Width = new DataGridLength(320), SortMemberPath = nameof(Row.SortName),
            CellTemplate = new FuncDataTemplate<Row>((r, _) => r == null ? new TextBlock() : new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(6, 0),
                Children =
                {
                    Ui.Icon(r.IsDir ? Ui.Icons.Folder : r.Encrypted ? Ui.Icons.Lock : Ui.Icons.File, 16,
                        r.IsDir ? new SolidColorBrush(Color.Parse("#F2B84B")) : Brushes.Gray),
                    new TextBlock { Text = r.Name, VerticalAlignment = VerticalAlignment.Center },
                }
            }),
        });
        AddColumn("Rozmiar", nameof(Row.SizeText), nameof(Row.Size), 110, true);
        AddColumn("Spakowany", nameof(Row.PackedText), nameof(Row.Packed), 115, true);
        AddColumn("Typ", nameof(Row.TypeText), nameof(Row.TypeText), 130);
        AddColumn("Zmodyfikowano", nameof(Row.ModifiedText), nameof(Row.Modified), 150);
        AddColumn("Metoda", nameof(Row.Method), nameof(Row.Method), 90);
        AddColumn("CRC32", nameof(Row.CrcText), nameof(Row.Crc), 100);
        _grid.DoubleTapped += async (_, _) => await OpenSelected();
        _grid.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; await OpenSelected(); }
            else if (e.Key == Key.Back) { e.Handled = true; GoUp(); }
            else if (e.Key == Key.Delete) { e.Handled = true; await DeleteSelected(); }
        };
        _grid.ContextMenu = BuildContextMenu();

        // ── pasek narzędzi ──
        var tb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 4), Spacing = 2 };
        tb.Children.Add(Ui.ToolButton(Ui.Icons.Open, L.T("Otwórz"), async () => await OpenDialog(), L.T("Otwórz archiwum…")));
        tb.Children.Add(Ui.ToolButton(Ui.Icons.Pack, L.T("Spakuj"), async () => await PackFilesDialog(), L.T("Spakuj pliki…")));
        tb.Children.Add(Sep());
        tb.Children.Add(Need(Ui.ToolButton(Ui.Icons.Extract, L.T("Wypakuj"), async () => await ExtractTo(), L.T("Wypakuj do…"))));
        tb.Children.Add(Need(Ui.ToolButton(Ui.Icons.ExtractHere, L.T("Wypakuj tutaj"), async () => await ExtractNextTo(), L.T("Wypakuj obok archiwum"))));
        tb.Children.Add(Need(Ui.ToolButton(Ui.Icons.Test, L.T("Testuj"), async () => await TestArchive(), L.T("Testuj archiwum"))));
        tb.Children.Add(Sep());
        tb.Children.Add(NeedModify(Ui.ToolButton(Ui.Icons.Add, L.T("Dodaj"), async () => await AddFilesDialog(), L.T("Dodaj pliki do archiwum…"))));
        tb.Children.Add(NeedModify(Ui.ToolButton(Ui.Icons.Delete, L.T("Usuń"), async () => await DeleteSelected(), L.T("Usuń zaznaczone z archiwum"))));
        tb.Children.Add(Sep());
        tb.Children.Add(Need(Ui.ToolButton(Ui.Icons.Info, L.T("Informacje"), async () => await ShowInfo(), L.T("Właściwości archiwum"))));

        // ── pasek ścieżki ──
        var up = new Button { Content = Ui.Icon(Ui.Icons.Up, 16), Padding = new Thickness(6, 4), Margin = new Thickness(0, 0, 4, 0) };
        ToolTip.SetTip(up, L.T("Do folderu nadrzędnego (Backspace)"));
        up.Click += (_, _) => GoUp();
        Need(up);
        var pathBar = new DockPanel { Margin = new Thickness(8, 2, 8, 6), Children = { up, _path } };
        DockPanel.SetDock(up, Dock.Left);

        // ── ekran powitalny (gdy nie ma otwartego archiwum) ──
        var openBtn = new Button { Content = L.T("Otwórz archiwum…"), MinWidth = 180, HorizontalContentAlignment = HorizontalAlignment.Center };
        openBtn.Classes.Add("accent");
        openBtn.Click += async (_, _) => await OpenDialog();
        var packBtn = new Button { Content = L.T("Spakuj pliki…"), MinWidth = 180, HorizontalContentAlignment = HorizontalAlignment.Center };
        packBtn.Click += async (_, _) => await PackFilesDialog();
        _empty = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 14,
            Children =
            {
                new Image { Source = Ui.Logo, Width = 128, Height = 128 },
                new TextBlock { Text = L.T("Przeciągnij tutaj archiwum, aby je otworzyć,\nalbo pliki i foldery, aby je spakować."), TextAlignment = TextAlignment.Center, FontSize = 15, Foreground = Brushes.Gray },
                new TextBlock
                {
                    Text = L.T("Rozpakowuje: ZIP, RAR (także RAR5 i wieloczęściowe), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, ARJ, ZIPX\nPakuje: ZIP (także z hasłem AES-256), 7z, TAR, TAR.GZ, TAR.BZ2, GZ"),
                    TextAlignment = TextAlignment.Center, FontSize = 11, Foreground = Brushes.Gray,
                },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, Children = { openBtn, packBtn } },
            }
        };

        var statusBar = new DockPanel { Children = { _formatLabel, _status } };
        DockPanel.SetDock(_formatLabel, Dock.Right);
        var center = new Panel { Children = { _grid, _empty } };

        var root = new DockPanel();
        var menu = BuildMenu();
        var menuRow = new DockPanel { LastChildFill = true };
        var bar = BuildCornerBar();
        DockPanel.SetDock(bar, Dock.Right);
        menuRow.Children.Add(bar); menuRow.Children.Add(menu);
        foreach (var (c, d) in new (Control, Dock)[] { (menuRow, Dock.Top), (tb, Dock.Top), (pathBar, Dock.Top), (statusBar, Dock.Bottom) })
        { DockPanel.SetDock(c, d); root.Children.Add(c); }
        // baner z innymi programami Paker – na samym dole (pierwszy dokowany = najniżej)
        var adBar = PakerAds.Create("paker");
        DockPanel.SetDock(adBar, Dock.Bottom);
        root.Children.Insert(0, adBar);
        root.Children.Add(center);
        Content = root;

        // ── przeciągnij i upuść ──
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) => e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None);
        AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            var files = e.Data.GetFiles()?.Select(f => f.TryGetLocalPath()).Where(p => p != null).Cast<string>().ToList();
            if (files is { Count: > 0 }) await HandleDrop(files);
        });

        KeyDown += async (_, e) =>
        {
            if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.O) { e.Handled = true; await OpenDialog(); }
        };

        Opened += async (_, _) =>
        {
            if (!Settings.Current.FirstRunDone)
            {
                var fr = new FirstRunWindow();
                await fr.ShowDialog(this);
                if (fr.RestartRequested) { App.Restart(openPath); return; }
            }
            if (openPath != null) await OpenArchive(openPath);
        };
        UpdateUi();
    }

    private void AddColumn(string header, string binding, string sort, double width, bool right = false)
    {
        var c = new DataGridTextColumn { Header = L.T(header), Binding = new Binding(binding), SortMemberPath = sort, Width = new DataGridLength(width) };
        if (right) c.CellStyleClasses.Add("right");
        _grid.Columns.Add(c);
    }

    private static Control Sep() => new Border { Width = 1, Margin = new Thickness(6, 8), Background = Brushes.LightGray };

    private Control Need(Control c) { _needArchive.Add(c); return c; }
    private Control NeedModify(Control c) { _needModify.Add(c); return c; }

    // ───────────────────────── prawy róg: ustawienia, a w nich tryb i język ─────────────────────────

    private Control BuildCornerBar()
    {
        Button Round(Control glyph, string tip) => new Button
        {
            Width = 32, Height = 32, Padding = new Thickness(4), CornerRadius = new CornerRadius(16), Margin = new Thickness(4, 2, 0, 2),
            Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(110, 127, 127, 127)),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Content = glyph,
        };
        void Tip(Control c, string t) => ToolTip.SetTip(c, t);

        var langCode = Settings.Current.Language;
        var shown = langCode == "auto" ? L.Language : langCode;
        var langMenu = new MenuItem { Header = L.T("Język"), Icon = new PakerGlyph("flag:" + shown, 18) };
        var codes = new List<(string Code, string Name)> { ("auto", L.T("Język systemu")) };
        codes.AddRange(L.Languages);
        foreach (var (code, name) in codes)
        {
            var c = code;
            var mi = new MenuItem { Header = name, Icon = new PakerGlyph(c == "auto" ? "auto" : "flag:" + c, 18), ToggleType = MenuItemToggleType.None };
            if (Settings.Current.Language == c) mi.FontWeight = FontWeight.Bold;
            mi.Click += async (_, _) =>
            {
                if (Settings.Current.Language == c) return;
                Settings.Current.Language = c; Settings.Save();
                if (await Ui.YesNo(this, L.T("Język zostanie zmieniony po ponownym uruchomieniu Pakera. Uruchomić ponownie teraz?")))
                    App.Restart(_archive?.FilePath);
            };
            langMenu.Items.Add(mi);
        }

        var gearBtn = Round(new PakerGlyph("gear", 22), L.T("Ustawienia"));
        Tip(gearBtn, L.T("Ustawienia"));
        var gearMenu = new ContextMenu();
        var modes = new List<MenuItem>();
        foreach (var (key, name, glyph) in new[] { ("system", "System", "theme-auto"), ("light", "Jasny", "theme-light"), ("dark", "Ciemny", "theme-dark") })
        {
            var ti = new MenuItem { Header = L.T(name), Icon = new PakerGlyph(glyph, 18), Tag = key };
            ti.Click += (_, _) => { Settings.Current.Theme = key; Settings.Save(); App.ApplyTheme(); Mark(); };
            modes.Add(ti); gearMenu.Items.Add(ti);
        }
        void Mark() { foreach (var m in modes) m.FontWeight = (Settings.Current.Theme is "light" or "dark" ? Settings.Current.Theme : "system") == (string)m.Tag! ? FontWeight.Bold : FontWeight.Normal; }
        Mark(); gearMenu.Items.Add(langMenu); gearMenu.Items.Add(new Separator());
        var fm = new MenuItem { Header = L.T("Polecenia Pakera w menu menedżera plików"), ToggleType = MenuItemToggleType.CheckBox, IsChecked = Desktop.FileManagerMenuInstalled, IsVisible = Desktop.HasDesktopIntegration };
        fm.Click += async (_, _) =>
        {
            if (Desktop.FileManagerMenuInstalled) { Desktop.UninstallFileManagerMenu(); await Ui.Info(this, L.T("Polecenia Pakera zostały usunięte z menu menedżera plików.")); }
            else { Desktop.InstallFileManagerMenu(); await Ui.Info(this, L.T("Polecenia Pakera zostały dodane do menu pod prawym przyciskiem myszy (Nautilus: Skrypty → Paker, Dolphin i Nemo: Paker). Może być potrzebne ponowne uruchomienie menedżera plików.")); }
            fm.IsChecked = Desktop.FileManagerMenuInstalled;
        };
        gearMenu.Items.Add(fm);
        var upd = new MenuItem { Header = L.T("Sprawdź aktualizacje…") }; upd.Click += async (_, _) => await Updater.CheckInteractive(this);
        var site = new MenuItem { Header = L.T("Strona programu") }; site.Click += (_, _) => Desktop.OpenUrl("https://pakersoft.com/");
        var about = new MenuItem { Header = L.T("O programie") }; about.Click += async (_, _) => await ShowAbout();
        var how = new MenuItem { Header = L.T("Jak to działa") }; how.Click += (_, _) => Desktop.OpenUrl($"https://pakersoft.com/pomoc/?app=paker&lang={L.Language}");
        gearMenu.Items.Add(how); gearMenu.Items.Add(upd); gearMenu.Items.Add(site); gearMenu.Items.Add(about);
        gearBtn.Click += (_, _) => gearMenu.Open(gearBtn);

        return new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Children = { gearBtn } };
    }

    // ───────────────────────── menu ─────────────────────────

    private Menu BuildMenu()
    {
        MenuItem Item(string text, Func<Task> act, string? gesture = null, bool needArchive = false, bool needModify = false)
        {
            var mi = new MenuItem { Header = L.T(text) };
            if (gesture != null) mi.InputGesture = KeyGesture.Parse(gesture);
            mi.Click += async (_, _) => await act();
            if (needArchive) _needArchive.Add(mi);
            if (needModify) _needModify.Add(mi);
            return mi;
        }
        static string Clean(string s) => s.Replace("&", "");

        var file = new MenuItem { Header = "_" + Clean(L.T("&Plik")) };
        file.Items.Add(Item("Otwórz archiwum…", OpenDialog, "Ctrl+O"));
        file.Items.Add(Item("Spakuj pliki…", PackFilesDialog));
        file.Items.Add(Item("Spakuj folder…", PackFolderDialog));
        file.Items.Add(Item("Zamknij archiwum", () => { CloseArchive(); return Task.CompletedTask; }, needArchive: true));
        file.Items.Add(new Separator());
        file.Items.Add(Item("Wyjście", () => { Close(); return Task.CompletedTask; }, "Ctrl+Q"));

        var cmd = new MenuItem { Header = "_" + Clean(L.T("P&olecenia")) };
        cmd.Items.Add(Item("Wypakuj do…", ExtractTo, needArchive: true));
        cmd.Items.Add(Item("Wypakuj obok archiwum", ExtractNextTo, needArchive: true));
        cmd.Items.Add(Item("Wypakuj zaznaczone do…", ExtractSelectedTo, needArchive: true));
        cmd.Items.Add(Item("Testuj archiwum", TestArchive, needArchive: true));
        cmd.Items.Add(Item("Napraw uszkodzony plik…", RepairDialog));
        cmd.Items.Add(new Separator());
        cmd.Items.Add(Item("Dodaj pliki do archiwum…", AddFilesDialog, needModify: true));
        cmd.Items.Add(Item("Usuń zaznaczone z archiwum", DeleteSelected, "Delete", needModify: true));
        cmd.Items.Add(new Separator());
        cmd.Items.Add(Item("Właściwości archiwum", ShowInfo, needArchive: true));

        var tools = new MenuItem { Header = "_" + Clean(L.T("&Narzędzia")) };
        var lang = new MenuItem { Header = L.T("Język") };
        var codes = new List<(string, string)> { ("auto", L.T("Język systemu")) };
        codes.AddRange(L.Languages);
        foreach (var (code, name) in codes)
        {
            var mi = new MenuItem { Header = name, ToggleType = MenuItemToggleType.Radio, IsChecked = Settings.Current.Language == code, GroupName = "lang" };
            mi.Click += async (_, _) =>
            {
                if (Settings.Current.Language == code) return;
                Settings.Current.Language = code; Settings.Save();
                if (await Ui.YesNo(this, L.T("Język zostanie zmieniony po ponownym uruchomieniu Pakera. Uruchomić ponownie teraz?")))
                    App.Restart(_archive?.FilePath);
            };
            lang.Items.Add(mi);
        }
        var look = new MenuItem { Header = L.T("Wygląd") };
        foreach (var (key, name) in new[] { ("light", "Jasny"), ("dark", "Ciemny"), ("system", "System") })
        {
            var mi = new MenuItem { Header = L.T(name), ToggleType = MenuItemToggleType.Radio, IsChecked = Settings.Current.Theme == key, GroupName = "theme" };
            mi.Click += (_, _) => { Settings.Current.Theme = key; Settings.Save(); App.ApplyTheme(); };
            look.Items.Add(mi);
        }
        var fm = new MenuItem { Header = L.T("Polecenia Pakera w menu menedżera plików"), ToggleType = MenuItemToggleType.CheckBox, IsChecked = Desktop.FileManagerMenuInstalled, IsVisible = Desktop.HasDesktopIntegration };
        fm.Click += async (_, _) =>
        {
            if (Desktop.FileManagerMenuInstalled)
            {
                Desktop.UninstallFileManagerMenu();
                await Ui.Info(this, L.T("Polecenia Pakera zostały usunięte z menu menedżera plików."));
            }
            else
            {
                Desktop.InstallFileManagerMenu();
                await Ui.Info(this, L.T("Polecenia Pakera zostały dodane do menu pod prawym przyciskiem myszy (Nautilus: Skrypty → Paker, Dolphin i Nemo: Paker). Może być potrzebne ponowne uruchomienie menedżera plików."));
            }
            fm.IsChecked = Desktop.FileManagerMenuInstalled;
        };
        tools.Items.Add(fm);
        var setDefault = Item("Ustaw Pakera jako domyślny (ZIP, RAR, 7z)…", async () =>
        {
            if (Desktop.IsMac)
            {
                await Ui.Info(this, L.T("W Finderze zaznacz archiwum, wybierz Plik → Pokaż informacje, w sekcji „Otwórz za pomocą” wybierz Paker i kliknij „Zmień wszystkie…”."));
                return;
            }
            if (Desktop.SetAsDefault()) await Ui.Info(this, L.F("Paker jest teraz programem domyślnym dla: {0}.", "ZIP, RAR, 7z, TAR, GZ, BZ2, XZ, ZST"));
            else await Ui.Error(this, L.T("Nie udało się ustawić programu domyślnego. Ustaw Pakera ręcznie: prawy przycisk na archiwum → Właściwości → Otwórz za pomocą."));
        });
        tools.Items.Add(setDefault);

        var help = new MenuItem { Header = "_" + Clean(L.T("Pomo&c")) };
        help.Items.Add(Item("Sprawdź aktualizacje…", () => Updater.CheckInteractive(this)));
        help.Items.Add(Item("Jak to działa", () => { Desktop.OpenUrl($"https://pakersoft.com/pomoc/?app=paker&lang={L.Language}"); return Task.CompletedTask; }));
        help.Items.Add(Item("Strona programu", () => { Desktop.OpenUrl("https://pakersoft.com/"); return Task.CompletedTask; }));
        help.Items.Add(Item("Przekaż opinię / sugestię…", () => { Desktop.OpenUrl($"https://pakersoft.com/feedback/index.html#app=paker&platform=Linux&version={Updater.Current}&lang={L.Language}"); return Task.CompletedTask; }));
        help.Items.Add(new Separator());
        help.Items.Add(Item("O programie", ShowAbout));

        return new Menu { Items = { file, cmd, tools, help } };
    }

    private ContextMenu BuildContextMenu()
    {
        MenuItem I(string t, Func<Task> a, bool modify = false)
        {
            var m = new MenuItem { Header = L.T(t) };
            m.Click += async (_, _) => await a();
            if (modify) _needModify.Add(m);
            return m;
        }
        return new ContextMenu
        {
            Items =
            {
                I("Otwórz w domyślnym programie", OpenSelected),
                I("Wypakuj zaznaczone do…", ExtractSelectedTo),
                new Separator(),
                I("Usuń z archiwum", DeleteSelected, true),
                new Separator(),
                I("Zaznacz wszystko", () => { _grid.SelectAll(); return Task.CompletedTask; }),
            }
        };
    }

    // ───────────────────────── otwieranie / lista ─────────────────────────

    private string? Password => _archive != null && Operations.Passwords.TryGetValue(_archive.FilePath, out var p) ? p : null;

    public async Task OpenArchive(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) { await Ui.Error(this, L.F("Nie można otworzyć pliku:\n{0}", path)); return; }
        Operations.Passwords.TryGetValue(path, out var password);
        bool wrong = false;
        while (true)
        {
            try
            {
                Cursor = new Cursor(StandardCursorType.Wait);
                var pass = password;
                var c = await Task.Run(() => ArchiveService.List(path, pass));
                if (c.IsEncrypted && c.Items.All(i => i.IsEncrypted || i.IsDirectory) && string.IsNullOrEmpty(password) && c.StreamOnly)
                    throw new PasswordRequiredException();
                _archive = c;
                if (password != null) Operations.Passwords[path] = password;
                _folder = "";
                Settings.Current.LastFolder = Path.GetDirectoryName(path);
                Settings.Save();
                Refresh();
                return;
            }
            catch (PakerException ex) when (ex.NeedsPassword)
            {
                wrong = !string.IsNullOrEmpty(password);
                password = await Ui.AskPassword(this, Path.GetFileName(path), wrong);
                if (password == null) return;
            }
            catch (Exception ex)
            {
                // uszkodzony ZIP albo dokument: zamiast samego błędu od razu propozycja naprawy
                if (!await Task.Run(() => ArchiveRepair.LooksDamaged(path))) await Ui.Error(this, L.F("Nie można otworzyć pliku:\n{0}", path) + "\n\n" + ex.Message);
                else if (await Ui.YesNo(this, L.T("Ten plik jest uszkodzony. Spróbować go naprawić?\n\nPaker zapisze nowy plik obok, a oryginału nie zmieni."))
                    && await Operations.Repair(this, path) is { } repaired) await OpenArchive(repaired);
                return;
            }
            finally { Cursor = Cursor.Default; }
        }
    }

    private void CloseArchive() { _archive = null; _folder = ""; Refresh(); }

    private async Task Reload()
    {
        if (_archive == null) return;
        var folder = _folder;
        await OpenArchive(_archive.FilePath);
        if (_archive != null && _archive.Items.Any(i => i.IsDirectory && i.Path == folder)) { _folder = folder; Refresh(); }
    }

    private void Refresh()
    {
        if (_archive == null)
        {
            _grid.ItemsSource = null;
            _path.Text = "";
            Title = "Paker";
            UpdateUi();
            return;
        }
        var prefix = _folder.Length == 0 ? "" : _folder + "/";
        var rows = new List<Row>();
        foreach (var i in _archive.Items)
        {
            if (!i.Path.StartsWith(prefix, StringComparison.Ordinal) || i.Path.Length == prefix.Length) continue;
            var rest = i.Path[prefix.Length..];
            if (rest.Contains('/')) continue;
            long size = i.Size, packed = i.PackedSize;
            if (i.IsDirectory)
            {
                var inner = _archive.Items.Where(x => !x.IsDirectory && x.Path.StartsWith(i.Path + "/", StringComparison.Ordinal)).ToList();
                size = inner.Sum(x => x.Size); packed = 0;
            }
            rows.Add(new Row
            {
                Name = rest, Path = i.Path, IsDir = i.IsDirectory, Size = size, Packed = packed, Modified = i.Modified,
                Method = i.Method, Crc = i.Crc, Encrypted = i.IsEncrypted,
            });
        }
        _grid.ItemsSource = rows.OrderBy(r => r.SortName, StringComparer.CurrentCultureIgnoreCase).ToList();
        var name = Path.GetFileName(_archive.FilePath);
        _path.Text = _folder.Length == 0 ? name : name + "/" + _folder;
        Title = name + " – Paker";
        int dirs = rows.Count(r => r.IsDir), files = rows.Count - dirs;
        var totalFiles = _archive.Items.Count(i => !i.IsDirectory);
        var ratio = _archive.TotalSize > 0 && _archive.TotalPacked > 0 ? $" ({L.T("spakowane do")} {Ui.Size(_archive.TotalPacked)}, {_archive.TotalPacked * 100 / _archive.TotalSize}%)" : "";
        _status.Text = L.F("Tutaj: {0} folderów, {1} plików   |   Razem w archiwum: {2} plików, {3}", dirs, files, totalFiles, Ui.Size(_archive.TotalSize)) + ratio;
        _formatLabel.Text = _archive.FormatName + (_archive.IsEncrypted ? " 🔒" : "");
        UpdateUi();
    }

    private void UpdateUi()
    {
        bool has = _archive != null;
        _empty.IsVisible = !has;
        _grid.IsVisible = has;
        foreach (var c in _needArchive) c.IsEnabled = has;
        foreach (var c in _needModify) c.IsEnabled = has && _archive!.CanModify;
        if (!has) { _status.Text = ""; _formatLabel.Text = ""; }
    }

    private void GoUp()
    {
        if (_archive == null || _folder.Length == 0) return;
        var i = _folder.LastIndexOf('/');
        _folder = i < 0 ? "" : _folder[..i];
        Refresh();
    }

    private List<Row> Selected => _grid.SelectedItems?.Cast<Row>().ToList() ?? new();

    private async Task OpenSelected()
    {
        var sel = Selected;
        if (_archive == null || sel.Count == 0) return;
        if (sel.Count == 1 && sel[0].IsDir) { _folder = sel[0].Path; Refresh(); return; }
        var files = sel.Where(r => !r.IsDir).Select(r => r.Path).ToList();
        if (files.Count == 0) return;
        List<string> outFiles = new();
        var arc = _archive.FilePath;
        var folder = _folder;
        if (!await Operations.Run(this, L.T("Wypakowywanie"), arc, string.Join(", ", files.Select(Path.GetFileName)), (pass, prog, ct, _) =>
            outFiles = ArchiveService.ExtractToTemp(arc, pass, files, folder.Length > 0 ? folder : null, prog, ct))) return;
        foreach (var f in outFiles.Take(10))
        {
            if (ArchiveService.LooksLikeArchive(f) && await Ui.YesNo(this, L.F("„{0}” to archiwum. Otworzyć je w Pakerze?", Path.GetFileName(f))))
                await OpenArchive(f);
            else Desktop.Open(f);
        }
    }

    // ───────────────────────── polecenia ─────────────────────────

    private async Task OpenDialog()
    {
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("Otwórz archiwum"), AllowMultiple = false,
            SuggestedStartLocation = Settings.Current.LastFolder is { } lf && Directory.Exists(lf) ? await StorageProvider.TryGetFolderFromPathAsync(lf) : null,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(L.T("Archiwa")) { Patterns = new[] { "*.zip", "*.zipx", "*.rar", "*.7z", "*.tar", "*.gz", "*.tgz", "*.bz2", "*.tbz2", "*.xz", "*.txz", "*.zst", "*.lz", "*.arj", "*.001", "*.jar", "*.apk", "*.cbz", "*.cbr", "*.epub" } },
                new FilePickerFileType(L.T("Wszystkie pliki")) { Patterns = new[] { "*" } },
            },
        });
        if (r.Count > 0 && r[0].TryGetLocalPath() is { } p) await OpenArchive(p);
    }

    private async Task<string?> PickFolder(string title)
    {
        var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            SuggestedStartLocation = _archive != null ? await StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(_archive.FilePath)!) : null,
        });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }

    private Task ExtractTo() => Extract(null, all: true);
    private Task ExtractSelectedTo() => Extract(null, all: Selected.Count == 0);

    private async Task ExtractNextTo()
    {
        if (_archive == null) return;
        var dest = await Operations.ExtractHere(this, _archive.FilePath, false);
        if (dest != null) await Finished(L.T("Wypakowano archiwum."), dest);
    }

    private async Task Extract(string? dest, bool all)
    {
        if (_archive == null) return;
        dest ??= await PickFolder(L.T("Wybierz folder docelowy"));
        if (dest == null) return;
        var arc = _archive.FilePath;
        var sel = all ? null : Selected.Select(r => r.Path).ToList();
        var strip = all || _folder.Length == 0 ? null : _folder;
        int count = 0;
        if (!await Operations.Run(this, L.T("Wypakowywanie"), arc, Path.GetFileName(arc), (pass, prog, ct, pw) =>
            count = ArchiveService.Extract(arc, dest, new ExtractOptions { Password = pass, OnlyPaths = sel, StripPrefix = strip, OnConflict = Operations.ConflictAsker(() => pw) }, prog, ct))) return;
        await Finished(L.F("Wypakowano {0} plików do: {1}", count, dest), dest);
    }

    private async Task Finished(string message, string folder)
    {
        if (Settings.Current.OpenFolderAfterExtract) Desktop.Open(folder);
        _status.Text = message;
        await Task.CompletedTask;
    }

    private async Task TestArchive()
    {
        if (_archive == null) return;
        var arc = _archive.FilePath;
        (int ok, List<string> errors) res = (0, new());
        if (!await Operations.Run(this, L.T("Testowanie archiwum"), arc, Path.GetFileName(arc), (pass, prog, ct, _) =>
            res = ArchiveService.Test(arc, pass, prog, ct))) return;
        if (res.errors.Count == 0)
            await Ui.Info(this, L.F("Archiwum jest poprawne.\nSprawdzono plików: {0}. Nie wykryto błędów.", res.ok));
        else
        {
            await Ui.Error(this, L.F("Wykryto błędy ({0}), poprawnych plików: {1}.\n\n", res.errors.Count, res.ok) + string.Join("\n", res.errors.Take(20)) +
                                 (res.errors.Count > 20 ? L.F("\n… i {0} więcej", res.errors.Count - 20) : ""));
            if (ArchiveRepair.CanRepair(arc) && await Ui.YesNo(this, L.T("Zapisać obok nowy plik z tym, co jest nieuszkodzone?\n\nOryginał się nie zmieni."))
                && await Operations.Repair(this, arc) is { } repaired) await OpenArchive(repaired);
        }
    }

    private async Task RepairDialog()
    {
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("Wybierz uszkodzony plik"), AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(L.T("ZIP i dokumenty")) { Patterns = ArchiveRepair.Extensions.Select(e => "*" + e).ToArray() },
                new FilePickerFileType(L.T("Wszystkie pliki")) { Patterns = new[] { "*" } },
            },
        });
        if (r.Count > 0 && r[0].TryGetLocalPath() is { } p && await Operations.Repair(this, p) is { } repaired) await OpenArchive(repaired);
    }

    private async Task AddFilesDialog()
    {
        if (_archive?.CanModify != true) return;
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = L.T("Dodaj pliki do archiwum"), AllowMultiple = true });
        var files = r.Select(f => f.TryGetLocalPath()).Where(p => p != null).Cast<string>().ToList();
        if (files.Count > 0) await AddToArchive(files);
    }

    private async Task AddToArchive(IReadOnlyList<string> files)
    {
        if (_archive?.CanModify != true) return;
        var arc = _archive.FilePath;
        var folder = _folder;
        var where = folder.Length > 0 ? L.F("do folderu „{0}”", folder) : L.T("do archiwum");
        if (!await Ui.YesNo(this, L.F("Dodać {0} element(y) {1}?\n\nIstniejące pliki o tych samych nazwach zostaną zastąpione.", files.Count, where))) return;
        if (!await Operations.Run(this, L.T("Dodawanie do archiwum"), arc, Path.GetFileName(arc), (pass, prog, ct, _) =>
            ArchiveService.Modify(arc, pass, Array.Empty<string>(), files, folder, Settings.Current.LastLevel, prog, ct))) return;
        await Reload();
        _status.Text = L.T("Dodano pliki do archiwum.");
    }

    private async Task DeleteSelected()
    {
        if (_archive?.CanModify != true) return;
        var sel = Selected;
        if (sel.Count == 0) return;
        var q = sel.Count == 1 ? L.F("Usunąć „{0}” z archiwum?", sel[0].Name) : L.F("Usunąć {0} elementów z archiwum?", sel.Count);
        if (!await Ui.YesNo(this, q)) return;
        var arc = _archive.FilePath;
        var paths = sel.Select(r => r.Path).ToList();
        if (!await Operations.Run(this, L.T("Usuwanie z archiwum"), arc, Path.GetFileName(arc), (pass, prog, ct, _) =>
            ArchiveService.Modify(arc, pass, paths, Array.Empty<string>(), "", Settings.Current.LastLevel, prog, ct))) return;
        await Reload();
    }

    private async Task ShowInfo()
    {
        if (_archive == null) return;
        var a = _archive;
        var fi = new FileInfo(a.FilePath);
        int files = a.Items.Count(i => !i.IsDirectory), dirs = a.Items.Count(i => i.IsDirectory);
        var ratio = a.TotalSize > 0 && a.TotalPacked > 0 ? a.TotalPacked * 100.0 / a.TotalSize : 0;
        var text = L.F("Plik: {0}\n", a.FilePath) + L.F("Format: {0}\n", a.FormatName) + L.F("Rozmiar pliku: {0}\n", Ui.Size(fi.Length))
                 + L.F("Rozmiar po rozpakowaniu: {0}\n", Ui.Size(a.TotalSize)) + L.F("Plików: {0}, folderów: {1}\n", files, dirs)
                 + (ratio > 0 ? L.F("Stopień kompresji: {0:0.0}%\n", ratio) : "")
                 + L.F("Szyfrowanie: {0}\n", a.IsEncrypted ? L.T("tak") : L.T("nie"))
                 + L.F("Archiwum ciągłe (solid): {0}\n", a.IsSolid ? L.T("tak") : L.T("nie"))
                 + L.F("Modyfikacja (dodawanie/usuwanie): {0}", a.CanModify ? L.T("możliwa") : L.T("niedostępna dla tego formatu"));
        await Ui.Message(this, text, L.T("Właściwości archiwum"));
    }

    private async Task PackFilesDialog()
    {
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = L.T("Wybierz pliki do spakowania"), AllowMultiple = true });
        var files = r.Select(f => f.TryGetLocalPath()).Where(p => p != null).Cast<string>().ToList();
        if (files.Count > 0) await Pack(files);
    }

    private async Task PackFolderDialog()
    {
        var d = await PickFolder(L.T("Wybierz folder do spakowania"));
        if (d != null) await Pack(new[] { d });
    }

    /// <summary>Okno „Dodaj do archiwum” i pakowanie.</summary>
    public async Task Pack(IReadOnlyList<string> sources)
    {
        var dlg = new CreateArchiveDialog(sources);
        await dlg.ShowDialog(this);
        if (dlg.DestPath is not { } dest) return;
        if (!await Operations.Run(this, L.T("Pakowanie"), dest, Path.GetFileName(dest), (_, prog, ct, _) =>
            ArchiveService.Create(dest, sources, dlg.Options, prog, ct))) return;
        if (dlg.RevealAfter) Desktop.Reveal(dest);
        if (await Ui.YesNo(this, L.F("Utworzono archiwum:\n{0}\n\nOtworzyć je teraz w Pakerze?", dest))) await OpenArchive(dest);
    }

    private async Task HandleDrop(List<string> paths)
    {
        if (paths.Count == 1 && File.Exists(paths[0]) && ArchiveService.LooksLikeArchive(paths[0]))
        {
            if (_archive?.CanModify == true)
            {
                var a = await Ui.Message(this, L.T("Otworzyć upuszczone archiwum?\n\n(„Nie” – dodaj je jako plik do bieżącego archiwum)"), "Paker",
                    (L.T("Tak"), Ui.Answer.Yes), (L.T("Nie"), Ui.Answer.No), (L.T("Anuluj"), Ui.Answer.Cancel));
                if (a == Ui.Answer.Yes) await OpenArchive(paths[0]);
                else if (a == Ui.Answer.No) await AddToArchive(paths);
                return;
            }
            await OpenArchive(paths[0]);
            return;
        }
        if (_archive?.CanModify == true) await AddToArchive(paths);
        else await Pack(paths);
    }

    private async Task ShowAbout()
    {
        var v = typeof(MainWindow).Assembly.GetName().Version;
        await Ui.Message(this,
            $"Paker {v?.Major}.{v?.Minor}.{v?.Build}\n\n" + L.T("Darmowy archiwizator dla Linuksa – licencja GPL v3.\n")
            + L.T("Rozpakowuje: ZIP, ZIPX, RAR 1.5–5 (również wieloczęściowe i z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, Z, ARJ.\n")
            + L.T("Tworzy: ZIP (opcjonalnie z hasłem AES-256), 7z (LZMA2), TAR, TAR.GZ, TAR.BZ2, GZ.\n\n")
            + L.T("Wykorzystuje bibliotekę SharpCompress (licencja MIT).\n") + "Avalonia UI (MIT).\n\n"
            + $"https://github.com/{Updater.Repo}",
            L.T("O programie"));
    }
}
