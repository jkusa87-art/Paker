using Paker.Core;

namespace Paker;

/// <summary>
/// Kreator pierwszego uruchomienia – jeden ekran: język, wygląd (jasny/ciemny) i ustawienie Pakera
/// jako domyślnego programu dla archiwów. Dzięki temu nawet mniej zaawansowany użytkownik ma wszystko
/// od razu gotowe, bez szukania w menu.
/// </summary>
internal sealed class FirstRunForm : Form
{
    private readonly ComboBox _lang;
    private readonly RadioButton _light, _dark, _system;
    private readonly CheckBox _default;
    private readonly string[] _codes;

    public string LangCode => _codes[Math.Max(0, _lang.SelectedIndex)];
    public Theme.Mode ThemeMode => _dark.Checked ? Theme.Mode.Dark : _light.Checked ? Theme.Mode.Light : Theme.Mode.System;
    public bool SetDefault => _default.Visible && _default.Checked;

    private FirstRunForm(string currentLang)
    {
        Text = L.T("Witamy w Pakerze");
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(520, AppEnv.IsPackaged ? 290 : 380);

        int logoPx = 64;
        var logo = new PictureBox { Image = Ui.Logo(logoPx), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(logoPx, logoPx), Location = new Point(20, 18) };
        var hello = new Label
        {
            Text = L.T("Dzień dobry! Ustawmy Pakera w kilka sekund."),
            AutoSize = true, MaximumSize = new Size(390, 0), Margin = new Padding(0, 0, 0, 4), Font = new Font("Segoe UI Semibold", 12f)
        };
        var sub = new Label
        {
            Text = L.T("Wszystko zmienisz później w menu Narzędzia i Wygląd."),
            AutoSize = true, MaximumSize = new Size(390, 0), Margin = new Padding(0), ForeColor = Color.Gray
        };

        var head = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            Location = new Point(96, 14), Size = new Size(400, 90)
        };
        head.Controls.Add(hello); head.Controls.Add(sub);

        // ── język ──
        var langLbl = new Label { Text = L.T("Język:"), Location = new Point(20, 124), AutoSize = true };
        _lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(150, 120), Width = 350 };
        var codes = new List<string> { "auto" };
        _lang.Items.Add(L.T("Automatycznie (język systemu)"));
        foreach (var (code, name) in L.Languages) { codes.Add(code); _lang.Items.Add(name); }
        _codes = codes.ToArray();
        _lang.SelectedIndex = Math.Max(0, Array.IndexOf(_codes, currentLang));

        // ── wygląd ──
        var themeLbl = new Label { Text = L.T("Wygląd:"), Location = new Point(20, 168), AutoSize = true };
        _light = new RadioButton { Text = L.T("Jasny"), AutoSize = true, Margin = new Padding(0, 0, 18, 0) };
        _dark = new RadioButton { Text = L.T("Ciemny"), AutoSize = true, Margin = new Padding(0, 0, 18, 0) };
        _system = new RadioButton { Text = L.T("Jak system"), AutoSize = true, Margin = new Padding(0, 0, 4, 0) };
        var themeRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Location = new Point(150, 164) };
        themeRow.Controls.AddRange(new Control[] { _light, _dark, _system });
        switch (Theme.Current)
        {
            case Theme.Mode.Light: _light.Checked = true; break;
            case Theme.Mode.Dark: _dark.Checked = true; break;
            default: _system.Checked = true; break;
        }

        // ── domyślny program ──
        _default = new CheckBox
        {
            Text = L.T("Ustaw Paker jako domyślny program dla archiwów (.zip, .rar, .7z)"),
            Location = new Point(20, 212), Size = new Size(480, 56), AutoSize = false, Checked = true,
            Visible = !AppEnv.IsPackaged
        };

        var ok = new Button { Text = L.T("Gotowe"), DialogResult = DialogResult.OK, Size = new Size(120, 34), Location = new Point(ClientSize.Width - 258, ClientSize.Height - 48) };
        var skip = new Button { Text = L.T("Pomiń"), DialogResult = DialogResult.Cancel, Size = new Size(120, 34), Location = new Point(ClientSize.Width - 130, ClientSize.Height - 48) };

        Controls.AddRange(new Control[] { logo, head, langLbl, _lang, themeLbl, themeRow, _default, ok, skip });
        AcceptButton = ok; CancelButton = skip;
        Theme.Hook(this);
    }

    /// <summary>
    /// Pokazuje kreator przy pierwszym uruchomieniu i stosuje wybory. Zwraca true, jeśli program
    /// został ponownie uruchomiony (bo zmieniono język) – wtedy wywołujący powinien zakończyć pracę.
    /// </summary>
    public static void MaybeShow(MainForm owner)
    {
        if (Settings.FirstRunDone) return;

        var currentLang = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Paker\Settings")?.GetValue("Language") as string ?? "auto";
        using var f = new FirstRunForm(currentLang);
        var result = f.ShowDialog(owner);
        Settings.FirstRunDone = true; // niezależnie od wyboru – nie pokazujemy drugi raz
        if (result != DialogResult.OK) return;

        // 1) wygląd – od razu
        if (f.ThemeMode != Theme.Current) { Theme.Current = f.ThemeMode; Theme.InitProcess(); Theme.Apply(owner); }

        // 2) domyślny program (tylko wersja z instalatorem – w MSIX robi to pakiet)
        if (f.SetDefault)
            try { ShellIntegration.ChooseDefaultFor(owner, new[] { ".zip", ".rar", ".7z" }); } catch { }

        // 3) język – jeśli zmieniony, zapis i restart (to jedyna rzecz wymagająca ponownego startu)
        bool langChanged = !string.Equals(f.LangCode, currentLang, StringComparison.OrdinalIgnoreCase);
        if (langChanged)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Paker\Settings"))
                k.SetValue("Language", f.LangCode);
            if (Ui.Confirm(owner, L.T("Język zostanie zmieniony po ponownym uruchomieniu Pakera. Uruchomić ponownie teraz?")))
            {
                Application.Restart();
                Environment.Exit(0);
            }
        }
    }
}
