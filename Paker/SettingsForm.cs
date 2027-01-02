using Paker.Core;

namespace Paker;

/// <summary>Ustawienia programu (wygląd i język są w menu pod kołem zębatym, patrz PakerMenu). Zmiany działają od razu.</summary>
internal sealed class SettingsForm : Form
{
    public SettingsForm(Action<bool> onSimple)
    {
        Text = L.T("Ustawienia programu"); Font = new Font("Segoe UI", 9f); AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false; ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var shell = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(14, 12, 14, 14), Dock = DockStyle.Fill };
        Controls.Add(shell); shell.Controls.Add(Own(onSimple));
        var ok = new PakerButton { Text = "OK", Primary = true, AutoSize = true, MinimumSize = new Size(90, 0), Anchor = AnchorStyles.Right, Margin = new Padding(3, 12, 3, 0), DialogResult = DialogResult.OK };
        shell.Controls.Add(ok); AcceptButton = ok; CancelButton = ok;
        Theme.Hook(this);
    }

    private Control Own(Action<bool> onSimple)
    {
        var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = new Padding(0) };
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
