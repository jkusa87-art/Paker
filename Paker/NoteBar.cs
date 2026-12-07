using Paker.Core;

namespace Paker;

/// <summary>Mały podgląd opisu archiwum w pasku narzędzi (po prawej). Strzałka w dół rozwija pełny opis.</summary>
internal sealed class NoteStrip : Control
{
    public event Action? ExpandClicked;
    private string _note = "";
    private float S => DeviceDpi / 96f;

    public NoteStrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Visible = false;
        Font = new Font("Segoe UI", 9f);
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    public string Note { get => _note; set { _note = value ?? ""; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool dark = Theme.IsDark;
        g.Clear(Theme.Bg);
        var back = dark ? Color.FromArgb(58, 50, 32) : Color.FromArgb(255, 249, 229);
        var border = dark ? Color.FromArgb(105, 88, 50) : Color.FromArgb(238, 214, 150);
        var accent = dark ? Color.FromArgb(255, 170, 90) : Ui.Accent;
        var fore = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(50, 40, 20);

        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
        using (var p = new Pen(border)) g.DrawRectangle(p, r);
        using (var b = new SolidBrush(accent)) g.FillRectangle(b, 0, 0, (int)(4 * S), Height);

        int pad = (int)(10 * S);
        int arrowW = (int)(26 * S);
        var text = new Rectangle((int)(14 * S), (int)(5 * S), Width - (int)(14 * S) - arrowW - pad, Height - (int)(10 * S));
        using var bold = new Font(Font, FontStyle.Bold);
        var title = L.T("Opis archiwum");
        TextRenderer.DrawText(g, title, bold, new Point(text.X, text.Y), accent, TextFormatFlags.NoPadding);
        int th = TextRenderer.MeasureText(title, bold, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;
        var body = new Rectangle(text.X, text.Y + th + (int)(2 * S), text.Width, Math.Max(10, text.Height - th - (int)(2 * S)));
        TextRenderer.DrawText(g, _note.Replace("\r", "").Replace("\n", " "), Font, body, fore,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        // strzałka w dół (prawy dolny róg)
        int cx = Width - (int)(16 * S), cy = Height - (int)(14 * S), a = (int)(5 * S);
        using var pen = new Pen(accent, 2f * S) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
        g.DrawLines(pen, new[] { new Point(cx - a, cy - a / 2), new Point(cx, cy + a / 2), new Point(cx + a, cy - a / 2) });
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) ExpandClicked?.Invoke();
    }
}

/// <summary>Rozwinięty opis – ta sama karteczka co zwinięta (szerokość i kolory), tylko rozciągnięta w dół aż do paska stanu.</summary>
internal sealed class NotePane : Control
{
    public event Action? CollapseClicked, EditClicked;
    private string _note = "";
    private Rectangle _collapse, _edit;
    private float S => DeviceDpi / 96f;

    public NotePane()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Right;
        Visible = false;
        Font = new Font("Segoe UI", 9f);
        TabStop = false;
    }

    public string Note { get => _note; set { _note = value ?? ""; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool dark = Theme.IsDark;
        g.Clear(Theme.Bg);
        var back = dark ? Color.FromArgb(58, 50, 32) : Color.FromArgb(255, 249, 229);
        var border = dark ? Color.FromArgb(105, 88, 50) : Color.FromArgb(238, 214, 150);
        var accent = dark ? Color.FromArgb(255, 170, 90) : Ui.Accent;
        var fore = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(50, 40, 20);

        // te same marginesy co zwinięta karteczka na pasku narzędzi (góra 6, prawo 10)
        var r = new Rectangle(0, (int)(6 * S), Width - (int)(10 * S) - 1, Height - (int)(6 * S) - (int)(6 * S) - 1);
        using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
        using (var p = new Pen(border)) g.DrawRectangle(p, r);
        using (var b = new SolidBrush(accent)) g.FillRectangle(b, r.X, r.Y, (int)(4 * S), r.Height + 1);

        int pad = (int)(10 * S), arrowW = (int)(26 * S);
        int x = (int)(14 * S), y = r.Y + (int)(5 * S);
        using var bold = new Font(Font, FontStyle.Bold);
        var title = L.T("Opis archiwum");
        TextRenderer.DrawText(g, title, bold, new Point(x, y), accent, TextFormatFlags.NoPadding);
        int th = TextRenderer.MeasureText(title, bold, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;

        // strzałka w górę (zwiń) – w prawym górnym rogu
        int cx = r.Right - (int)(16 * S), cy = r.Y + (int)(14 * S), a = (int)(5 * S);
        using (var pen = new Pen(accent, 2f * S) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            g.DrawLines(pen, new[] { new Point(cx - a, cy + a / 2), new Point(cx, cy - a / 2), new Point(cx + a, cy + a / 2) });
        _collapse = new Rectangle(r.Right - arrowW - pad, r.Y, arrowW + pad, (int)(30 * S));

        // „Edytuj opis…” na dole
        var tEdit = L.T("Edytuj opis…");
        var sEdit = TextRenderer.MeasureText(tEdit, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        _edit = new Rectangle(x, r.Bottom - (int)(10 * S) - sEdit.Height, sEdit.Width, sEdit.Height);
        using (var f = new Font(Font, FontStyle.Underline))
            TextRenderer.DrawText(g, tEdit, f, _edit.Location, accent, TextFormatFlags.NoPadding);

        int bodyTop = y + th + (int)(4 * S);
        var body = new Rectangle(x, bodyTop, r.Right - pad - x, Math.Max(10, _edit.Top - (int)(8 * S) - bodyTop));
        TextRenderer.DrawText(g, _note, Font, body, fore, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _collapse.Contains(e.Location) || _edit.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (_collapse.Contains(e.Location)) CollapseClicked?.Invoke();
        else if (_edit.Contains(e.Location)) EditClicked?.Invoke();
    }
}
