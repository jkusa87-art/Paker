using System.Text;
using Paker.Core;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Paker;

/// <summary>Ustawienia integracji zapisywane w HKCU\Software\Paker\Settings.</summary>
internal sealed class IntegrationSettings
{
    public bool ContextMenu { get; set; } = true;
    /// <summary>true = pozycje bezpośrednio w menu (jak WinRAR), false = w podmenu „Paker”.</summary>
    public bool FlatMenu { get; set; } = true;
    public bool Associate { get; set; } = true;
    /// <summary>Windows 11: klasyczne (pełne) menu kontekstowe – bez „Pokaż więcej opcji”.</summary>
    public bool Win11ClassicMenu { get; set; }
    public HashSet<string> Extensions { get; set; } = new(ShellIntegration.Formats.Select(f => f.Ext), StringComparer.OrdinalIgnoreCase);

    private const string Key = @"Software\Paker\Settings";

    private static bool Flag(RegistryKey k, string name, bool def) => k.GetValue(name) is int v ? v != 0 : def;

    public static IntegrationSettings Load()
    {
        var s = new IntegrationSettings { Win11ClassicMenu = ShellIntegration.IsWin11ClassicMenuOn };
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        if (k == null) return s;
        s.ContextMenu = Flag(k, "ContextMenu", true);
        s.FlatMenu = Flag(k, "FlatMenu", true);
        s.Associate = Flag(k, "Associate", true);
        if (k.GetValue("Extensions") is string ex)
            s.Extensions = new HashSet<string>(ex.Split(';', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        return s;
    }

    public void Save()
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        k.SetValue("ContextMenu", ContextMenu ? 1 : 0, RegistryValueKind.DWord);
        k.SetValue("FlatMenu", FlatMenu ? 1 : 0, RegistryValueKind.DWord);
        k.SetValue("Associate", Associate ? 1 : 0, RegistryValueKind.DWord);
        k.SetValue("Extensions", string.Join(";", Extensions));
    }
}

/// <summary>
/// Integracja z Eksploratorem Windows – wyłącznie w HKEY_CURRENT_USER (bez uprawnień administratora):
/// menu pod prawym przyciskiem myszy, skojarzenia plików z ikonami, wpis w „Aplikacje domyślne”.
/// </summary>
internal static class ShellIntegration
{
    public sealed record FormatInfo(string Ext, string ProgId, string Icon, string Name);

    /// <summary>Obsługiwane rozszerzenia: ProgID, ikona pliku, opis typu.</summary>
    public static readonly FormatInfo[] Formats =
    {
        new(".zip", "Paker.zip", "file-zip.ico", L.T("Archiwum ZIP")),
        new(".rar", "Paker.rar", "file-rar.ico", L.T("Archiwum RAR")),
        new(".7z", "Paker.7z", "file-7z.ico", L.T("Archiwum 7z")),
        new(".tar", "Paker.tar", "file-tar.ico", L.T("Archiwum TAR")),
        new(".tgz", "Paker.tar", "file-tar.ico", L.T("Archiwum TAR")),
        new(".tbz2", "Paker.tar", "file-tar.ico", L.T("Archiwum TAR")),
        new(".txz", "Paker.tar", "file-tar.ico", L.T("Archiwum TAR")),
        new(".gz", "Paker.gz", "file-gz.ico", L.T("Archiwum GZ")),
        new(".bz2", "Paker.gz", "file-gz.ico", L.T("Archiwum BZ2")),
        new(".xz", "Paker.gz", "file-gz.ico", L.T("Archiwum XZ")),
        new(".zst", "Paker.gz", "file-gz.ico", L.T("Archiwum Zstandard")),
        new(".lz", "Paker.gz", "file-gz.ico", L.T("Archiwum LZ")),
        new(".zipx", "Paker.zip", "file-zip.ico", L.T("Archiwum ZIPX")),
        new(".arj", "Paker.arc", "file-arc.ico", L.T("Archiwum ARJ")),
        new(".001", "Paker.arc", "file-arc.ico", L.T("Część archiwum")),
        new(".cbz", "Paker.zip", "file-zip.ico", L.T("Komiks (ZIP)")),
        new(".cbr", "Paker.rar", "file-rar.ico", L.T("Komiks (RAR)")),
    };

    private const string Win11ClassicKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Paker";

    public static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;
    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Paker");
    public static string IconDir => Path.Combine(DataDir, "icons");

    public static bool IsInstalled => Registry.CurrentUser.OpenSubKey(UninstallKey) != null;
    public static string? Uninstaller => Registry.CurrentUser.OpenSubKey(UninstallKey)?.GetValue("UninstallString") as string;
    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;
    public static bool IsWin11ClassicMenuOn => Registry.CurrentUser.OpenSubKey(Win11ClassicKey + @"\InprocServer32") != null;

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
    private static void NotifyShell() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    private static string Cmd(string exe, string args) => $"\"{exe}\" {args}";

    /// <summary>Zapisuje ikony typów plików (osadzone w programie) do %LOCALAPPDATA%\Paker\icons.</summary>
    private static void ExtractIcons()
    {
        Directory.CreateDirectory(IconDir);
        var asm = typeof(ShellIntegration).Assembly;
        foreach (var name in Formats.Select(f => f.Icon).Distinct())
        {
            using var s = asm.GetManifestResourceStream("icons/" + name);
            if (s == null) continue;
            try { using var f = File.Create(Path.Combine(IconDir, name)); s.CopyTo(f); }
            catch { /* plik w użyciu – zostaw istniejący */ }
        }
    }

    // ───────────────────────── rejestracja ─────────────────────────

    public static void Apply(IntegrationSettings s, string? exe = null)
    {
        exe ??= ExePath;
        s.Save();
        ExtractIcons();
        using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes");

        // Typy plików (ProgID) – każdy format z własną ikoną
        foreach (var g in Formats.GroupBy(f => f.ProgId))
        {
            var f = g.First();
            using var p = classes.CreateSubKey(f.ProgId);
            p.SetValue("", f.Name);
            p.SetValue("FriendlyTypeName", f.Name);
            using (var ic = p.CreateSubKey("DefaultIcon")) ic.SetValue("", Path.Combine(IconDir, f.Icon));
            using (var sh = p.CreateSubKey("shell")) sh.SetValue("", "open");
            using (var o = p.CreateSubKey(@"shell\open")) { o.SetValue("", L.T("Otwórz w Pakerze")); o.SetValue("Icon", $"\"{exe}\",0"); }
            using (var c = p.CreateSubKey(@"shell\open\command")) c.SetValue("", Cmd(exe, "\"%1\""));
        }
        classes.DeleteSubKeyTree("Paker.Archive", false); // ProgID z wersji 1.0

        // Aplikacja w „Otwórz za pomocą” i w Ustawieniach → Aplikacje domyślne
        using (var app = classes.CreateSubKey(@"Applications\Paker.exe"))
        {
            app.SetValue("FriendlyAppName", "Paker");
            using (var c = app.CreateSubKey(@"shell\open\command")) c.SetValue("", Cmd(exe, "\"%1\""));
            using var st = app.CreateSubKey("SupportedTypes");
            foreach (var f in Formats) st.SetValue(f.Ext, "");
        }
        using (var cap = Registry.CurrentUser.CreateSubKey(@"Software\Paker\Capabilities"))
        {
            cap.SetValue("ApplicationName", "Paker");
            cap.SetValue("ApplicationDescription", L.T("Darmowy archiwizator ZIP, 7z, RAR, TAR"));
            cap.SetValue("ApplicationIcon", $"\"{exe}\",0");
            using var fa = cap.CreateSubKey("FileAssociations");
            foreach (var f in Formats) fa.SetValue(f.Ext, f.ProgId);
        }
        using (var ra = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            ra.SetValue("Paker", @"Software\Paker\Capabilities");

        // Skojarzenia (poprzedni program zapamiętujemy, żeby przywrócić go przy odinstalowaniu)
        using (var backup = Registry.CurrentUser.CreateSubKey(@"Software\Paker\Backup"))
        {
            foreach (var f in Formats)
            {
                using var ek = classes.CreateSubKey(f.Ext);
                using var owp = ek.CreateSubKey("OpenWithProgids");
                owp.DeleteValue("Paker.Archive", false);
                owp.SetValue(f.ProgId, Array.Empty<byte>(), RegistryValueKind.None);
                var current = ek.GetValue("") as string;
                bool want = s.Associate && s.Extensions.Contains(f.Ext);
                if (want && current != f.ProgId)
                {
                    if (!string.IsNullOrEmpty(current) && !current.StartsWith("Paker.")) backup.SetValue(f.Ext, current);
                    ek.SetValue("", f.ProgId);
                }
                // Jak Bandizip/7-Zip: wcześniejszy ręczny wybór użytkownika („UserChoice”) ma pierwszeństwo przed
                // ustawieniem programu, więc go usuwamy – Windows wróci wtedy do domyślnego programu typu pliku, czyli Pakera.
                // Robimy to tylko, gdy użytkownik sam zaznaczył „Otwieraj archiwa w Pakerze”.
                if (want) ClearUserChoice(f.Ext, f.ProgId);
                else if (!want && current != null && current.StartsWith("Paker."))
                    RestoreDefault(ek, backup, f.Ext);
            }
        }

        // Menu pod prawym przyciskiem myszy
        DeleteMenus(classes);
        if (s.ContextMenu) AddMenus(classes, exe, s.FlatMenu);

        // Windows 11 – pełne menu od razu
        SetWin11ClassicMenu(s.Win11ClassicMenu);

        NotifyShell();
    }

    /// <summary>Usuwa zapamiętany wybór „Zawsze otwieraj za pomocą…” dla rozszerzenia, jeśli wskazuje inny program.</summary>
    private static void ClearUserChoice(string ext, string progId)
    {
        try
        {
            using var fe = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext, true);
            if (fe == null) return;
            foreach (var name in new[] { "UserChoice", "UserChoiceLatest" })
            {
                using (var uc = fe.OpenSubKey(name))
                {
                    if (uc == null) continue;
                    var cur = uc.GetValue("ProgId") as string;
                    if (string.Equals(cur, progId, StringComparison.OrdinalIgnoreCase)) continue;
                }
                try { fe.DeleteSubKeyTree(name, false); } catch { /* chronione przez Windows – zostaje wybór w Ustawieniach */ }
            }
        }
        catch { }
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(int flags, int str, string pszAssoc, string? pszExtra, StringBuilder? pszOut, ref uint pcchOut);

    /// <summary>Czy dane rozszerzenie otwiera się teraz w Pakerze (tak, jak widzi to Eksplorator).</summary>
    public static bool IsDefaultFor(string ext)
    {
        try
        {
            uint len = 1024;
            var sb = new StringBuilder((int)len);
            const int ASSOCSTR_EXECUTABLE = 2;
            if (AssocQueryString(0, ASSOCSTR_EXECUTABLE, ext, "open", sb, ref len) != 0) return false;
            return string.Equals(Path.GetFullPath(sb.ToString()), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static void RestoreDefault(RegistryKey ek, RegistryKey backup, string ext)
    {
        if (backup.GetValue(ext) is string prev) { ek.SetValue("", prev); backup.DeleteValue(ext, false); }
        else ek.DeleteValue("", false);
    }

    private sealed record Verb(string Id, string Text, string Args);

    private static readonly Verb[] FileVerbs =
    {
        new("add", L.T("Dodaj do archiwum…"), "/add"),
        new("zip", L.T("Spakuj do ZIP"), "/zip"),
        new("7z", L.T("Spakuj do 7z"), "/7z"),
    };

    private static readonly Verb[] ArchiveVerbs =
    {
        new("open", L.T("Otwórz w Pakerze"), ""),
        new("xto", L.T("Wypakuj pliki…"), "/extract-to"),
        new("xhere", L.T("Wypakuj tutaj"), "/extract-here"),
        new("xfolder", L.T("Wypakuj do osobnego folderu"), "/extract-folder"),
        new("test", L.T("Testuj archiwum"), "/test"),
    };

    private static IEnumerable<string> MenuRoots() =>
        new[] { @"*\shell", @"Directory\shell" }.Concat(Formats.Select(f => $@"SystemFileAssociations\{f.Ext}\shell"));

    private static void AddMenus(RegistryKey classes, string exe, bool flat)
    {
        var icon = $"\"{exe}\",0";
        foreach (var root in new[] { @"*\shell", @"Directory\shell" })
            AddGroup(classes, root, "PakerPack", L.T("Paker – spakuj"), FileVerbs, exe, icon, flat);
        foreach (var f in Formats)
            AddGroup(classes, $@"SystemFileAssociations\{f.Ext}\shell", "PakerExtract", L.T("Paker – rozpakuj"), ArchiveVerbs, exe, icon, flat);
    }

    private static void AddGroup(RegistryKey classes, string root, string groupId, string groupText, Verb[] verbs, string exe, string icon, bool flat)
    {
        if (flat)
        {
            // Pozycje bezpośrednio w menu, jak w WinRAR (kolejność = alfabetyczna kolejność kluczy).
            for (int i = 0; i < verbs.Length; i++)
            {
                var v = verbs[i];
                using var k = classes.CreateSubKey($@"{root}\{groupId}{i}_{v.Id}");
                k.SetValue("MUIVerb", v.Text);
                k.SetValue("Icon", icon);
                k.SetValue("MultiSelectModel", "Player");
                if (i == 0) k.SetValue("SeparatorBefore", "");
                if (i == verbs.Length - 1) k.SetValue("SeparatorAfter", "");
                using var c = k.CreateSubKey("command");
                c.SetValue("", Cmd(exe, (v.Args + " \"%1\"").Trim()));
            }
        }
        else
        {
            using var m = classes.CreateSubKey($@"{root}\{groupId}");
            m.SetValue("MUIVerb", groupText);
            m.SetValue("Icon", icon);
            m.SetValue("SubCommands", "");
            for (int i = 0; i < verbs.Length; i++)
            {
                var v = verbs[i];
                using var k = m.CreateSubKey($@"shell\{i}_{v.Id}");
                k.SetValue("MUIVerb", v.Text);
                k.SetValue("MultiSelectModel", "Player");
                using var c = k.CreateSubKey("command");
                c.SetValue("", Cmd(exe, (v.Args + " \"%1\"").Trim()));
            }
        }
    }

    private static void DeleteMenus(RegistryKey classes)
    {
        foreach (var root in MenuRoots())
        {
            using var r = classes.OpenSubKey(root, true);
            if (r == null) continue;
            foreach (var name in r.GetSubKeyNames())
                if (name.StartsWith("PakerPack") || name.StartsWith("PakerExtract") || name is "Paker" or "PakerArchive")
                    r.DeleteSubKeyTree(name, false);
        }
    }

    private static void SetWin11ClassicMenu(bool on)
    {
        if (!IsWindows11) return;
        bool setByUs = Registry.CurrentUser.OpenSubKey(@"Software\Paker")?.GetValue("Win11ClassicSetByPaker") is int x && x == 1;
        if (on && !IsWin11ClassicMenuOn)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Win11ClassicKey + @"\InprocServer32")) k.SetValue("", "");
            using var p = Registry.CurrentUser.CreateSubKey(@"Software\Paker");
            p.SetValue("Win11ClassicSetByPaker", 1, RegistryValueKind.DWord);
        }
        else if (!on && IsWin11ClassicMenuOn && setByUs)
        {
            Registry.CurrentUser.DeleteSubKeyTree(Win11ClassicKey, false);
            using var p = Registry.CurrentUser.CreateSubKey(@"Software\Paker");
            p.DeleteValue("Win11ClassicSetByPaker", false);
        }
    }

    /// <summary>Usuwa całą integrację i przywraca poprzednie skojarzenia.</summary>
    public static void Unregister()
    {
        using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes");
        DeleteMenus(classes);
        using (var backup = Registry.CurrentUser.CreateSubKey(@"Software\Paker\Backup"))
        {
            foreach (var f in Formats)
            {
                using var ek = classes.OpenSubKey(f.Ext, true);
                if (ek == null) continue;
                using (var owp = ek.OpenSubKey("OpenWithProgids", true))
                {
                    owp?.DeleteValue(f.ProgId, false);
                    owp?.DeleteValue("Paker.Archive", false);
                }
                if (ek.GetValue("") is string cur && cur.StartsWith("Paker.")) RestoreDefault(ek, backup, f.Ext);
            }
        }
        foreach (var p in Formats.Select(f => f.ProgId).Distinct().Append("Paker.Archive"))
            classes.DeleteSubKeyTree(p, false);
        classes.DeleteSubKeyTree(@"Applications\Paker.exe", false);
        SetWin11ClassicMenu(false);
        using (var ra = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true)) ra?.DeleteValue("Paker", false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Paker", false);
        try { Directory.Delete(DataDir, true); } catch { }
        NotifyShell();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

    private static bool TaskbarExists() => FindWindow("Shell_TrayWnd", null) != IntPtr.Zero;

    private static bool WaitFor(Func<bool> cond, int ms)
    {
        var end = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < end) { if (cond()) return true; Thread.Sleep(200); }
        return cond();
    }

    /// <summary>
    /// Bezpieczny restart Eksploratora: łagodne zamknięcie (jak „Zakończ Eksploratora” z menu paska zadań),
    /// potem uruchomienie z pełnej ścieżki i sprawdzenie, czy pasek zadań wrócił – w razie potrzeby ponownie.
    /// </summary>
    public static void RestartExplorer()
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        try
        {
            var tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero) PostMessage(tray, 0x5B4, IntPtr.Zero, IntPtr.Zero); // łagodne wyjście powłoki
            if (!WaitFor(() => !TaskbarExists(), 6000))
                foreach (var p in System.Diagnostics.Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } }
            WaitFor(() => System.Diagnostics.Process.GetProcessesByName("explorer").Length == 0, 4000);
        }
        catch { }
        finally
        {
            // Windows czasem sam podnosi powłokę – dajemy mu chwilę, potem uruchamiamy sami (do 3 prób).
            for (int attempt = 0; attempt < 3 && !WaitFor(TaskbarExists, attempt == 0 ? 2000 : 8000); attempt++)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(explorer)! }); }
                catch { }
            }
        }
    }

    public static void OpenDefaultAppsSettings()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); }
        catch { }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OPENASINFO
    {
        public string pcszFile;
        public string? pcszClass;
        public int oaifInFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHOpenWithDialog(IntPtr hwndParent, ref OPENASINFO info);

    /// <summary>
    /// Windows 10/11 nie pozwala programom samodzielnie ustawić się jako domyślne – otwieramy Ustawienia
    /// z instrukcją dla użytkownika.
    /// </summary>
    public static void ChooseDefaultFor(IWin32Window? owner, IEnumerable<string> extensions)
    {
        // Najpierw tak, jak robią to inne archiwizatory: ustawiamy skojarzenia sami.
        var exts = extensions.ToList();
        var st = IntegrationSettings.Load();
        st.Associate = true;
        foreach (var e in exts) if (!st.Extensions.Contains(e)) st.Extensions.Add(e);
        Apply(st);
        var left = exts.Where(e => !IsDefaultFor(e)).ToList();
        if (left.Count == 0)
        {
            MessageBox.Show(owner, L.F("Paker jest teraz programem domyślnym dla: {0}.", string.Join(", ", exts)), Ui.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        // Gdy Windows nie pozwolił (np. zasady firmy) – instrukcja dla pozostałych rozszerzeń.
        extensions = left;
        var list = string.Join(", ", extensions);
        var msg = IsWindows11
            ? L.T("Windows pozwala zmienić program domyślny tylko w Ustawieniach.\n\nZa chwilę otworzą się Ustawienia → Aplikacje domyślne:\n") +
              L.T("1. W polu „Ustaw wartość domyślną dla typu pliku” wpisz .zip i kliknij strzałkę.\n") +
              L.F("2. Kliknij aktualny program i wybierz „Paker”.\n3. Powtórz dla: {0}.", list)
            : L.T("Windows pozwala zmienić program domyślny tylko w Ustawieniach.\n\nZa chwilę otworzą się Ustawienia → Aplikacje domyślne:\n") +
              L.T("1. Przewiń w dół i kliknij „Wybierz aplikacje domyślne według typu pliku”.\n") +
              L.F("2. Znajdź .zip, kliknij program obok i wybierz „Paker”.\n3. Powtórz dla: {0}.", list);
        if (MessageBox.Show(owner, msg, Ui.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        OpenDefaultAppsSettings();
    }

    /// <summary>Wywoływane przez instalator: Paker.exe /setup menu=1 flat=1 assoc=1 win11=1</summary>
    public static void ApplyFromArgs(IEnumerable<string> args)
    {
        var s = IntegrationSettings.Load();
        foreach (var a in args)
        {
            var kv = a.Split('=', 2);
            if (kv.Length != 2) continue;
            bool v = kv[1] == "1";
            switch (kv[0].ToLowerInvariant())
            {
                case "menu": s.ContextMenu = v; break;
                case "flat": s.FlatMenu = v; break;
                case "assoc": s.Associate = v; break;
                case "win11": s.Win11ClassicMenu = v; break;
            }
        }
        Apply(s);
    }
}

/// <summary>Okno „Ustawienia integracji z Windows”.</summary>
internal sealed class IntegrationForm : Form
{
    private readonly CheckBox _menu, _assoc, _classic;
    private readonly RadioButton _flat, _cascade;
    private readonly CheckedListBox _exts;

    public IntegrationForm()
    {
        Text = L.T("Ustawienia integracji z Windows – ") + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(580, 540);

        var s = IntegrationSettings.Load();
        int y = 14;
        if (!ShellIntegration.IsInstalled)
        {
            Controls.Add(new Label
            {
                Location = new Point(16, y), Size = new Size(548, 36), ForeColor = Color.FromArgb(160, 70, 0),
                Text = L.T("Paker działa w trybie przenośnym. Najwygodniej zainstalować go plikiem Paker-Setup.exe. ") +
                       L.T("Ustawienia poniżej będą wskazywać na obecne położenie Paker.exe.")
            });
            y += 42;
        }

        _menu = new CheckBox { Text = L.T("Pokazuj Pakera w menu pod prawym przyciskiem myszy"), Location = new Point(16, y), AutoSize = true, Checked = s.ContextMenu };
        y += 28;
        _flat = new RadioButton { Text = L.T("Pozycje bezpośrednio w menu (jak w WinRAR)"), Location = new Point(36, y), AutoSize = true, Checked = s.FlatMenu };
        y += 24;
        _cascade = new RadioButton { Text = L.T("Zgrupowane w podmenu „Paker”"), Location = new Point(36, y), AutoSize = true, Checked = !s.FlatMenu };
        y += 30;
        _classic = new CheckBox
        {
            Text = L.T("Windows 11: pokazuj pełne menu od razu (bez „Pokaż więcej opcji”)"), Location = new Point(16, y), AutoSize = true,
            Checked = ShellIntegration.IsWin11ClassicMenuOn, Enabled = ShellIntegration.IsWindows11,
        };
        y += 36;
        _menu.CheckedChanged += (_, _) => _flat.Enabled = _cascade.Enabled = _menu.Checked;

        _assoc = new CheckBox { Text = L.T("Otwieraj w Pakerze (podwójnym kliknięciem) pliki:"), Location = new Point(16, y), AutoSize = true, Checked = s.Associate };
        y += 26;
        _exts = new CheckedListBox { Location = new Point(36, y), Size = new Size(528, 130), MultiColumn = true, ColumnWidth = 96, CheckOnClick = true };
        foreach (var f in ShellIntegration.Formats) _exts.Items.Add(f.Ext, s.Extensions.Contains(f.Ext));
        _assoc.CheckedChanged += (_, _) => _exts.Enabled = _assoc.Checked;
        y += 138;

        var note = new Label
        {
            Location = new Point(16, y), Size = new Size(548, 52), ForeColor = Color.DimGray,
            Text = L.T("Jeśli archiwa nadal otwierają się innym programem (np. wbudowanym podglądem ZIP), kliknij przycisk poniżej – ") +
                   L.T("Windows zapyta o program dla każdego typu, wybierz „Paker” i „Zawsze”.")
        };
        y += 56;
        var defaults = new Button { Text = L.T("Ustaw Pakera jako domyślny (ZIP, RAR, 7z)…"), Location = new Point(16, y), Size = new Size(300, 32) };
        defaults.Click += (_, _) => ShellIntegration.ChooseDefaultFor(this, new[] { ".zip", ".rar", ".7z" });

        var remove = new Button { Text = ShellIntegration.IsInstalled ? L.T("Odinstaluj Pakera…") : L.T("Usuń integrację"), Location = new Point(16, 494), Size = new Size(150, 32) };
        var save = new Button { Text = L.T("Zapisz"), Location = new Point(372, 494), Size = new Size(92, 32) };
        var close = new Button { Text = L.T("Anuluj"), DialogResult = DialogResult.Cancel, Location = new Point(472, 494), Size = new Size(92, 32) };
        save.Click += (_, _) => Save();
        remove.Click += (_, _) => Remove();

        Controls.AddRange(new Control[] { _menu, _flat, _cascade, _classic, _assoc, _exts, note, defaults, remove, save, close });
        AcceptButton = save; CancelButton = close;
        _flat.Enabled = _cascade.Enabled = _menu.Checked;
        _exts.Enabled = _assoc.Checked;
    }

    private void Save()
    {
        bool classicBefore = ShellIntegration.IsWin11ClassicMenuOn;
        var s = new IntegrationSettings
        {
            ContextMenu = _menu.Checked,
            FlatMenu = _flat.Checked,
            Associate = _assoc.Checked,
            Win11ClassicMenu = _classic.Checked,
            Extensions = new HashSet<string>(_exts.CheckedItems.Cast<string>(), StringComparer.OrdinalIgnoreCase),
        };
        try
        {
            ShellIntegration.Apply(s);
            if (ShellIntegration.IsWin11ClassicMenuOn != classicBefore)
                Ui.Info(this, L.T("Zmiana wyglądu menu zadziała po ponownym uruchomieniu komputera (albo po wylogowaniu i zalogowaniu)."));
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { Ui.Error(this, L.T("Nie udało się zapisać ustawień:\n") + ex.Message); }
    }

    private void Remove()
    {
        if (ShellIntegration.IsInstalled && ShellIntegration.Uninstaller is { } un)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(un.Trim('"')) { UseShellExecute = true });
                Application.Exit();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
            return;
        }
        if (!Ui.Confirm(this, L.T("Usunąć menu Pakera i skojarzenia plików?"))) return;
        ShellIntegration.Unregister();
        Ui.Info(this, L.T("Integracja została usunięta."));
        DialogResult = DialogResult.OK;
    }
}
