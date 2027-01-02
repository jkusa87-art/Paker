using System.Drawing.Drawing2D;

namespace Paker;

/// <summary>Standardowe menu ustawień Paker na Windows, pod kołem zębatym w prawym górnym rogu: Wygląd (jeden przycisk), Język (lista po kliknięciu), dalej pozycje programu.
/// Jeden plik dla programów WinForms (jkusa87-art.github.io/wspolne/PakerMenu.cs); potrzebuje Theme, PakerFlags i PakerButton programu.</summary>
internal sealed class PakerMenu : Form
{
    private static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    private static readonly string[] Look = { "Wygląd", "Appearance", "Design", "Apparence", "Apariencia", "Aspetto", "Aspeto", "Weergave", "Vzhled", "Vzhľad", "Вигляд", "Оформление", "Görünüm", "外观" };
    private static readonly string[][] Modes =
    {
        new[] { "Automatyczny", "Automatic", "Automatisch", "Automatique", "Automática", "Automatico", "Automático", "Automatisch", "Automatický", "Automatický", "Автоматичний", "Автоматическое", "Otomatik", "自动" },
        new[] { "Jasny", "Light", "Hell", "Clair", "Clara", "Chiaro", "Claro", "Licht", "Světlý", "Svetlý", "Світлий", "Светлое", "Açık", "浅色" },
        new[] { "Ciemny", "Dark", "Dunkel", "Sombre", "Oscura", "Scuro", "Escuro", "Donker", "Tmavý", "Tmavý", "Темний", "Тёмное", "Koyu", "深色" }
    };
    private static readonly string[] Lang = { "Język", "Language", "Sprache", "Langue", "Idioma", "Lingua", "Idioma", "Taal", "Jazyk", "Jazyk", "Мова", "Язык", "Dil", "语言" };
    private static readonly string[] Sys = { "Systemu", "System", "System", "Système", "Del sistema", "Di sistema", "Do sistema", "Systeem", "Systému", "Systému", "Системи", "Системы", "Sistem", "跟随系统" };
    private static readonly string[] SysLang = { "Język systemu", "System language", "Systemsprache", "Langue du système", "Idioma del sistema", "Lingua di sistema", "Idioma do sistema", "Systeemtaal", "Jazyk systému", "Jazyk systému", "Мова системи", "Язык системы", "Sistem dili", "系统语言" };
    private static readonly string[] Tags = { "auto", "light", "dark" };

    private readonly FlowLayoutPanel _col = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Padding = new Padding(1) };
    private bool _closing;

    /// <param name="gear">Koło zębate, pod którym wisi menu.</param>
    /// <param name="shown">Język, w którym program jest teraz pokazany (kod).</param>
    /// <param name="mode">0 = automatyczny, 1 = jasny, 2 = ciemny.</param>
    /// <param name="onMode">Zmienia wygląd od razu; menu zostaje otwarte.</param>
    /// <param name="chosen">"auto" albo kod wybranego języka.</param>
    /// <param name="rows">Dalsze pozycje; Kind: "own" (ustawienia programu), "how" (instrukcja), "web" (strona).</param>
    private PakerMenu(Control gear, string shown, int mode, Action<int> onMode, IEnumerable<(string Code, string Name)> languages, string chosen, Action<string> onLanguage, IEnumerable<(string Kind, string Name, Action Run)> rows)
    {
        int at = Math.Max(0, Array.IndexOf(Codes, shown)); if (Array.IndexOf(Codes, shown) < 0) at = 1;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; KeyPreview = true; AutoScaleMode = AutoScaleMode.None; Font = new Font("Segoe UI", 10f);
        Text = AccessibleName = gear.AccessibleName ?? ""; Controls.Add(_col);
        int width = gear.LogicalToDeviceUnits(300);

        PakerRow look = null!;
        look = new PakerRow(Look[at], Modes[mode][at], () => PakerFlags.ThemeIcon(Tags[mode], 48, Theme.SubText), () =>
        {
            mode = (mode + 1) % 3; onMode(mode); look.Value = Modes[mode][at]; Paint2();
        });
        Put(look, width);

        var all = new List<(string Code, string Name)> { ("auto", SysLang[at]) }; all.AddRange(languages);
        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Visible = false, Margin = Padding.Empty, Padding = new Padding(gear.LogicalToDeviceUnits(8), 0, gear.LogicalToDeviceUnits(8), gear.LogicalToDeviceUnits(8)) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        int cell = (width - gear.LogicalToDeviceUnits(16)) / 2 - gear.LogicalToDeviceUnits(4);
        for (int k = 0; k < all.Count; k++)
        {
            var (code, name) = all[k];
            var b = new PakerButton { Text = name, Selected = code == chosen, Picture = PakerFlags.Circle(code, 44, Theme.SubText, Theme.Text), Size = new Size(k == 0 ? cell * 2 + gear.LogicalToDeviceUnits(4) : cell, gear.LogicalToDeviceUnits(34)), Margin = new Padding(gear.LogicalToDeviceUnits(2)) };
            b.Click += (_, _) => { Done(); gear.BeginInvoke(() => onLanguage(code)); };
            if (k == 0) { grid.Controls.Add(b, 0, 0); grid.SetColumnSpan(b, 2); } else grid.Controls.Add(b, (k - 1) % 2, 1 + (k - 1) / 2);
        }
        string now = languages.Where(l => l.Code == chosen).Select(l => l.Name).FirstOrDefault() ?? Sys[at];
        PakerRow lang = null!;
        lang = new PakerRow(Lang[at], now, () => PakerFlags.Circle("auto", 48, Theme.SubText, Theme.SubText), () => { grid.Visible = !grid.Visible; lang.Arrow = grid.Visible ? 2 : 1; Place(gear); }) { Arrow = 1 };
        Put(lang, width); _col.Controls.Add(grid);

        foreach (var (kind, name, run) in rows)
            Put(new PakerRow(name, "", () => Sign(kind, 48, Theme.SubText), () => { Done(); gear.BeginInvoke(run); }) { Arrow = kind == "own" ? 3 : 0 }, width);

        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Done(); };
        Deactivate += (_, _) => Done();
        Load += (_, _) => Place(gear);
        Paint2();
    }

    /// <summary>Otwiera menu pod kołem. Kliknięcie obok albo Esc je zamyka.</summary>
    public static void Open(Control gear, string shown, int mode, Action<int> onMode, IEnumerable<(string Code, string Name)> languages, string chosen, Action<string> onLanguage, IEnumerable<(string Kind, string Name, Action Run)> rows)
        => new PakerMenu(gear, shown, mode, onMode, languages.ToList(), chosen, onLanguage, rows.ToList()).Show(gear.FindForm());

    private void Done() { if (_closing) return; _closing = true; Close(); }

    private void Put(PakerRow r, int width) { r.Size = new Size(width, LogicalToDeviceUnits(44)); r.Margin = Padding.Empty; r.First = _col.Controls.Count == 0; _col.Controls.Add(r); }

    private void Paint2() { BackColor = Theme.Border; _col.BackColor = Theme.Surface; foreach (Control c in _col.Controls) { c.BackColor = Theme.Surface; c.Invalidate(true); } Invalidate(true); }

    /// <summary>Pod kołem, przy prawej krawędzi, zawsze w całości na ekranie (gdy brakuje miejsca, lista się przewija).</summary>
    private void Place(Control gear)
    {
        var g = gear.RectangleToScreen(gear.ClientRectangle); var s = Screen.FromControl(gear).WorkingArea; int gap = gear.LogicalToDeviceUnits(4);
        var want = _col.GetPreferredSize(Size.Empty); int h = Math.Min(want.Height, s.Height - 2 * gap); bool scroll = h < want.Height;
        AutoScroll = scroll; _col.Location = new Point(1, 1);
        ClientSize = new Size(want.Width + 2 + (scroll ? SystemInformation.VerticalScrollBarWidth : 0), h + 2);
        int x = Math.Max(s.Left + gap, Math.Min(g.Right - Width, s.Right - Width - gap)), y = g.Bottom + gap; if (y + Height > s.Bottom - gap) y = Math.Max(s.Top + gap, s.Bottom - Height - gap);
        Location = new Point(x, y);
    }

    private static Bitmap Sign(string kind, int size, Color fg)
    {
        var bmp = new Bitmap(size, size); using var g = Graphics.FromImage(bmp); g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(size / 24f, size / 24f);
        using var p = new Pen(fg, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (kind == "how")
        {
            g.DrawEllipse(p, 3, 3, 18, 18); g.DrawArc(p, 9.5f, 7, 5, 5, 180, 210); g.DrawLine(p, 12, 12.4f, 12, 13.6f);
            using var b = new SolidBrush(fg); g.FillEllipse(b, 11, 15.8f, 2, 2);
        }
        else if (kind == "web") { g.DrawLines(p, new[] { new PointF(14, 4), new PointF(20, 4), new PointF(20, 10) }); g.DrawLine(p, 20, 4, 11, 13); g.DrawLines(p, new[] { new PointF(10, 6), new PointF(4, 6), new PointF(4, 20), new PointF(18, 20), new PointF(18, 14) }); }
        else { g.DrawLine(p, 4, 7, 13, 7); g.DrawLine(p, 17, 7, 20, 7); g.DrawLine(p, 4, 17, 7, 17); g.DrawLine(p, 11, 17, 20, 17); g.DrawEllipse(p, 13, 5, 4, 4); g.DrawEllipse(p, 7, 15, 4, 4); }
        return bmp;
    }
}

/// <summary>Wiersz menu ustawień: ikona, nazwa, a po prawej obecny wybór albo strzałka.</summary>
internal sealed class PakerRow : Button
{
    private readonly Func<Bitmap> _icon; private bool _hover;
    public string Value = ""; public bool First; private int _arrow;
    /// <summary>0 = bez strzałki, 1 = w dół, 2 = w górę, 3 = w prawo.</summary>
    public int Arrow { get => _arrow; set { _arrow = value; Invalidate(); } }

    public PakerRow(string name, string value, Func<Bitmap> icon, Action run)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Text = AccessibleName = name; Value = value; _icon = icon; Click += (_, _) => { run(); AccessibleDescription = Value; }; AccessibleDescription = value;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; base.OnMouseLeave(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        int U(int v) => LogicalToDeviceUnits(v);
        var g = e.Graphics; g.Clear(_hover || Focused && ShowFocusCues ? Theme.Hover : Theme.Surface);
        if (!First) { using var line = new Pen(Theme.Border); g.DrawLine(line, 0, 0, Width, 0); }
        g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var i = _icon()) g.DrawImage(i, U(13), (Height - U(20)) / 2, U(20), U(20));
        int right = Width - U(13); var ink = Theme.IsDark ? Color.FromArgb(253, 186, 116) : Color.FromArgb(154, 52, 18);
        if (_arrow > 0)
        {
            float s = U(4), cx = right - s, cy = Height / 2f; using var p = new Pen(ink, Math.Max(1.5f, U(3) / 2f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLines(p, _arrow == 3 ? new[] { new PointF(cx - s / 2, cy - s), new PointF(cx + s / 2, cy), new PointF(cx - s / 2, cy + s) }
                : _arrow == 1 ? new[] { new PointF(cx - s, cy - s / 2), new PointF(cx, cy + s / 2), new PointF(cx + s, cy - s / 2) } : new[] { new PointF(cx - s, cy + s / 2), new PointF(cx, cy - s / 2), new PointF(cx + s, cy + s / 2) });
            right -= U(14);
        }
        using var bold = new Font(Font, FontStyle.Bold); const TextFormatFlags F = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        int w = Value.Length == 0 ? 0 : TextRenderer.MeasureText(g, Value, bold, Size.Empty, F).Width; if (w > 0) TextRenderer.DrawText(g, Value, bold, new Rectangle(right - w, 0, w, Height), ink, F | TextFormatFlags.Right);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(U(44), 0, right - w - U(50), Height), Theme.Text, F | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) { using var f = new Pen(Color.FromArgb(249, 115, 22), 2); g.DrawRectangle(f, 1, 1, Width - 3, Height - 3); }
    }
}
