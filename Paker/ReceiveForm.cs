using System.Net;
using System.Runtime.InteropServices;
using Paker.Core;

namespace Paker;

/// <summary>
/// „Odbierz plik” – pobiera plik wysłany z telefonu (albo innego komputera) przez „Wyślij przez Paker”.
/// Kod pokazuje urządzenie wysyłające; tutaj się go wpisuje.
/// </summary>
internal sealed class ReceiveForm : Form
{
    private sealed record PeerItem(LanPeer Peer)
    {
        public override string ToString() => $"{Peer.Name}   ({Peer.EndPoint.Address}{(Peer.EndPoint.Port == LanProtocol.TcpPort ? "" : ":" + Peer.EndPoint.Port)})";
    }

    private readonly TextBox _dest, _manual, _code;
    private readonly ListBox _peers;
    private readonly Label _searching, _status;
    private readonly ProgressBar _bar;
    private readonly Button _get, _show, _close, _change;
    private readonly CancellationTokenSource _life = new();
    private CancellationTokenSource? _transfer;
    private bool _busy;
    private string? _lastFile;

    public static void Run(IWin32Window? owner, string? folder)
    {
        using var f = new ReceiveForm(folder);
        if (owner == null) { f.StartPosition = FormStartPosition.CenterScreen; f.ShowDialog(); }
        else f.ShowDialog(owner);
    }

    private ReceiveForm(string? folder)
    {
        Text = L.T("Odbierz plik przez Paker") + " – " + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(520, 480);
        // układ „płynny” (jak w oknie wysyłania): wiersze rosną razem z tekstem i skalą ekranu, nic nie jest ucinane
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        const int W = 488;

        Label Lbl(string text, int maxW = W, Padding? m = null) => new Label
        {
            Text = text, AutoSize = true, MaximumSize = new Size(maxW, 0), UseMnemonic = false,
            Anchor = AnchorStyles.Left, Margin = m ?? new Padding(0, 2, 8, 2),
        };
        FlowLayoutPanel Row(params Control[] items)
        {
            var r = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 4, 0, 4), Anchor = AnchorStyles.Left };
            r.Controls.AddRange(items);
            return r;
        }

        _peers = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 10f) };
        _searching = new Label
        {
            Text = L.T("Szukam urządzeń w sieci…"), Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.DimGray, UseMnemonic = false,
        };
        var peersBox = new Panel { Size = new Size(W, 96), Margin = new Padding(0, 2, 0, 2) };
        peersBox.Controls.Add(_peers);
        peersBox.Controls.Add(_searching);
        _searching.BringToFront();

        _manual = new TextBox { Width = 180, PlaceholderText = "192.168.1.20", Anchor = AnchorStyles.Left };
        _code = new TextBox
        {
            Width = 110, MaxLength = 3, TextAlign = HorizontalAlignment.Center,
            Font = new Font("Segoe UI", 22f, FontStyle.Bold), Anchor = AnchorStyles.Left,
        };
        _get = new Button { Text = L.T("Pobierz"), AutoSize = true, MinimumSize = new Size(132, 34), Anchor = AnchorStyles.Left };
        _dest = new TextBox { Width = 300, ReadOnly = true, Text = InitialFolder(folder), Anchor = AnchorStyles.Left };
        _change = new Button { Text = L.T("Zmień…"), AutoSize = true, MinimumSize = new Size(96, 28), Anchor = AnchorStyles.Left };
        _status = new Label { AutoSize = true, MaximumSize = new Size(W, 0), UseMnemonic = false, Margin = new Padding(0, 6, 0, 2), MinimumSize = new Size(W, 24) };
        _bar = new ProgressBar { Height = 14, Width = W, Maximum = 1000, Visible = false, Margin = new Padding(0, 4, 0, 4) };
        _show = new Button { Text = L.T("Pokaż w folderze"), AutoSize = true, MinimumSize = new Size(160, 32), Visible = false, Margin = new Padding(0, 0, 8, 0) };
        _close = new Button { Text = L.T("Zamknij"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(110, 32), Margin = new Padding(0) };
        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0), Width = W };
        buttons.Controls.Add(_close);
        buttons.Controls.Add(_show);

        var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(16, 14, 16, 16), Dock = DockStyle.Fill };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        void AddRow(Control c) { table.RowStyles.Add(new RowStyle(SizeType.AutoSize)); table.Controls.Add(c, 0, table.RowCount++); }
        table.RowCount = 0;
        AddRow(Lbl(L.T("Na drugim urządzeniu otwórz Pakera i wybierz wysyłanie pliku. Urządzenie pokaże kod – wybierz je z listy poniżej i wpisz tutaj ten kod."), W, new Padding(0, 0, 0, 8)));
        AddRow(Lbl(L.T("Urządzenia, które teraz wysyłają plik:")));
        AddRow(peersBox);
        AddRow(Row(Lbl(L.T("albo adres urządzenia:")), _manual));
        AddRow(Row(Lbl(L.T("Kod z urządzenia wysyłającego:")), _code, _get));
        AddRow(Row(Lbl(L.T("Zapisz w:")), _dest, _change));
        AddRow(_status);
        AddRow(_bar);
        AddRow(buttons);
        Controls.Add(table);
        AcceptButton = _get;
        CancelButton = _close;
        Theme.Hook(this);

        _code.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsAsciiDigit(e.KeyChar)) e.Handled = true; };
        _code.TextChanged += (_, _) =>
        {
            // trzecia cyfra + wybrane urządzenie = od razu pobieramy
            if (_code.Text.Length == 3 && !_busy && TargetEndPoint(out _, out _, quiet: true)) _ = Download();
        };
        _manual.TextChanged += (_, _) => { if (_manual.Text.Length > 0) _peers.ClearSelected(); };
        _peers.SelectedIndexChanged += (_, _) => { if (_peers.SelectedIndex >= 0) { _manual.Text = ""; _code.Focus(); } };
        _get.Click += (_, _) => _ = Download();
        _change.Click += (_, _) => ChangeFolder();
        _show.Click += (_, _) => { if (_lastFile != null) Ui.OpenInExplorer(_lastFile); };
        _close.Click += (_, _) => _transfer?.Cancel();
        Shown += (_, _) => { Activate(); _code.Focus(); _ = DiscoverLoop(); };
        FormClosing += (_, _) => { _life.Cancel(); _transfer?.Cancel(); };
    }

    // ───────── folder docelowy ─────────

    /// <summary>
    /// Folder kliknięty prawym przyciskiem („Odbierz tu przez Paker”), a w pozostałych przypadkach Pobrane\Paker
    /// (tworzony dopiero przy zapisie pierwszego pliku).
    /// </summary>
    private static string InitialFolder(string? folder)
    {
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) return Path.GetFullPath(folder);
        return Path.Combine(DownloadsFolder(), "Paker");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

    private static string DownloadsFolder()
    {
        try
        {
            if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0)
            {
                var s = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) return s;
            }
        }
        catch { }
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private void ChangeFolder()
    {
        using var d = new FolderBrowserDialog { SelectedPath = Directory.Exists(_dest.Text) ? _dest.Text : DownloadsFolder(), ShowNewFolderButton = true, UseDescriptionForTitle = true, Description = L.T("Gdzie zapisywać odebrane pliki?") };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _dest.Text = d.SelectedPath;
    }

    // ───────── wyszukiwanie ─────────

    private async Task DiscoverLoop()
    {
        var token = _life.Token;
        while (!token.IsCancellationRequested)
        {
            if (!_busy)
            {
                try
                {
                    var found = await LanReceiver.DiscoverAsync(TimeSpan.FromSeconds(2), token);
                    if (token.IsCancellationRequested) return;
                    UpdatePeers(found);
                }
                catch (OperationCanceledException) { return; }
                catch { }
            }
            try { await Task.Delay(1500, token); } catch { return; }
        }
    }

    private void UpdatePeers(List<LanPeer> found)
    {
        var selected = (_peers.SelectedItem as PeerItem)?.Peer.EndPoint.ToString();
        _peers.BeginUpdate();
        _peers.Items.Clear();
        foreach (var p in found) _peers.Items.Add(new PeerItem(p));
        // jedno urządzenie – zaznaczamy je od razu (zostaje tylko wpisać kod)
        int idx = found.FindIndex(p => p.EndPoint.ToString() == selected);
        if (idx < 0 && found.Count == 1 && _manual.Text.Length == 0) idx = 0;
        if (idx >= 0) _peers.SelectedIndex = idx;
        _peers.EndUpdate();
        _searching.Visible = found.Count == 0;
        _searching.Text = L.T("Nie widzę jeszcze żadnego urządzenia – szukam dalej…");
    }

    private bool TargetEndPoint(out IPEndPoint ep, out string name, bool quiet = false)
    {
        ep = null!; name = "";
        if (_manual.Text.Trim().Length > 0)
        {
            if (LanProtocol.TryParseEndPoint(_manual.Text, out ep)) { name = ep.Address.ToString(); return true; }
            if (!quiet) SetStatus(L.T("To nie jest poprawny adres IP (np. 192.168.1.10 albo 192.168.1.10:47322)."), true);
            return false;
        }
        if (_peers.SelectedItem is PeerItem pi) { ep = pi.Peer.EndPoint; name = pi.Peer.Name; return true; }
        if (!quiet) SetStatus(L.T("Wybierz urządzenie z listy albo wpisz jego adres."), true);
        return false;
    }

    private void SetStatus(string text, bool error = false, bool ok = false)
    {
        _status.Text = text;
        _status.ForeColor = error ? Color.Firebrick : ok ? Color.SeaGreen : (Theme.IsDark ? Theme.Text : SystemColors.ControlText);
    }

    // ───────── pobieranie ─────────

    private async Task Download()
    {
        if (_busy) return;
        if (!TargetEndPoint(out var ep, out var from)) return;
        var code = _code.Text.Trim();
        if (!LanProtocol.IsValidCode(code)) { SetStatus(L.T("Kod składa się z 3 cyfr."), true); _code.Focus(); return; }
        var dir = _dest.Text;
        try { Directory.CreateDirectory(dir); }
        catch (Exception ex) { SetStatus(L.T("Nie można utworzyć folderu docelowego:") + " " + ex.Message, true); return; }

        _busy = true;
        _transfer = CancellationTokenSource.CreateLinkedTokenSource(_life.Token);
        foreach (var c in new Control[] { _peers, _manual, _code, _get, _change }) c.Enabled = false;
        _show.Visible = false;
        _bar.Value = 0;
        SetStatus(L.F("Łączenie z {0}…", from));
        string? part = null, final = null;
        long total = 0;
        try
        {
            var progress = new Throttled(this, b =>
            {
                if (!_busy) return;
                _bar.Visible = true;
                _bar.Value = total == 0 ? 1000 : (int)Math.Clamp(b * 1000 / total, 0, 1000);
                SetStatus(L.F("Pobieranie: {0}… {1} z {2}", Path.GetFileName(final), Ui.Size(b), Ui.Size(total)));
            });
            var res = await Task.Run(() => LanReceiver.ReceiveAsync(ep, code, (name, size) =>
            {
                try
                {
                    var free = new DriveInfo(Path.GetPathRoot(dir)!).AvailableFreeSpace;
                    if (free < size + (16L << 20)) throw new IOException(L.F("Za mało miejsca na dysku (potrzeba {0}).", Ui.Size(size)));
                }
                catch (IOException) { throw; }
                catch { /* dysk sieciowy itp. – nie sprawdzamy */ }
                total = size;
                final = UniquePath(Path.Combine(dir, name));
                part = final + ".paker-part";
                return new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
            }, progress, _transfer.Token));

            switch (res.Status)
            {
                case LanReceiveStatus.Ok:
                    File.Move(part!, final = UniquePath(final!));
                    part = null;
                    _lastFile = final;
                    _bar.Value = 1000;
                    SetStatus(L.F("Odebrano: {0} ({1})", Path.GetFileName(final), Ui.Size(res.Size)) + "\n" + L.F("Zapisano w: {0}", dir), ok: true);
                    _show.Visible = true;
                    _code.Text = "";
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                    break;
                case LanReceiveStatus.WrongCode when res.AttemptsLeft > 0:
                    SetStatus(L.F("Zły kod. Pozostałe próby: {0}", res.AttemptsLeft), true);
                    _code.Text = "";
                    break;
                case LanReceiveStatus.Busy:
                    SetStatus(L.T("Ktoś właśnie pobiera ten plik. Spróbuj ponownie za chwilę."), true);
                    break;
                default:
                    SetStatus(L.T("Ten plik nie jest już udostępniany: kod wygasł, plik został już pobrany albo trzy razy wpisano zły kod.\n\n").Trim(), true);
                    _code.Text = "";
                    break;
            }
        }
        catch (OperationCanceledException) { SetStatus(L.T("Przesyłanie zostało przerwane."), true); }
        catch (Exception ex) { SetStatus(ex.Message, true); }
        finally
        {
            if (part != null) { try { File.Delete(part); } catch { } }
            _bar.Visible = false;
            _busy = false;
            _transfer?.Dispose();
            _transfer = null;
            if (!IsDisposed)
            {
                foreach (var c in new Control[] { _peers, _manual, _code, _get, _change }) c.Enabled = true;
                _code.Focus();
            }
        }
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    /// <summary>Postęp przekazywany do okna najwyżej co 100 ms (żeby nie zalać kolejki komunikatów).</summary>
    private sealed class Throttled(Control owner, Action<long> show) : IProgress<long>
    {
        private long _last;
        public void Report(long value)
        {
            var now = Environment.TickCount64;
            if (now - Interlocked.Read(ref _last) < 100) return;
            Interlocked.Exchange(ref _last, now);
            try { owner.BeginInvoke(() => { if (!owner.IsDisposed) show(value); }); } catch { }
        }
    }
}
