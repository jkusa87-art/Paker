using Paker.Core;

namespace Paker;

/// <summary>Okno „Dodaj do archiwum”.</summary>
internal sealed class CreateArchiveForm : Form
{
    private static readonly OutputFormat[] Formats =
        { OutputFormat.Zip, OutputFormat.SevenZip, OutputFormat.TarGz, OutputFormat.TarBz2, OutputFormat.Tar, OutputFormat.GZip };

    private static readonly (string label, int level)[] Levels =
    {
        (L.T("Bez kompresji (najszybciej)"), 0), (L.T("Najszybsza"), 1), (L.T("Szybka"), 3), (L.T("Normalna"), 5), (L.T("Maksymalna"), 7), (L.T("Ultra (najmniejszy plik)"), 9)
    };

    private readonly IReadOnlyList<string> _sources;
    private readonly TextBox _name, _pass, _pass2;
    private readonly ComboBox _format, _level;
    private readonly CheckBox _contentsOnly, _showPass, _openAfter;
    private readonly Label _passInfo, _commentLabel;
    private readonly TextBox _comment;

    public string ArchivePath => _name.Text.Trim();
    public CreateOptions Options => new()
    {
        Format = Formats[_format.SelectedIndex],
        Level = Levels[_level.SelectedIndex].level,
        ContentsOnly = _contentsOnly.Enabled && _contentsOnly.Checked,
        Password = _pass.Enabled && _pass.Text.Length > 0 ? _pass.Text : null,
        Comment = _comment.Enabled && _comment.Text.Trim().Length > 0 ? _comment.Text.Trim() : null,
    };
    public bool OpenAfter => _openAfter.Checked;

    public CreateArchiveForm(IReadOnlyList<string> sources, OutputFormat format = OutputFormat.Zip)
    {
        _sources = sources;
        Text = L.T("Dodaj do archiwum – ") + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(580, 560);
        ShowInTaskbar = true;

        int y = 14;
        var what = sources.Count == 1 ? L.F("„{0}”", Path.GetFileName(sources[0].TrimEnd('\\', '/'))) : L.F("{0} elementów", sources.Count);
        Controls.Add(new Label { Text = L.F("Pakowane: {0}", what), Location = new Point(16, y), Size = new Size(548, 20), AutoEllipsis = true, ForeColor = Color.DimGray });
        y += 28;

        Controls.Add(new Label { Text = L.T("Nazwa archiwum:"), Location = new Point(16, y), AutoSize = true });
        y += 22;
        _name = new TextBox { Location = new Point(16, y), Width = 450 };
        var browse = new Button { Text = L.T("Przeglądaj…"), Location = new Point(472, y - 2), Size = new Size(92, 28) };
        browse.Click += (_, _) => Browse();
        Controls.AddRange(new Control[] { _name, browse });
        y += 40;

        Controls.Add(new Label { Text = L.T("Format:"), Location = new Point(16, y), AutoSize = true });
        Controls.Add(new Label { Text = L.T("Stopień kompresji:"), Location = new Point(300, y), AutoSize = true });
        y += 22;
        _format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(16, y), Width = 264 };
        foreach (var f in Formats) _format.Items.Add(OutputFormats.DisplayName(f));
        _level = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(300, y), Width = 264 };
        foreach (var l in Levels) _level.Items.Add(l.label);
        _level.SelectedIndex = 3;
        Controls.AddRange(new Control[] { _format, _level });
        y += 40;

        bool singleDir = sources.Count == 1 && Directory.Exists(sources[0]);
        _contentsOnly = new CheckBox
        {
            Text = L.T("Pakuj tylko zawartość folderu (bez folderu nadrzędnego w archiwum)"),
            Location = new Point(16, y), AutoSize = false, Size = new Size(548, 40), Enabled = singleDir
        };
        Controls.Add(_contentsOnly);
        y += 46;

        var grp = new GroupBox { Text = L.T("Szyfrowanie (ZIP: AES-256)"), Location = new Point(16, y), Size = new Size(548, 170) };
        _pass = new TextBox { Location = new Point(14, 46), Width = 250, UseSystemPasswordChar = true };
        _pass2 = new TextBox { Location = new Point(282, 46), Width = 250, UseSystemPasswordChar = true };
        _showPass = new CheckBox { Text = L.T("Pokaż hasło"), Location = new Point(14, 80), AutoSize = true };
        _showPass.CheckedChanged += (_, _) => { _pass.UseSystemPasswordChar = _pass2.UseSystemPasswordChar = !_showPass.Checked; _pass2.Enabled = !_showPass.Checked && _pass.Enabled; };
        _passInfo = new Label { Location = new Point(14, 106), Size = new Size(520, 54), ForeColor = Color.DimGray };
        grp.Controls.AddRange(new Control[]
        {
            new Label { Text = L.T("Hasło:"), Location = new Point(14, 24), AutoSize = true },
            new Label { Text = L.T("Powtórz hasło:"), Location = new Point(282, 24), AutoSize = true },
            _pass, _pass2, _showPass, _passInfo
        });
        Controls.Add(grp);
        y += 182;

        _commentLabel = new Label { Text = L.T("Opis archiwum (opcjonalnie, tylko ZIP):"), Location = new Point(16, y), AutoSize = true };
        y += 22;
        _comment = new TextBox { Location = new Point(16, y), Size = new Size(548, 48), Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, MaxLength = 20000 };
        Controls.AddRange(new Control[] { _commentLabel, _comment });
        y += 58;

        _openAfter = new CheckBox { Text = L.T("Pokaż archiwum w Eksploratorze po spakowaniu"), Location = new Point(16, y), AutoSize = true };
        Controls.Add(_openAfter);

        var ok = new Button { Text = L.T("Pakuj"), Location = new Point(372, 514), Size = new Size(92, 32) };
        var cancel = new Button { Text = L.T("Anuluj"), DialogResult = DialogResult.Cancel, Location = new Point(472, 514), Size = new Size(92, 32) };
        ok.Click += (_, _) => Validate(ok);
        Controls.AddRange(new Control[] { ok, cancel });
        AcceptButton = ok; CancelButton = cancel;

        // Dopasuj okno do zawartości (przy większej czcionce/skalowaniu nic się nie ucina)
        Load += (_, _) =>
        {
            int w = 0, h = 0;
            foreach (Control c in Controls) { w = Math.Max(w, c.Right); h = Math.Max(h, c.Bottom); }
            ClientSize = new Size(Math.Max(ClientSize.Width, w + 16), Math.Max(ClientSize.Height, h + 16));
        };
        _format.SelectedIndexChanged += (_, _) => FormatChanged();
        _name.Text = SuggestName(sources, format);
        _format.SelectedIndex = Array.IndexOf(Formats, format) is var i and >= 0 ? i : 0;
        Theme.Hook(this);
    }

    /// <summary>Folder, w którym ma powstać archiwum (np. folder, nad którym puszczono pliki prawym przyciskiem); null = obok plików.</summary>
    public static string? DestinationFolder { get; set; }

    public static string SuggestName(IReadOnlyList<string> sources, OutputFormat format)
    {
        var first = Path.GetFullPath(sources[0]).TrimEnd('\\', '/');
        var dir = Path.GetDirectoryName(first) ?? first;
        string baseName;
        if (sources.Count == 1)
            baseName = Directory.Exists(first) ? Path.GetFileName(first) : Path.GetFileNameWithoutExtension(first);
        else
            baseName = Path.GetFileName(dir) is { Length: > 0 } d ? d : L.T("Archiwum");
        if (format == OutputFormat.GZip && sources.Count == 1 && File.Exists(first)) baseName = Path.GetFileName(first);
        return Path.Combine(DestinationFolder ?? dir, baseName + OutputFormats.Extension(format));
    }

    private static string StripKnownExt(string path)
    {
        foreach (var e in new[] { ".tar.gz", ".tar.bz2", ".zip", ".7z", ".tar", ".gz" })
            if (path.EndsWith(e, StringComparison.OrdinalIgnoreCase)) return path[..^e.Length];
        return path;
    }

    private void FormatChanged()
    {
        var f = Formats[_format.SelectedIndex];
        if (_name.Text.Length > 0) _name.Text = StripKnownExt(_name.Text) + OutputFormats.Extension(f);
        bool zip = f == OutputFormat.Zip;
        _pass.Enabled = zip;
        _pass2.Enabled = zip && !_showPass.Checked;
        _showPass.Enabled = zip;
        _passInfo.Text = zip
            ? L.T("Archiwum z hasłem otworzysz Pakerem, 7-Zipem, WinRARem i Bandizipem. Wbudowany w Windows podgląd ZIP nie obsługuje szyfrowania AES.")
            : L.T("Szyfrowanie hasłem jest dostępne tylko dla formatu ZIP.");
        _level.Enabled = f != OutputFormat.Tar;
        _comment.Enabled = zip;
        _commentLabel.Enabled = zip;
    }

    private void Browse()
    {
        var f = Formats[_format.SelectedIndex];
        using var d = new SaveFileDialog
        {
            FileName = Path.GetFileName(_name.Text),
            InitialDirectory = Path.GetDirectoryName(_name.Text) ?? "",
            Filter = $"{OutputFormats.DisplayName(f)}|*{OutputFormats.Extension(f)}|" + L.T("Wszystkie pliki") + "|*.*",
            OverwritePrompt = false,
        };
        if (d.ShowDialog(this) == DialogResult.OK) _name.Text = d.FileName;
    }

    private void Validate(Button ok)
    {
        if (string.IsNullOrWhiteSpace(_name.Text)) { Ui.Error(this, L.T("Podaj nazwę archiwum.")); return; }
        try { _name.Text = Path.GetFullPath(_name.Text.Trim()); }
        catch { Ui.Error(this, L.T("Nieprawidłowa nazwa pliku.")); return; }
        if (_pass.Enabled && _pass.Text.Length > 0 && !_showPass.Checked && _pass.Text != _pass2.Text)
        { Ui.Error(this, L.T("Hasła się różnią.")); return; }
        if (Formats[_format.SelectedIndex] == OutputFormat.GZip && (_sources.Count != 1 || !File.Exists(_sources[0])))
        { Ui.Error(this, L.T("Format GZ mieści tylko jeden plik. Wybierz ZIP, 7z albo TAR.GZ.")); return; }
        if (File.Exists(_name.Text) && !Ui.Confirm(this, L.F("Plik „{0}” już istnieje. Zastąpić go?", Path.GetFileName(_name.Text)))) return;
        DialogResult = DialogResult.OK;
    }

    /// <summary>Pokazuje okno i pakuje. Zwraca ścieżkę archiwum lub null.</summary>
    public static string? ShowAndCreate(IWin32Window? owner, IReadOnlyList<string> sources, OutputFormat format = OutputFormat.Zip)
    {
        using var f = new CreateArchiveForm(sources, format);
        if (owner == null) f.StartPosition = FormStartPosition.CenterScreen;
        if ((owner == null ? f.ShowDialog() : f.ShowDialog(owner)) != DialogResult.OK) return null;
        var dest = f.ArchivePath;
        var opts = f.Options;
        var ok = Ui.Run(owner, L.T("Pakowanie"), (pf, p, ct) => ArchiveService.Create(dest, sources, opts, p, ct));
        if (ok && f.OpenAfter) Ui.OpenInExplorer(dest);
        return ok ? dest : null;
    }

    /// <summary>Szybkie pakowanie bez pytań (z menu kontekstowego).</summary>
    public static string? QuickCreate(IReadOnlyList<string> sources, OutputFormat format)
    {
        var dest = SuggestName(sources, format);
        if (File.Exists(dest))
        {
            var dir = Path.GetDirectoryName(dest)!;
            var name = Path.GetFileName(dest)[..^OutputFormats.Extension(format).Length];
            for (int i = 2; File.Exists(dest); i++) dest = Path.Combine(dir, $"{name} ({i}){OutputFormats.Extension(format)}");
        }
        var opts = new CreateOptions { Format = format, Level = 5 };
        return Ui.Run(null, L.T("Pakowanie"), (pf, p, ct) => ArchiveService.Create(dest, sources, opts, p, ct)) ? dest : null;
    }
}
