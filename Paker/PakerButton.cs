using System.Drawing.Drawing2D;

namespace Paker;

/// <summary>Standardowy przycisk Paker: zaokrąglony, z cienką ramką, w kolorach motywu. Może mieć ikonę i być zaznaczony (wybór w ustawieniach).</summary>
internal class PakerButton : Button
{
    private bool _hover, _down;
    /// <summary>Główny przycisk okna (pomarańczowy).</summary>
    [System.ComponentModel.DefaultValue(false)]
    public bool Primary { get; set; }
    /// <summary>Wybrana pozycja (tryb, język).</summary>
    [System.ComponentModel.DefaultValue(false)]
    public bool Selected { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Image? Picture { get; set; }

    public PakerButton() => SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

    protected override void OnMouseEnter(EventArgs e) { _hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; base.OnMouseUp(e); Invalidate(); }

    public override Size GetPreferredSize(Size proposed)
    {
        var s = TextRenderer.MeasureText(Text, Font); int u = LogicalToDeviceUnits(10);
        // z uwzględnieniem MinimumSize – inaczej panel układa przyciski ciaśniej, niż są szerokie, i jeden zasłania drugi
        return new Size(Math.Max(MinimumSize.Width, s.Width + 2 * u + Padding.Horizontal + (Picture == null ? 0 : LogicalToDeviceUnits(28))), Math.Max(MinimumSize.Height, Math.Max(s.Height + u, LogicalToDeviceUnits(32))));
    }

    public static GraphicsPath Round(RectangleF r, float d)
    {
        var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent is { } pa && pa.BackColor.A == 255 ? pa.BackColor : Theme.Bg); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var r = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f); float d = LogicalToDeviceUnits(16);
        Color fill = Primary ? Ui.Accent : Selected ? Theme.Choice : Theme.Surface, line = Primary ? Ui.Accent : Selected ? Theme.Blue : Theme.Border, ink = Primary ? Color.White : Theme.Text;
        if (!Enabled) { fill = Theme.Bg; line = Theme.Border; ink = Theme.SubText; }
        else if (_down) fill = Mix(fill, Color.Black, 0.12f);
        else if (_hover) fill = Mix(fill, Theme.IsDark ? Color.White : Color.Black, 0.06f);
        using (var path = Round(r, d))
        using (var b = new SolidBrush(fill))
        using (var pen = new Pen(Enabled && Focused && !Primary ? Theme.Blue : line, Selected ? 1.6f : 1f)) { g.FillPath(b, path); g.DrawPath(pen, path); }
        if (Primary && Focused && ShowFocusCues) { using var inner = Round(RectangleF.Inflate(r, -3, -3), d - 4); using var pen = new Pen(Color.White, 1.4f); g.DrawPath(pen, inner); }
        var t = ClientRectangle;
        if (Picture != null)
        {
            int px = LogicalToDeviceUnits(22), x = LogicalToDeviceUnits(10); g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Picture, x, (Height - px) / 2, px, px); t = new Rectangle(x + px + LogicalToDeviceUnits(8), 0, Width - x - px - LogicalToDeviceUnits(12), Height);
        }
        TextRenderer.DrawText(g, Text, Font, t, ink, (Picture == null ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private static Color Mix(Color a, Color b, float k) => Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
}

/// <summary>Zakładka okna ustawień (tekst z niebieską kreską pod wybraną).</summary>
internal sealed class PakerTab : PakerButton
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Theme.Bg);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Selected ? Theme.Text : Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        using var b = new SolidBrush(Selected ? Theme.Blue : Theme.Border); int h = Selected ? 3 : 1; g.FillRectangle(b, 0, Height - h, Width, h);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -5));
    }
}
