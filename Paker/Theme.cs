using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Paker;

/// <summary>Motyw jasny/ciemny. „Systemowy” dopasowuje się do ustawień Windows.</summary>
internal static class Theme
{
    public enum Mode { System = 0, Light = 1, Dark = 2 }

    private const string Key = @"Software\Paker";

    public static Mode Current
    {
        get { try { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue("Theme") is int v && v is 1 or 2 ? (Mode)v : Mode.System; } catch { return Mode.System; } }
        set { try { using var k = Registry.CurrentUser.CreateSubKey(Key); k.SetValue("Theme", (int)value); } catch { } }
    }

    public static bool IsDark => Current switch { Mode.Dark => true, Mode.Light => false, _ => SystemIsDark() };

    private static bool SystemIsDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    // ── kolory ──
    // wspólna paleta Paker (STANDARD.md strony PakerSoft.com)
    private static readonly Color DarkBg = Color.FromArgb(11, 16, 27), LightBg = Color.FromArgb(246, 247, 250);
    private static readonly Color DarkCard = Color.FromArgb(20, 27, 42), LightCard = Color.White;
    private static readonly Color DarkCard2 = Color.FromArgb(31, 40, 58), LightCard2 = Color.FromArgb(238, 241, 247);
    private static readonly Color DarkLine = Color.FromArgb(38, 49, 71), LightLine = Color.FromArgb(225, 230, 238);
    private static readonly Color DarkText = Color.FromArgb(243, 246, 251), LightText = Color.FromArgb(16, 24, 40);
    private static readonly Color DarkSubText = Color.FromArgb(179, 191, 211), LightSubText = Color.FromArgb(75, 88, 112);
    public static Color Bg => IsDark ? DarkBg : LightBg;
    public static Color Surface => IsDark ? DarkCard : LightCard;
    public static Color Text => IsDark ? DarkText : LightText;
    public static Color SubText => IsDark ? DarkSubText : LightSubText;
    public static Color Border => IsDark ? DarkLine : Color.FromArgb(195, 203, 217);
    public static Color Button => IsDark ? DarkCard2 : LightCard;
    public static Color Choice => IsDark ? Color.FromArgb(58, 42, 32) : Color.FromArgb(255, 241, 230);
    /// <summary>Ramka zaznaczenia i fokusu.</summary>
    public static readonly Color Accent = Color.FromArgb(249, 115, 22);
    /// <summary>Napis w kolorze wyróżnienia: czytelny na tle okna.</summary>
    public static Color AccentText => IsDark ? Color.FromArgb(253, 186, 116) : Color.FromArgb(154, 52, 18);
    /// <summary>Napis na pomarańczowym tle.</summary>
    public static readonly Color OnAccent = LightText;
    public static Color Hover => IsDark ? DarkLine : LightCard2;

    // ── Win32: ciemny pasek tytułu + ciemny tryb kontrolek ──
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)] private static extern int SetPreferredAppMode(int mode);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr h, string? sub, string? id);
    [DllImport("uxtheme.dll", EntryPoint = "#136")] private static extern void FlushMenuThemes();

    /// <summary>Wołane raz na starcie – pozwala kontrolkom (lista, scrollbary) rysować się w ciemnym motywie.</summary>
    public static void InitProcess()
    {
        // 1=AllowDark, 2=ForceDark, 3=ForceLight – w jasnym wymuszamy jasny, żeby systemowe
        // elementy (paski przewijania, menu) nie zostawały ciemne po przełączeniu z ciemnego
        try { SetPreferredAppMode(IsDark ? 2 : 3); FlushMenuThemes(); } catch { }
    }

    /// <summary>Zmiana motywu w trakcie działania: przemalowuje wszystkie otwarte okna, bez restartu.</summary>
    public static void Switch(Form owner)
    {
        InitProcess();
        var forms = Application.OpenForms.Cast<Form>().ToList();
        if (!forms.Contains(owner)) forms.Add(owner);
        foreach (var f in forms)
        {
            try { Apply(f); } catch { }
        }
    }

    private static void TitleBar(Form f, bool dark)
    {
        try { int v = dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch { }
    }

    /// <summary>Podpina motyw do okna (na Load i przy zmianie motywu).</summary>
    public static void Hook(Form f)
    {
        f.Load += (_, _) => Apply(f);
        if (f.IsHandleCreated && f.Visible) Apply(f);
    }

    public static void Apply(Form f)
    {
        bool dark = IsDark;
        if (f.IsHandleCreated) TitleBar(f, dark);
        f.BackColor = Bg;
        f.ForeColor = Text;
        foreach (Control c in f.Controls) Style(c, dark);
        if (f.ContextMenuStrip != null) StyleMenu(f.ContextMenuStrip, dark);
        f.Invalidate(true);
    }

    private static void Style(Control c, bool dark)
    {
        switch (c)
        {
            case ToolStrip ts: // MenuStrip, StatusStrip i pasek narzędzi
                StyleMenu(ts, dark);
                break;
            case ListView lv:
                lv.BackColor = Surface; lv.ForeColor = Text;
                try { SetWindowTheme(lv.Handle, dark ? "DarkMode_Explorer" : "Explorer", null); } catch { }
                break;
            case TextBox tb:
                tb.BackColor = Surface; tb.ForeColor = Text;
                tb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case PakerButton pb: pb.ForeColor = Text; pb.BackColor = Bg; break; // rysuje się sam
            case Button bt:
                bt.ForeColor = Text;
                bt.BackColor = Button;
                bt.FlatStyle = FlatStyle.Flat;
                bt.FlatAppearance.BorderColor = Border;
                bt.FlatAppearance.MouseOverBackColor = Hover;
                break;
            case CheckBox cb: cb.ForeColor = Text; cb.BackColor = Color.Transparent; break;
            case RadioButton rb: rb.ForeColor = Text; rb.BackColor = Color.Transparent; break;
            case LinkLabel ll: ll.ForeColor = Text; ll.LinkColor = AccentText; ll.BackColor = Color.Transparent; break;
            case Label lbl:
                // zachowaj „przygaszone” etykiety jako subtelniejsze
                bool muted = lbl.ForeColor == Color.DimGray || lbl.ForeColor == Color.Gray || lbl.ForeColor == DarkSubText || lbl.ForeColor == LightSubText;
                lbl.ForeColor = muted ? SubText : Text;
                lbl.BackColor = Color.Transparent;
                break;
            case Panel pn:
                pn.BackColor = pn.BackColor == SystemColors.Window || pn.BackColor == DarkCard || pn.BackColor == LightCard ? Surface : Bg;
                break;
            case PictureBox:
                break; // obrazek zostaje
            default:
                c.BackColor = Bg; c.ForeColor = Text; break;
        }
        if (c.ContextMenuStrip != null) StyleMenu(c.ContextMenuStrip, dark);
        if (c.Controls.Count > 0)
            foreach (Control ch in c.Controls) Style(ch, dark);
    }

    /// <summary>Paski i menu – zawsze własny renderer (także w jasnym), bo systemowy rysuje się
    /// motywem Windows i po przełączeniu potrafi zostawić ciemne separatory/podświetlenia.</summary>
    private static void StyleMenu(ToolStrip ts, bool dark)
    {
        ts.Renderer = dark ? DarkRenderer : LightRenderer;
        ts.BackColor = Bg;
        ts.ForeColor = Text;
        foreach (ToolStripItem item in ts.Items) StyleItem(item, dark);
    }

    private static void StyleItem(ToolStripItem item, bool dark)
    {
        // kolor tekstu pozycje dziedziczą z paska/listy rozwijanej (własnych kolorów nie ruszamy)
        if (item is ToolStripDropDownItem dd && dd.HasDropDownItems)
        {
            dd.DropDown.Renderer = dark ? DarkRenderer : LightRenderer;
            dd.DropDown.BackColor = Surface;
            dd.DropDown.ForeColor = Text;
            foreach (ToolStripItem ch in dd.DropDownItems) StyleItem(ch, dark);
        }
    }

    private static readonly ToolStripRenderer DarkRenderer = new DarkMenuRenderer();
    private static readonly ToolStripRenderer LightRenderer = new ToolStripProfessionalRenderer(new LightColors()) { RoundedEdges = false };

    /// <summary>Jasne paski w stylu Eksploratora Windows (cienkie separatory, jasnopomarańczowe podświetlenie).</summary>
    private sealed class LightColors : ProfessionalColorTable
    {
        private static readonly Color Hov = Color.FromArgb(255, 241, 230);
        private static readonly Color HovBorder = Color.FromArgb(253, 186, 116);
        private static readonly Color Press = Color.FromArgb(255, 232, 214);
        private static readonly Color Sep = LightLine;
        public LightColors() { UseSystemColors = false; }
        public override Color ToolStripGradientBegin => LightBg;
        public override Color ToolStripGradientMiddle => LightBg;
        public override Color ToolStripGradientEnd => LightBg;
        public override Color ToolStripBorder => LightBg;
        public override Color ToolStripDropDownBackground => LightCard;
        public override Color ImageMarginGradientBegin => LightCard;
        public override Color ImageMarginGradientMiddle => LightCard;
        public override Color ImageMarginGradientEnd => LightCard;
        public override Color MenuStripGradientBegin => LightBg;
        public override Color MenuStripGradientEnd => LightBg;
        public override Color MenuItemSelected => Hov;
        public override Color MenuItemSelectedGradientBegin => Hov;
        public override Color MenuItemSelectedGradientEnd => Hov;
        public override Color MenuItemPressedGradientBegin => LightCard;
        public override Color MenuItemPressedGradientEnd => LightCard;
        public override Color MenuItemBorder => HovBorder;
        public override Color MenuBorder => LightLine;
        public override Color ButtonSelectedHighlight => Hov;
        public override Color ButtonSelectedGradientBegin => Hov;
        public override Color ButtonSelectedGradientMiddle => Hov;
        public override Color ButtonSelectedGradientEnd => Hov;
        public override Color ButtonSelectedBorder => HovBorder;
        public override Color ButtonPressedGradientBegin => Press;
        public override Color ButtonPressedGradientMiddle => Press;
        public override Color ButtonPressedGradientEnd => Press;
        public override Color ButtonPressedBorder => HovBorder;
        public override Color ButtonCheckedGradientBegin => Press;
        public override Color ButtonCheckedGradientMiddle => Press;
        public override Color ButtonCheckedGradientEnd => Press;
        public override Color CheckBackground => Press;
        public override Color CheckSelectedBackground => Press;
        public override Color CheckPressedBackground => Press;
        public override Color SeparatorDark => Sep;
        public override Color SeparatorLight => LightBg;
        public override Color StatusStripGradientBegin => LightBg;
        public override Color StatusStripGradientEnd => LightBg;
    }

    /// <summary>Ciemne menu/paski – wymusza też jasny kolor tekstu i strzałek (tabela kolorów tego nie obejmuje).</summary>
    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        /// <summary>Krawędź paska: systemowa jest biała i w ciemnym motywie odcina się od okna.</summary>
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(DarkLine);
            if (e.ToolStrip.IsDropDown) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            else e.Graphics.DrawLine(pen, 0, e.ToolStrip is StatusStrip ? 0 : e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip is StatusStrip ? 0 : e.ToolStrip.Height - 1);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? DarkText : Color.FromArgb(139, 151, 173);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = DarkText;
            base.OnRenderArrow(e);
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Bg0 = DarkBg;
        private static readonly Color Hov = DarkCard2;
        private static readonly Color Sel = DarkLine;
        private static readonly Color Bord = DarkLine;
        public override Color ToolStripGradientBegin => Bg0;
        public override Color ToolStripGradientMiddle => Bg0;
        public override Color ToolStripGradientEnd => Bg0;
        public override Color ToolStripDropDownBackground => DarkCard;
        public override Color ImageMarginGradientBegin => DarkCard;
        public override Color ImageMarginGradientMiddle => DarkCard;
        public override Color ImageMarginGradientEnd => DarkCard;
        public override Color MenuStripGradientBegin => Bg0;
        public override Color MenuStripGradientEnd => Bg0;
        public override Color MenuItemSelected => Sel;
        public override Color MenuItemSelectedGradientBegin => Sel;
        public override Color MenuItemSelectedGradientEnd => Sel;
        public override Color MenuItemPressedGradientBegin => Bg0;
        public override Color MenuItemPressedGradientEnd => Bg0;
        public override Color MenuItemBorder => Bord;
        public override Color MenuBorder => Bord;
        public override Color ButtonSelectedHighlight => Hov;
        public override Color ButtonSelectedGradientBegin => Hov;
        public override Color ButtonSelectedGradientEnd => Hov;
        public override Color ButtonSelectedBorder => Bord;
        public override Color ButtonPressedGradientBegin => Sel;
        public override Color ButtonPressedGradientEnd => Sel;
        public override Color SeparatorDark => Bord;
        public override Color SeparatorLight => Bord;
        public override Color StatusStripGradientBegin => Bg0;
        public override Color StatusStripGradientEnd => Bg0;
    }
}
