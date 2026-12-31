using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Paker.Core;

namespace Paker;

/// <summary>Wspólne elementy interfejsu: ikony, formatowanie, okna dialogowe, uruchamianie zadań z paskiem postępu.</summary>
internal static class Ui
{
    public const string AppName = "Paker by Paker";

    /// <summary>Czas trwania ostatniej operacji uruchomionej przez <see cref="Run(IWin32Window?, string, string, ref string?, Action{string?, ProgressForm, IProgress{ProgressInfo}, CancellationToken}, bool, LiftMode)"/>.</summary>
    public static TimeSpan LastRunElapsed { get; private set; }
    /// <summary>Czy w trakcie ostatniej operacji okno Pakera było w tle (użytkownik przełączył się gdzie indziej).</summary>
    public static bool LastRunInBackground { get; private set; }

    public static Icon AppIcon { get; } = LoadAppIcon();

    private static Icon LoadAppIcon()
    {
        try
        {
            using var s = typeof(Ui).Assembly.GetManifestResourceStream("paker.ico");
            if (s != null) return new Icon(s);
        }
        catch { }
        return SystemIcons.Application;
    }

    /// <summary>Ostre logo (maskotka) w podanym rozmiarze w pikselach – skalowane z PNG 256 px.</summary>
    public static Bitmap Logo(int px)
    {
        Image? src = null;
        try
        {
            using var s = typeof(Ui).Assembly.GetManifestResourceStream("paker-logo.png");
            if (s != null) src = Image.FromStream(s);
        }
        catch { }
        src ??= new Icon(AppIcon, 256, 256).ToBitmap();
        var bmp = new Bitmap(px, px);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, px, px));
        }
        src.Dispose();
        return bmp;
    }

    /// <summary>
    /// Klatki animacji „Paker podnosi sztangę”: [poziom mięśni 0..5][klatka], każda px × px.
    /// Zasób to siatka: kolumny = klatki, wiersze = poziomy mięśni (od chudego do napakowanego).
    /// </summary>
    public static Bitmap[][] LiftFrames(int px)
    {
        try
        {
            using var s = typeof(Ui).Assembly.GetManifestResourceStream("lift-strip.png");
            if (s == null) return Array.Empty<Bitmap[]>();
            using var grid = new Bitmap(s);
            const int levels = 1; // nowa animacja (otwierane pudełko) nie ma poziomów mięśni
            int fs = grid.Height / levels, n = grid.Width / fs;
            var all = new Bitmap[levels][];
            for (int l = 0; l < levels; l++)
            {
                all[l] = new Bitmap[n];
                for (int i = 0; i < n; i++)
                {
                    var bmp = new Bitmap(px, px);
                    using var g = Graphics.FromImage(bmp);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                    g.DrawImage(grid, new Rectangle(0, 0, px, px), new Rectangle(i * fs, l * fs, fs, fs), GraphicsUnit.Pixel);
                    all[l][i] = bmp;
                }
            }
            return all;
        }
        catch { return Array.Empty<Bitmap[]>(); }
    }

    // ───────── ikony z czcionki systemowej (Windows 10/11) ─────────

    private static readonly string GlyphFont =
        new InstalledFontCollection().Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    public static Bitmap Glyph(char glyph, int px, Color color)
    {
        var bmp = new Bitmap(px, px);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var f = new Font(GlyphFont, px * 0.62f, GraphicsUnit.Pixel);
        using var b = new SolidBrush(color);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph.ToString(), f, b, new RectangleF(0, 1, px, px), sf);
        return bmp;
    }

    public static readonly Color Accent = Color.FromArgb(220, 110, 20);
    public static readonly Color Ink = Color.FromArgb(40, 48, 64);

    // ───────── ikony typów plików z powłoki Windows ─────────

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon; public int iIcon; public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attrs, ref SHFILEINFO psfi, uint cb, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr h);

    private const uint SHGFI_ICON = 0x100, SHGFI_SMALLICON = 0x1, SHGFI_USEFILEATTRIBUTES = 0x10, SHGFI_TYPENAME = 0x400;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10, FILE_ATTRIBUTE_NORMAL = 0x80;

    private static readonly Dictionary<string, string> TypeNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Zwraca klucz ikony w ImageList (dodaje ją przy pierwszym użyciu).</summary>
    public static string IconKey(ImageList list, string name, bool isDir)
    {
        var ext = isDir ? "<folder>" : Path.GetExtension(name).ToLowerInvariant();
        if (ext.Length == 0) ext = "<plik>";
        if (list.Images.ContainsKey(ext)) return ext;
        try
        {
            var info = new SHFILEINFO();
            var probe = isDir ? "folder" : "plik" + (ext.StartsWith('<') ? "" : ext);
            SHGetFileInfo(probe, isDir ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL, ref info, (uint)Marshal.SizeOf(info),
                SHGFI_ICON | SHGFI_SMALLICON | SHGFI_USEFILEATTRIBUTES | SHGFI_TYPENAME);
            if (info.hIcon != IntPtr.Zero)
            {
                using var ico = Icon.FromHandle(info.hIcon);
                list.Images.Add(ext, (Icon)ico.Clone());
                DestroyIcon(info.hIcon);
            }
            TypeNames[ext] = info.szTypeName ?? "";
        }
        catch { }
        if (!list.Images.ContainsKey(ext))
            list.Images.Add(ext, Glyph(isDir ? '\uE8B7' : '\uE8A5', 16, isDir ? Color.Goldenrod : Color.Gray));
        return ext;
    }

    public static string TypeName(string name, bool isDir)
    {
        var ext = isDir ? "<folder>" : Path.GetExtension(name).ToLowerInvariant();
        if (ext.Length == 0) ext = "<plik>";
        if (TypeNames.TryGetValue(ext, out var t) && !string.IsNullOrWhiteSpace(t)) return t;
        return isDir ? L.T("Folder plików") : ext.StartsWith('<') ? "Plik" : L.T("Plik ") + ext.TrimStart('.').ToUpperInvariant();
    }

    // ───────── formatowanie ─────────

    public static string Size(long bytes)
    {
        if (bytes < 0) return "";
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{v:0.##} {u[i]}";
    }

    public static void Error(IWin32Window? owner, string message) =>
        MessageBox.Show(owner, message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void Info(IWin32Window? owner, string message) =>
        MessageBox.Show(owner, message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(IWin32Window? owner, string message) =>
        MessageBox.Show(owner, message, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    // ───────── zadania w tle ─────────

    /// <summary>
    /// Uruchamia operację z oknem postępu. Gdy archiwum wymaga hasła – pyta i ponawia.
    /// Zwraca true, jeśli operacja się powiodła.
    /// </summary>
    public static bool Run(IWin32Window? owner, string title, string archiveName, ref string? password,
        Action<string?, ProgressForm, IProgress<ProgressInfo>, CancellationToken> work, bool indeterminate = false, LiftMode lift = LiftMode.Steady)
    {
        bool wrong = false;
        while (true)
        {
            var pw = password;
            using var pf = new ProgressForm(title, indeterminate, lift);
            pf.Work = (p, ct) => work(pw, pf, p, ct);
            if (owner == null) pf.ShowDialog(); else pf.ShowDialog(owner);

            LastRunElapsed = pf.Elapsed;
            LastRunInBackground = pf.RanInBackground;

            switch (pf.Error)
            {
                case null:
                    return true;
                case OperationCanceledException:
                    return false;
                case PakerException { NeedsPassword: true }:
                    wrong = pw != null;
                    var np = PasswordForm.Ask(owner, archiveName, wrong);
                    if (np == null) return false;
                    password = np;
                    continue;
                case PakerException pe:
                    Error(owner, pe.Message);
                    return false;
                case UnauthorizedAccessException:
                    Error(owner, L.T("Brak uprawnień do zapisu w tym miejscu.\n\n") + pf.Error.Message);
                    return false;
                case IOException io:
                    Error(owner, L.T("Błąd odczytu lub zapisu pliku:\n\n") + io.Message);
                    return false;
                default:
                    Error(owner, L.T("Nieoczekiwany błąd:\n\n") + pf.Error.Message);
                    return false;
            }
        }
    }

    /// <summary>Naprawia ZIP albo dokument i mówi, co się udało. Zwraca nowy plik albo null.</summary>
    public static string? Repair(IWin32Window? owner, string path)
    {
        RepairReport? report = null;
        if (!Run(owner, L.T("Naprawianie: ") + Path.GetFileName(path), (_, prog, ct) => report = ArchiveRepair.Repair(path, prog, ct)) || report == null) return null;
        MessageBox.Show(owner, report.Message(), AppName, MessageBoxButtons.OK, report.Lost.Count > 0 || report.MissingCore ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        return report.OutputPath;
    }

    /// <summary>Wersja bez hasła (np. tworzenie archiwum).</summary>
    public static bool Run(IWin32Window? owner, string title, Action<ProgressForm, IProgress<ProgressInfo>, CancellationToken> work, LiftMode lift = LiftMode.Grow)
    {
        string? none = null;
        return Run(owner, title, "", ref none, (_, pf, p, ct) => work(pf, p, ct), lift: lift);
    }

    /// <summary>Funkcja do pytania o nadpisanie – wywoływana z wątku roboczego.</summary>
    public static Func<string, OverwriteChoice> ConflictAsker(ProgressForm pf, OverwriteMode mode) => mode switch
    {
        OverwriteMode.Overwrite => _ => OverwriteChoice.YesToAll,
        OverwriteMode.Skip => _ => OverwriteChoice.NoToAll,
        OverwriteMode.Rename => _ => OverwriteChoice.Rename,
        _ => path => (OverwriteChoice)pf.Invoke(() => { pf.Opacity = 1; return OverwriteForm.Ask(pf, path); }),
    };

    public static void OpenInExplorer(string path)
    {
        try
        {
            if (File.Exists(path))
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
            else
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch { }
    }

    public static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 8, 0, 2) };
}

public enum OverwriteMode { Ask, Overwrite, Skip, Rename }
