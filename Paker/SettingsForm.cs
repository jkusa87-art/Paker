using Paker.Core;

namespace Paker;

/// <summary>Standardowe okno ustawień Paker: zakładka „Ustawienia” (tryb i język) i „Ustawienia programu”. Zmiany działają od razu.</summary>
internal sealed class SettingsForm : Form
{
    public SettingsForm(string language, Action<Theme.Mode> onTheme, Action<string> onLanguage, Action<bool> onSimple)
    {
        Text = L.T("Ustawienia"); Font = new Font("Segoe UI", 9f); AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false; ShowIcon = false; KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var shell = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(14, 10, 14, 14), Dock = DockStyle.Fill };
        Controls.Add(shell);
        var tabs = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        var general = General(language, onTheme, onLanguage); var own = Own(onSimple);
        var pages = new Control[] { general, own }; var heads = new List<PakerTab>();
        void Show(int n) { SuspendLayout(); for (int k = 0; k < 2; k++) { pages[k].Visible = k == n; heads[k].Selected = k == n; heads[k].Invalidate(); } ResumeLayout(true); }
        foreach (var name in new[] { L.T("Ustawienia"), L.T("Ustawienia programu") })
        {
            int n = heads.Count; var h = new PakerTab { Text = name, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0), AccessibleRole = AccessibleRole.PageTab };
            h.Click += (_, _) => Show(n); heads.Add(h); tabs.Controls.Add(h);
        }
        shell.Controls.Add(tabs); shell.Controls.Add(general); shell.Controls.Add(own); Show(0);
        Load += (_, _) => { var a = general.GetPreferredSize(Size.Empty); var b = own.GetPreferredSize(Size.Empty); general.MinimumSize = own.MinimumSize = new Size(Math.Max(a.Width, b.Width), Math.Max(a.Height, b.Height)); }; // okno nie skacze przy zmianie zakładki
        Theme.Hook(this);
    }

    private Control General(string language, Action<Theme.Mode> onTheme, Action<string> onLanguage)
    {
        var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 6, Margin = new Padding(0) };
        for (int i = 0; i < 6; i++) p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
        List<PakerButton> Group(IEnumerable<PakerButton> items, int per, int row, int chosen, Action<int> pick)
        {
            var l = items.ToList();
            for (int k = 0; k < l.Count; k++)
            {
                int n = k; var b = l[k]; b.Selected = k == chosen; b.Dock = DockStyle.Fill; b.Height = LogicalToDeviceUnits(per == 3 ? 44 : 36); b.Margin = new Padding(3);
                b.Click += (_, _) => { for (int q = 0; q < l.Count; q++) { l[q].Selected = q == n; l[q].Invalidate(); } pick(n); };
                p.Controls.Add(b, k % per * (6 / per), row + k / per); p.SetColumnSpan(b, 6 / per);
            }
            return l;
        }
        var modes = new[] { (Theme.Mode.System, "auto", L.T("System")), (Theme.Mode.Light, "light", L.T("Jasny")), (Theme.Mode.Dark, "dark", L.T("Ciemny")) };
        List<PakerButton>? themes = null;
        void Icons() { for (int k = 0; k < 3; k++) { themes![k].Picture = PakerFlags.ThemeIcon(modes[k].Item2, 44, Theme.Text); themes[k].Invalidate(); } }
        themes = Group(modes.Select(m => new PakerButton { Text = m.Item3 }), 3, 0, Array.FindIndex(modes, m => m.Item1 == Theme.Current), k => { onTheme(modes[k].Item1); Icons(); Invalidate(true); });
        Icons();
        var head = new Label { Text = L.T("Język"), AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 12, 0, 4) };
        p.Controls.Add(head, 0, 1); p.SetColumnSpan(head, 6);
        var codes = new[] { ("auto", L.T("Język systemu")) }.Concat(L.Languages.Select(x => (x.Code, x.Name))).ToList();
        Group(codes.Select(c => new PakerButton { Text = c.Item2, Picture = PakerFlags.Circle(c.Item1, 44, Theme.SubText, Theme.Text) }), 2, 2, Math.Max(0, codes.FindIndex(c => c.Item1 == language)), k => onLanguage(codes[k].Item1));
        var how = new PakerButton { Text = L.T("Jak to działa"), Dock = DockStyle.Fill, Height = LogicalToDeviceUnits(36), Margin = new Padding(3, 12, 3, 0) };
        how.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo($"https://pakersoft.com/pomoc/?app=paker&lang={L.Language}&theme={(Theme.IsDark ? "dark" : "light")}") { UseShellExecute = true }); } catch { } };
        p.Controls.Add(how, 0, 11); p.SetColumnSpan(how, 6);
        var site = new LinkLabel { Text = L.T("Strona programu"), AutoSize = true, Margin = new Padding(3, 12, 0, 0) };
        site.LinkClicked += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://pakersoft.com/") { UseShellExecute = true }); } catch { } };
        p.Controls.Add(site, 0, 12); p.SetColumnSpan(site, 6);
        return p;
    }

    private Control Own(Action<bool> onSimple)
    {
        var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = new Padding(0), Visible = false };
        void Check(string text, bool on, Action<bool> set) { var c = new CheckBox { Text = text, Checked = on, AutoSize = true, Margin = new Padding(3, 5, 3, 5) }; c.CheckedChanged += (_, _) => set(c.Checked); p.Controls.Add(c); }
        Check(L.T("Prosty widok (większe przyciski)"), Settings.SimpleView, onSimple);
        Check(L.T("Powiadamiaj po zakończeniu długich operacji"), Settings.NotifyOnDone, v => Settings.NotifyOnDone = v);
        if (!AppEnv.IsPackaged)
        {
            Check(L.T("Sprawdzaj aktualizacje automatycznie"), Updater.AutoCheck, v => Updater.AutoCheck = v);
            var b = new PakerButton { Text = L.T("Ustawienia integracji z Windows…"), AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
            b.Click += (_, _) => { using var f = new IntegrationForm(); f.ShowDialog(this); };
            p.Controls.Add(b);
        }
        return p;
    }
}
