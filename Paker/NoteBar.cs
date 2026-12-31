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
        if (_note.Length == 0)
        {
            using var it = new Font(Font, FontStyle.Italic);
            TextRenderer.DrawText(g, L.T("Dodaj opis…"), it, body, dark ? Color.FromArgb(160, 150, 130) : Color.FromArgb(150, 140, 120),
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        else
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

/// <summary>Rozwinięta karteczka: ta sama szerokość i kolory co zwinięta, rozciągnięta w dół do paska stanu. Opis edytuje się tu, bezpośrednio.</summary>
internal sealed class NotePane : Control
{
    public event Action? CollapseClicked, CancelClicked;
    public event Action<string>? SaveClicked;
    private readonly TextBox _box;
    private readonly Button _save, _cancel, _edit;
    private bool _editing;
    private string _saved = "";
    private Rectangle _collapse;
    private float S => DeviceDpi / 96f;

    public NotePane()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Right;
        Visible = false;
        Font = new Font("Segoe UI", 9f);
        TabStop = false;
        _box = new TextBox { Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, MaxLength = 60000 };
        _save = new Button { Text = L.T("Zapisz"), Enabled = false };
        _cancel = new Button { Text = L.T("Anuluj") };
        _edit = new Button { Text = L.T("Edytuj") };
        Controls.AddRange(new Control[] { _box, _save, _cancel, _edit });
        _box.ReadOnly = true;
        ApplyMode();
        _box.TextChanged += (_, _) => _save.Enabled = _box.Text != _saved;
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && e.Control && _save.Enabled) { e.SuppressKeyPress = true; DoSave(); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; if (_editing) CancelEdit(); else CollapseClicked?.Invoke(); }
        };
        _save.Click += (_, _) => DoSave();
        _cancel.Click += (_, _) => CancelEdit();
        _edit.Click += (_, _) => BeginEdit();
    }

    private void DoSave() => SaveClicked?.Invoke(_box.Text.Trim());

    /// <summary>Ustawia zapisany w archiwum opis (i odrzuca niezapisany szkic).</summary>
    /// <summary>Wpisany, a jeszcze niezapisany opis.</summary>
    public bool HasChanges => _editing && _box.Text != _saved;
    public void SetSaved(string text) { _saved = text ?? ""; _editing = false; _box.Text = _saved; _save.Enabled = false; ApplyMode(); }

    /// <summary>Przechodzi do edycji opisu (przycisk „Edytuj” / „Dodaj opis…”, Ctrl+D).</summary>
    public void BeginEdit() { _editing = true; ApplyMode(); _box.Focus(); _box.SelectionStart = _box.TextLength; }

    private void CancelEdit() { _box.Text = _saved; _editing = false; ApplyMode(); CancelClicked?.Invoke(); }

    /// <summary>Podgląd: sam opis + przycisk „Edytuj”. Edycja: pole tekstowe + „Zapisz” / „Anuluj”.</summary>
    private void ApplyMode()
    {
        _box.ReadOnly = !_editing;
        _edit.Text = _saved.Length == 0 ? L.T("Dodaj opis…") : L.T("Edytuj");
        _edit.Visible = !_editing;
        _save.Visible = _cancel.Visible = _editing;
        _box.TabStop = _editing;
        PerformLayout();
    }

    /// <summary>Szerokość widoczna na ekranie: przy zmaksymalizowanym oknie krawędź okna bywa poza ekranem, więc przycinamy do obszaru roboczego.</summary>
    private int VisibleWidth
    {
        get
        {
            try
            {
                if (!IsHandleCreated) return Width;
                int left = RectangleToScreen(ClientRectangle).Left;
                int room = Screen.FromControl(this).WorkingArea.Right - left;
                return Math.Max(60, Math.Min(Width, room));
            }
            catch { return Width; }
        }
    }

    private Rectangle Card => new((int)0, (int)(6 * S), VisibleWidth - (int)(10 * S) - 1, Height - (int)(6 * S) - 1);

    protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); PerformLayout(); Invalidate(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); PerformLayout(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var r = Card;
        int x = (int)(14 * S), pad = (int)(10 * S);
        using var bold = new Font(Font, FontStyle.Bold);
        int th = TextRenderer.MeasureText(L.T("Opis archiwum"), bold, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;
        int bh = (int)(28 * S), bw = (int)(84 * S);
        int by = r.Bottom - (int)(10 * S) - bh;
        _edit.SetBounds(r.Right - pad - bw - (int)(30 * S), by, bw + (int)(30 * S), bh);
        _cancel.SetBounds(r.Right - pad - bw, by, bw, bh);
        _save.SetBounds(r.Right - pad - 2 * bw - (int)(8 * S), by, bw, bh);
        int top = r.Y + (int)(5 * S) + th + (int)(6 * S);
        _box.SetBounds(x, top, Math.Max(20, r.Right - pad - x), Math.Max(30, by - (int)(8 * S) - top));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool dark = Theme.IsDark;
        g.Clear(Theme.Bg);
        var back = dark ? Color.FromArgb(58, 50, 32) : Color.FromArgb(255, 249, 229);
        var border = dark ? Color.FromArgb(105, 88, 50) : Color.FromArgb(238, 214, 150);
        var accent = dark ? Color.FromArgb(255, 170, 90) : Ui.Accent;

        var r = Card;
        using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
        using (var p = new Pen(border)) g.DrawRectangle(p, r);
        using (var b = new SolidBrush(accent)) g.FillRectangle(b, r.X, r.Y, (int)(4 * S), r.Height + 1);

        int pad = (int)(10 * S), arrowW = (int)(26 * S);
        using var bold = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(g, L.T("Opis archiwum"), bold, new Point((int)(14 * S), r.Y + (int)(5 * S)), accent, TextFormatFlags.NoPadding);

        // strzałka w górę (zwiń) – w prawym górnym rogu
        int cx = r.Right - (int)(16 * S), cy = r.Y + (int)(14 * S), a = (int)(5 * S);
        using (var pen = new Pen(accent, 2f * S) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            g.DrawLines(pen, new[] { new Point(cx - a, cy + a / 2), new Point(cx, cy - a / 2), new Point(cx + a, cy + a / 2) });
        _collapse = new Rectangle(r.X, r.Y, r.Width, (int)(30 * S)); // cały pasek tytułu zwija karteczkę
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _collapse.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && _collapse.Contains(e.Location)) CollapseClicked?.Invoke();
    }
}
