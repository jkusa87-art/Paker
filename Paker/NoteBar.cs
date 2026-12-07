using Paker.Core;

namespace Paker;

/// <summary>Karteczka z opisem archiwum nad listą plików (własne rysowanie – pasuje do jasnego i ciemnego motywu).</summary>
internal sealed class NoteBar : Control
{
    public event Action? EditClicked, HideClicked;
    private string _note = "";
    private Rectangle _edit, _hide;
    private float S => DeviceDpi / 96f;

    public NoteBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaintFlag | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Visible = false;
        Font = new Font("Segoe UI", 9f);
        TabStop = false;
    }

    public string Note { get => _note; set { _note = value ?? ""; AdjustHeight(); Invalidate(); } }

    private int TextWidth => Math.Max(50, Width - (int)(44 * S));

    private void AdjustHeight()
    {
        if (Width <= 0) return;
        int lineH = TextRenderer.MeasureText("Ag", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;
        int body = TextRenderer.MeasureText(_note, Font, new Size(TextWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
        body = Math.Min(body, lineH * 4);
        int h = (int)(20 * S) + lineH + (int)(6 * S) + body + (int)(10 * S);
        if (Height != h) Height = h;
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); AdjustHeight(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        bool dark = Theme.IsDark;
        var back = dark ? Color.FromArgb(58, 50, 32) : Color.FromArgb(255, 249, 229);
        var border = dark ? Color.FromArgb(105, 88, 50) : Color.FromArgb(238, 214, 150);
        var accent = dark ? Color.FromArgb(255, 170, 90) : Ui.Accent;
        var fore = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(50, 40, 20);

        int mx = (int)(6 * S), my = (int)(3 * S);
        var r = new Rectangle(mx, my, Width - 2 * mx - 1, Height - 2 * my - 1);
        using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
        using (var p = new Pen(border)) g.DrawRectangle(p, r);
        using (var b = new SolidBrush(accent)) g.FillRectangle(b, r.X, r.Y, (int)(4 * S), r.Height + 1);

        int x = r.X + (int)(16 * S), y = r.Y + (int)(8 * S);
        using var bold = new Font(Font, FontStyle.Bold);
        var title = L.T("Opis archiwum");
        TextRenderer.DrawText(g, title, bold, new Point(x, y), accent, TextFormatFlags.NoPadding);
        int lineH = TextRenderer.MeasureText("Ag", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Height;

        // linki po prawej
        var tHide = L.T("Ukryj"); var tEdit = L.T("Edytuj");
        var sHide = TextRenderer.MeasureText(tHide, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        var sEdit = TextRenderer.MeasureText(tEdit, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        int rx = r.Right - (int)(12 * S) - sHide.Width;
        _hide = new Rectangle(rx, y, sHide.Width, lineH);
        TextRenderer.DrawText(g, tHide, Font, _hide.Location, accent, TextFormatFlags.NoPadding);
        int ex = rx - (int)(16 * S) - sEdit.Width;
        _edit = new Rectangle(ex, y, sEdit.Width, lineH);
        TextRenderer.DrawText(g, tEdit, Font, _edit.Location, accent, TextFormatFlags.NoPadding);

        var body = new Rectangle(x, y + lineH + (int)(6 * S), TextWidth, Height - (y + lineH + (int)(6 * S)) - my - (int)(8 * S));
        TextRenderer.DrawText(g, _note, Font, body, fore, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _edit.Contains(e.Location) || _hide.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (_edit.Contains(e.Location)) EditClicked?.Invoke();
        else if (_hide.Contains(e.Location)) HideClicked?.Invoke();
    }
}
