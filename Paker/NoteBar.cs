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

/// <summary>Rozwinięty opis – panel po prawej stronie okna (jak w WinRAR-ze).</summary>
internal sealed class NotePane : Panel
{
    public event Action? CollapseClicked, EditClicked;
    private readonly TextBox _text;

    public NotePane()
    {
        Dock = DockStyle.Right;
        Visible = false;
        Padding = new Padding(8);
        Font = new Font("Segoe UI", 9f);

        var head = new Panel { Dock = DockStyle.Top, Height = 34 };
        var title = new Label { Text = L.T("Opis archiwum"), AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) };
        var collapse = new Button { Text = L.T("Zwiń") + " ▲", Dock = DockStyle.Right, Width = 84, FlatStyle = FlatStyle.Standard };
        collapse.Click += (_, _) => CollapseClicked?.Invoke();
        head.Controls.Add(title);
        head.Controls.Add(collapse);

        _text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 8, 0, 0) };
        var edit = new Button { Text = L.T("Edytuj opis…"), Dock = DockStyle.Left, Width = 130 };
        edit.Click += (_, _) => EditClicked?.Invoke();
        foot.Controls.Add(edit);

        Controls.Add(_text);
        Controls.Add(foot);
        Controls.Add(head);
        Resize += (_, _) => { };
    }

    public string Note { set => _text.Text = (value ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); }
}
