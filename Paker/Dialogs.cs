using System.Diagnostics;
using System.Runtime.InteropServices;
using Paker.Core;

namespace Paker;

/// <summary>Okno postępu – uruchamia zadanie w tle, pozwala je anulować.</summary>
/// <summary>Jak zmieniają się mięśnie Pakera w trakcie operacji.</summary>
internal enum LiftMode { Steady, Grow, Shrink }

internal sealed class ProgressForm : Form
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<IProgress<ProgressInfo>, CancellationToken>? Work { get; set; }
    public Exception? Error { get; private set; }

    /// <summary>Jak długo trwała operacja.</summary>
    public TimeSpan Elapsed => _sw.Elapsed;
    /// <summary>True, jeśli w trakcie operacji użytkownik przełączył się na inny program (okno Pakera było w tle).</summary>
    public bool RanInBackground => _ranInBackground;
    private bool _ranInBackground;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    private void SampleForeground()
    {
        try { if (Opacity > 0 && IsHandleCreated && GetForegroundWindow() != Handle) _ranInBackground = true; }
        catch { }
    }

    private readonly CancellationTokenSource _cts = new();
    private readonly Label _title, _file, _stats;
    private readonly ProgressBar _bar;
    private readonly Button _cancel;
    private readonly string _baseTitle;
    private readonly Stopwatch _sw = new();
    private readonly PictureBox _lifter;
    private readonly Bitmap[][] _frames;
    private readonly LiftMode _liftMode;
    private int _level;
    private readonly System.Windows.Forms.Timer _anim = new();
    private int _frame;

    public ProgressForm(string title, bool indeterminate, LiftMode lift = LiftMode.Steady)
    {
        _baseTitle = title;
        _liftMode = lift;
        _level = 0; // animacja ma jeden poziom (6 klatek: pudełko się rozpakowuje)
        Text = title + " – " + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = true;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(640, 184);
        Padding = new Padding(16);

        _title = new Label { Text = title + "…", AutoSize = false, Dock = DockStyle.Top, Height = 26, Font = new Font("Segoe UI Semibold", 11f) };
        _file = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 22, AutoEllipsis = true, ForeColor = Color.DimGray };
        _bar = new ProgressBar { Dock = DockStyle.Top, Height = 22, Style = indeterminate ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous, MarqueeAnimationSpeed = 30 };
        _stats = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 24, ForeColor = Color.DimGray, Padding = new Padding(0, 4, 0, 0) };
        _cancel = new Button { Text = L.T("Anuluj"), Width = 100, Height = 30, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        _cancel.Click += (_, _) => { _cancel.Enabled = false; _cancel.Text = L.T("Anulowanie…"); _cts.Cancel(); };

        // animowane pudełko Pakera (6 klatek: zamknięte → rozpakowane)
        _frames = Ui.LiftFrames(LogicalToDeviceUnits(112));
        // Zoom: obrazek zawsze mieści się w polu (przy skalowaniu ekranu 125%/150% CenterImage obcinał sztangę po bokach)
        _lifter = new PictureBox { Dock = DockStyle.Left, Width = 128, SizeMode = PictureBoxSizeMode.Zoom };
        if (_frames.Length > 0)
        {
            _lifter.Image = _frames[_level][0];
            _anim.Interval = 150;
            _anim.Tick += (_, _) =>
            {
                SampleForeground();
                var f = _frames[_level];
                _frame = (_frame + 1) % f.Length;
                _lifter.Image = f[_frame];
                // krótkie przytrzymanie na zamkniętym i na otwartym pudełku
                _anim.Interval = _frame == 5 ? 450 : _frame == 0 ? 300 : 150;
            };
        }
        else _lifter.Visible = false;

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 36 };
        _cancel.Location = new Point(bottom.Width - _cancel.Width, 4);
        bottom.Controls.Add(_cancel);
        bottom.Resize += (_, _) => _cancel.Left = bottom.Width - _cancel.Width;

        Controls.Add(_stats);
        Controls.Add(_bar);
        Controls.Add(_file);
        Controls.Add(_title);
        Controls.Add(_lifter);
        Controls.Add(bottom);
        CancelButton = _cancel;
        FormClosed += (_, _) => { _anim.Stop(); _anim.Dispose(); _lifter.Image = null; foreach (var lv in _frames) foreach (var f in lv) f.Dispose(); };
        Theme.Hook(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (Owner == null) { StartPosition = FormStartPosition.CenterScreen; CenterToScreen(); }
        _sw.Start();
        if (_frames.Length > 0) _anim.Start();
        // Krótkie operacje nie migają oknem – pokazujemy je dopiero po chwili.
        Opacity = 0;
        var reveal = new System.Windows.Forms.Timer { Interval = 350 };
        reveal.Tick += (_, _) =>
        {
            reveal.Dispose();
            if (IsDisposed) return;
            Opacity = 1;
            Taskbar.SetState(Handle, _bar.Style == ProgressBarStyle.Marquee ? Taskbar.Indeterminate : Taskbar.Normal);
        };
        reveal.Start();
        var progress = new Progress<ProgressInfo>(Report);
        var token = _cts.Token;
        var work = Work!;
        Task.Run(() => work(progress, token)).ContinueWith(t =>
        {
            Error = t.Exception?.InnerException;
            if (Error is AggregateException ag) Error = ag.InnerException;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (Error == null && _liftMode == LiftMode.Grow && Opacity > 0 && _frames.Length > 0)
                    {
                        // gotowe: sztanga odłożona, Paker pręży wielkie muły – jak na ikonie
                        _anim.Stop();
                        _lifter.Image = Ui.Logo(LogicalToDeviceUnits(112));
                        _bar.Value = 100;
                        var done = new System.Windows.Forms.Timer { Interval = 700 };
                        done.Tick += (_, _) => { done.Dispose(); _finished = true; Close(); };
                        done.Start();
                        return;
                    }
                    _finished = true; Close();
                }));
            }
            catch { }
        });
    }

    private void Report(ProgressInfo p)
    {
        if (IsDisposed) return;
        SampleForeground();
        if (_bar.Style != ProgressBarStyle.Marquee && p.BytesTotal > 0)
        {
            _bar.Value = p.Percent;
            SetMuscles(p.Percent);
            Text = $"{p.Percent}% – {_baseTitle}";
            if (Opacity > 0) Taskbar.SetValue(Handle, p.Percent);
        }
        if (!string.IsNullOrEmpty(p.CurrentFile)) _file.Text = p.CurrentFile;
        var secs = Math.Max(0.5, _sw.Elapsed.TotalSeconds);
        var speed = p.BytesDone / secs;
        var eta = speed > 0 && p.BytesTotal > p.BytesDone ? TimeSpan.FromSeconds((p.BytesTotal - p.BytesDone) / speed) : TimeSpan.Zero;
        _stats.Text = L.F("{0} z {1} plików   •   {2} z {3}   •   {4}/s", p.FilesDone, p.FilesTotal, Ui.Size(p.BytesDone), Ui.Size(p.BytesTotal), Ui.Size((long)speed)) +
                      (eta.TotalSeconds >= 2 ? L.F("   •   pozostało ok. {0}", (eta.TotalHours >= 1 ? eta.ToString(@"h\:mm\:ss") : eta.ToString(@"m\:ss"))) : "");
    }

    /// <summary>Pakowanie: mięśnie rosną do końca. Wypakowywanie: maleją.</summary>
    private void SetMuscles(int percent)
    {
        if (_frames.Length == 0 || _liftMode == LiftMode.Steady) return;
        var x = Math.Clamp(percent, 0, 100) / 100.0;
        if (_liftMode == LiftMode.Shrink) x = 1 - x;
        var lvl = (int)Math.Round(x * (_frames.Length - 1));
        if (lvl != _level) { _level = lvl; _lifter.Image = _frames[_level][_frame]; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Zamknięcie krzyżykiem = anuluj; okno zamknie się samo po zatrzymaniu zadania.
        if (!_finished && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            _cts.Cancel();
            _cancel.Enabled = false;
            _cancel.Text = L.T("Anulowanie…");
        }
        base.OnFormClosing(e);
    }

    private bool _finished;

    protected override void Dispose(bool disposing) { if (disposing) _cts.Dispose(); base.Dispose(disposing); }
}

/// <summary>Pytanie o hasło.</summary>
internal sealed class PasswordForm : Form
{
    private readonly TextBox _box;

    private PasswordForm(string archiveName, bool wrong)
    {
        Text = L.T("Hasło – ") + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(420, 170);

        var lbl = new Label
        {
            Text = (wrong ? L.T("Hasło jest nieprawidłowe. Spróbuj ponownie.\n") : "") + L.F("Podaj hasło do archiwum „{0}”:", archiveName),
            Location = new Point(16, 14), Size = new Size(388, 40), ForeColor = wrong ? Color.Firebrick : SystemColors.ControlText
        };
        _box = new TextBox { Location = new Point(16, 60), Width = 388, UseSystemPasswordChar = true };
        var show = new CheckBox { Text = L.T("Pokaż hasło"), Location = new Point(16, 92), AutoSize = true };
        show.CheckedChanged += (_, _) => _box.UseSystemPasswordChar = !show.Checked;
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(218, 124), Size = new Size(90, 30) };
        var cancel = new Button { Text = L.T("Anuluj"), DialogResult = DialogResult.Cancel, Location = new Point(314, 124), Size = new Size(90, 30) };
        Controls.AddRange(new Control[] { lbl, _box, show, ok, cancel });
        AcceptButton = ok; CancelButton = cancel;
        Theme.Hook(this);
    }

    public static string? Ask(IWin32Window? owner, string archiveName, bool wrong)
    {
        using var f = new PasswordForm(archiveName, wrong);
        if (owner == null) f.StartPosition = FormStartPosition.CenterScreen;
        return (owner == null ? f.ShowDialog() : f.ShowDialog(owner)) == DialogResult.OK && f._box.Text.Length > 0 ? f._box.Text : null;
    }
}

/// <summary>Pytanie: plik już istnieje – co zrobić?</summary>
internal sealed class OverwriteForm : Form
{
    private OverwriteChoice _choice = OverwriteChoice.Cancel;

    private OverwriteForm(string path)
    {
        Text = L.T("Plik już istnieje – ") + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(520, 190);

        var fi = new FileInfo(path);
        var lbl = new Label
        {
            Location = new Point(16, 14), Size = new Size(488, 80), AutoEllipsis = true,
            Text = L.F("W folderze docelowym istnieje już plik:\n{0}\n\n", fi.Name) +
                   (fi.Exists ? L.F("Rozmiar: {0}, zmodyfikowano: {1:g}\n", Ui.Size(fi.Length), fi.LastWriteTime) : "") +
                   L.T("Czy zastąpić go plikiem z archiwum?")
        };
        Controls.Add(lbl);

        var buttons = new (string text, OverwriteChoice c)[]
        {
            (L.T("Tak"), OverwriteChoice.Yes), (L.T("Tak dla wszystkich"), OverwriteChoice.YesToAll), (L.T("Zmień nazwę"), OverwriteChoice.Rename),
            (L.T("Nie"), OverwriteChoice.No), (L.T("Nie dla wszystkich"), OverwriteChoice.NoToAll), (L.T("Anuluj"), OverwriteChoice.Cancel),
        };
        for (int i = 0; i < buttons.Length; i++)
        {
            var (text, c) = buttons[i];
            var b = new Button { Text = text, Size = new Size(156, 30), Location = new Point(16 + (i % 3) * 164, 104 + (i / 3) * 38) };
            b.Click += (_, _) => { _choice = c; DialogResult = DialogResult.OK; };
            Controls.Add(b);
            if (c == OverwriteChoice.Cancel) CancelButton = b;
        }
        Theme.Hook(this);
    }

    public static OverwriteChoice Ask(IWin32Window? owner, string path)
    {
        using var f = new OverwriteForm(path);
        f.ShowDialog(owner);
        return f._choice;
    }
}

/// <summary>Opcje wypakowywania: folder docelowy, nadpisywanie itp.</summary>
internal sealed class ExtractForm : Form
{
    private readonly TextBox _dest;
    private readonly CheckBox _keep, _open;
    private readonly ComboBox _mode;

    public string Destination => _dest.Text.Trim();
    public bool KeepFolders => _keep.Checked;
    public bool OpenAfter => _open.Checked;
    public OverwriteMode Mode => (OverwriteMode)_mode.SelectedIndex;

    public ExtractForm(string suggested, bool selectionOnly)
    {
        Text = (selectionOnly ? L.T("Wypakuj zaznaczone") : L.T("Wypakuj")) + " – " + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(560, 250);

        Controls.Add(new Label { Text = L.T("Folder docelowy (zostanie utworzony, jeśli nie istnieje):"), Location = new Point(16, 14), AutoSize = true });
        _dest = new TextBox { Text = suggested, Location = new Point(16, 38), Width = 430 };
        var browse = new Button { Text = L.T("Przeglądaj…"), Location = new Point(452, 36), Size = new Size(92, 28) };
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = Directory.Exists(_dest.Text) ? _dest.Text : Path.GetDirectoryName(_dest.Text) ?? "", ShowNewFolderButton = true, UseDescriptionForTitle = true, Description = L.T("Wybierz folder docelowy") };
            if (d.ShowDialog(this) == DialogResult.OK) _dest.Text = d.SelectedPath;
        };
        Controls.Add(new Label { Text = L.T("Gdy plik już istnieje:"), Location = new Point(16, 80), AutoSize = true });
        _mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(16, 102), Width = 260 };
        _mode.Items.AddRange(new object[] { L.T("Pytaj"), L.T("Zastępuj bez pytania"), L.T("Pomijaj istniejące"), L.T("Zmieniaj nazwę automatycznie") });
        _mode.SelectedIndex = 0;
        _keep = new CheckBox { Text = L.T("Zachowaj strukturę folderów"), Checked = true, Location = new Point(300, 104), AutoSize = true };
        _open = new CheckBox { Text = L.T("Otwórz folder po wypakowaniu"), Checked = true, Location = new Point(16, 146), AutoSize = true };
        var ok = new Button { Text = L.T("Wypakuj"), DialogResult = DialogResult.OK, Location = new Point(352, 200), Size = new Size(92, 32) };
        var cancel = new Button { Text = L.T("Anuluj"), DialogResult = DialogResult.Cancel, Location = new Point(452, 200), Size = new Size(92, 32) };
        Controls.AddRange(new Control[] { _dest, browse, _mode, _keep, _open, ok, cancel });
        AcceptButton = ok; CancelButton = cancel;
        Theme.Hook(this);
    }
}
