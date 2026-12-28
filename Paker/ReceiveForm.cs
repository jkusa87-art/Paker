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
    private readonly Button _get, _show, _close, _change, _qr, _again;
    private readonly Control[] _entryControls;
    private bool _verifiedSummary;
    private readonly PictureBox _thumb;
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
        // układ „płynny” (jak w oknie wysyłania): wiersze i kolumny rosną razem z tekstem i skalą ekranu,
        // więc przy 125–175% albo powiększonym tekście w Windows nic nie jest ucinane ani nie nachodzi na siebie
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        const int W = 488;
        Label Lbl(string text, bool wrap = false) => new Label
        {
            Text = text, AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Left,
            MaximumSize = wrap ? new Size(W, 0) : Size.Empty, Margin = new Padding(0, 4, 8, 4),
        };

        var intro = Lbl(L.T("Na drugim urządzeniu otwórz Pakera i wybierz wysyłanie pliku. Urządzenie pokaże kod – wybierz je z listy poniżej i wpisz tutaj ten kod."), wrap: true);
        intro.Margin = new Padding(0, 0, 0, 8);
        var listCaption = Lbl(L.T("Urządzenia, które teraz wysyłają plik:"), wrap: true);

        _peers = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 10f) };
        _searching = new Label
        {
            Text = L.T("Szukam urządzeń w sieci…"), Dock = DockStyle.Fill, UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.DimGray, BackColor = SystemColors.Window,
        };
        // napis „szukam…” leży na liście, dopóki nie pojawi się pierwsze urządzenie
        var listBox = new Panel { Height = 100, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 8) };
        listBox.Controls.Add(_peers);
        _peers.Controls.Add(_searching);

        _manual = new TextBox { Width = 180, PlaceholderText = "192.168.1.20", Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 0, 4) };
        _code = new TextBox
        {
            Width = 110, MaxLength = 3, TextAlign = HorizontalAlignment.Center, Anchor = AnchorStyles.Left,
            Font = new Font("Segoe UI", 22f, FontStyle.Bold), Margin = new Padding(0, 6, 0, 6),
        };
        _qr = new Button { Text = L.T("Odczytaj QR ze zdjęcia"), AutoSize = true, Anchor = AnchorStyles.Left };
        _thumb = new PictureBox { Size = new Size(116, 116), Anchor = AnchorStyles.None, SizeMode = PictureBoxSizeMode.Zoom, Visible = false };
        var mark = new Bitmap(128, 128); var markPixels = LanSuccessMark.Render(128);
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) mark.SetPixel(x, y, Color.FromArgb(markPixels[y * 128 + x]));
        _thumb.Image = mark;
        Disposed += (_, _) => mark.Dispose();
        _get = new Button { Text = L.T("Pobierz"), AutoSize = true, MinimumSize = new Size(120, 34), Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(8, 6, 0, 6) };
        _dest = new TextBox { ReadOnly = true, Text = InitialFolder(folder), Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 4, 0, 4) };
        // oba przyciski z boku mają ten sam rozmiar (wypełniają kolumnę)
        _change = new Button { Text = L.T("Zmień…"), AutoSize = true, MinimumSize = new Size(120, 34), Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(8, 6, 0, 6) };

        _status = Lbl("", wrap: true);
        _status.MinimumSize = new Size(W, 0);
        _status.Margin = new Padding(0, 10, 0, 4);
        _bar = new ProgressBar { Height = 14, Maximum = 1000, Visible = false, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };

        _show = new Button { Text = L.T("Pokaż w folderze"), AutoSize = true, MinimumSize = new Size(140, 32), Visible = false, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
        // A verified transfer has a compact completion view, but a user may
        // still receive another file without reopening the application.
        _again = new Button { Text = L.T("Odbierz z innego urządzenia"), AutoSize = true, Visible = false, Anchor = AnchorStyles.None, Margin = new Padding(0, 4, 0, 0) };
        _close = new Button { Text = L.T("Zamknij"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(110, 32), Anchor = AnchorStyles.Right, Margin = new Padding(0) };

        // 3 kolumny: opis | pole | przycisk
        var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, Padding = new Padding(16, 14, 16, 14), Dock = DockStyle.Fill };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // pola dostają resztę szerokości
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        int row = 0;
        void Full(Control c) { table.RowStyles.Add(new RowStyle(SizeType.AutoSize)); table.Controls.Add(c, 0, row); table.SetColumnSpan(c, 3); row++; }
        void Line(Control a, Control b, Control? c = null, bool spanField = false)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(a, 0, row); table.Controls.Add(b, 1, row);
            if (c != null) table.Controls.Add(c, 2, row); else if (spanField) table.SetColumnSpan(b, 2);
            row++;
        }
        // pełna szerokość W – pilnuje jej najszerszy wiersz (wstęp)
        intro.MinimumSize = new Size(W, 0);
        Full(intro);
        Full(listCaption);
        Full(listBox);
        Line(Lbl(L.T("albo adres urządzenia:")), _manual, spanField: true);
        Line(Lbl(L.T("Kod z urządzenia wysyłającego:")), _code, _get);
        // „Zapisz w:” – ścieżka zaczyna się zaraz za napisem i sięga do przycisku
        var destRow = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Dock = DockStyle.Fill, Margin = new Padding(0) };
        destRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        destRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        destRow.Controls.Add(Lbl(L.T("Zapisz w:")), 0, 0);
        destRow.Controls.Add(_dest, 1, 0);
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(destRow, 0, row); table.SetColumnSpan(destRow, 2);
        table.Controls.Add(_change, 2, row);
        row++;
        Full(_qr);
        _entryControls = table.Controls.Cast<Control>().ToArray();
        Full(_thumb);
        Full(_status);
        Full(_bar);
        Full(_again);
        var buttons = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        buttons.Controls.Add(_show, 0, 0);
        buttons.Controls.Add(_close, 1, 0);
        Full(buttons);
        Controls.Add(table);
        AcceptButton = _get;
        CancelButton = _close;
        Theme.Hook(this);

        _code.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && e.KeyChar is not (>= '0' and <= '9')) e.Handled = true; };
        _code.TextChanged += (_, _) =>
        {
            // trzecia cyfra + wybrane urządzenie = od razu pobieramy
            if (_code.Text.Length == 3 && !_busy && TargetEndPoint(out _, out _, quiet: true)) _ = Download();
        };
        _manual.TextChanged += (_, _) => { if (_manual.Text.Length > 0) _peers.ClearSelected(); };
        _peers.SelectedIndexChanged += (_, _) => { if (_peers.SelectedIndex >= 0) { _manual.Text = ""; _code.Focus(); } };
        _get.Click += (_, _) => _ = Download();
        _qr.Click += async (_, _) => await ScanQrPhoto();
        _change.Click += (_, _) => ChangeFolder();
        _show.Click += (_, _) => { if (_lastFile != null) Ui.OpenInExplorer(_lastFile); };
        _again.Click += (_, _) => RestoreReceiveEntry();
        _close.Click += (_, _) => _transfer?.Cancel();
        Shown += (_, _) => { _searching.BackColor = _peers.BackColor; _searching.ForeColor = Theme.IsDark ? Color.Gray : Color.DimGray; Activate(); _code.Focus(); _ = DiscoverLoop(); };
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
            if (!_busy && !_verifiedSummary)
            {
                try
                {
                    var found = await LanReceiver.DiscoverAsync(TimeSpan.FromSeconds(2), token);
                    if (token.IsCancellationRequested) return;
                    if (!_verifiedSummary) UpdatePeers(found);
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
        _status.ForeColor = error ? Color.Firebrick : (Theme.IsDark ? Theme.Text : SystemColors.ControlText);
    }

    // ───────── pobieranie ─────────

    private async Task ScanQrPhoto()
    {
        if (_busy) return;
        using var dlg = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff", CheckFileExists = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _busy = true; _qr.Enabled = false;
        LanQrInvitation? invitation = null;
        try
        {
            invitation = await Task.Run(() =>
            {
                using var original = Image.FromFile(dlg.FileName);
                if ((long)original.Width * original.Height > 40_000_000) throw new IOException("Image too large");
                var scale = Math.Min(1d, 1800d / Math.Max(original.Width, original.Height));
                using var bitmap = new Bitmap(original, Math.Max(1, (int)(original.Width * scale)), Math.Max(1, (int)(original.Height * scale)));
                var pixels = new int[bitmap.Width * bitmap.Height];
                for (int y = 0; y < bitmap.Height; y++) for (int x = 0; x < bitmap.Width; x++) pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y).ToArgb();
                return LanQrImage.Decode(pixels, bitmap.Width, bitmap.Height);
            });
        }
        catch { }
        finally { _busy = false; if (!IsDisposed) _qr.Enabled = true; }
        if (IsDisposed) return;
        var endpoints = invitation?.EndPoints.Where(e => LanQr.IsLocalPeer(e.Address)).ToArray();
        if (invitation == null || endpoints == null || endpoints.Length == 0) { SetStatus(L.T("Nie rozpoznano ważnego kodu QR z tej sieci."), true); return; }
        // Do not try another endpoint automatically after authentication; the invitation is single-use.
        await Download(endpoints[0], invitation.Token);
    }

    private async Task Download(IPEndPoint? qrEndpoint = null, string? qrToken = null)
    {
        if (_busy || _verifiedSummary) return;
        IPEndPoint ep; string from;
        if (qrEndpoint != null) { ep = qrEndpoint; from = ep.Address.ToString(); }
        else if (!TargetEndPoint(out ep, out from)) return;
        var code = qrToken ?? _code.Text.Trim();
        if (!LanProtocol.IsValidCode(code) && !LanQr.IsToken(code)) { SetStatus(L.T("Kod składa się z 3 cyfr."), true); _code.Focus(); return; }
        var dir = _dest.Text;
        try { Directory.CreateDirectory(dir); }
        catch (Exception ex) { SetStatus(L.T("Nie można utworzyć folderu docelowego:") + " " + ex.Message, true); return; }

        _busy = true;
        _transfer = CancellationTokenSource.CreateLinkedTokenSource(_life.Token);
        foreach (var c in new Control[] { _peers, _manual, _code, _get, _change, _qr }) c.Enabled = false;
        _show.Visible = false;
        _thumb.Visible = false;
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
            Stream Open(string name, long size)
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
                part = Path.Combine(dir, ".paker-" + Guid.NewGuid().ToString("N") + ".part");
                return new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16);
            }
            var token = _transfer.Token;
            Task<bool> Confirm(string text)
            {
                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                BeginInvoke(() => { try { tcs.TrySetResult(!token.IsCancellationRequested && MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes); } catch (Exception ex) { tcs.TrySetException(ex); } });
                return tcs.Task.WaitAsync(token);
            }
            Task Commit(string? expected, CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                var digest = expected ?? LanSavedFile.Digest(part!, ct);
                using (var saved = new FileStream(part!, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) saved.Flush(true);
                var target = UniquePath(final!);
                File.Move(part!, target);
                part = null;
                try { LanSavedFile.Check(target, digest, ct); }
                catch { try { File.Delete(target); } catch { } throw; }
                final = target;
                return Task.CompletedTask;
            }
            var res = await Task.Run(() => LanReceiver.ReceiveVerifiedAsync(ep, code,
                (offer, ct) => Confirm(L.F("Odebrać {0} ({1}) od {2}?", offer.FileName, Ui.Size(offer.Size), offer.Sender)),
                offer => Open(offer.FileName, offer.Size), (_, digest, ct) => Commit(digest, ct), progress, token));
            if (qrToken == null && res.Status == LanReceiveStatus.ProtocolUnavailable && await Confirm(L.T("Starsza wersja Pakera. Odebrać bez zdalnej weryfikacji integralności?")))
                res = await Task.Run(() => LanReceiver.ReceiveAsync(ep, code, Open, progress, token, () => Commit(null, token)));

            switch (res.Status)
            {
                case LanReceiveStatus.Ok:
                    _thumb.Visible = res.Verified && res.SenderConfirmed;
                    _lastFile = final;
                    _bar.Value = 1000;
                    SetStatus((res.Verified && res.SenderConfirmed ? L.T("Przesłano pomyślnie") + " • 100%" : L.T("Zapisano lokalnie – brak pełnego potwierdzenia nadawcy")) + "\n" + L.F("Odebrano: {0} ({1})", Path.GetFileName(final), Ui.Size(res.Size)) + "\n" + L.F("Zapisano w: {0}", dir), ok: res.Verified && res.SenderConfirmed);
                    _show.Visible = true;
                    _code.Text = "";
                    if (res.Verified && res.SenderConfirmed) SetVerifiedSummary(true);
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                    break;
                case LanReceiveStatus.Declined:
                case LanReceiveStatus.ProtocolUnavailable:
                    SetStatus(L.T("Odbiór anulowany."));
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
                foreach (var c in new Control[] { _peers, _manual, _code, _get, _change, _qr }) c.Enabled = true;
                if (!_verifiedSummary) _code.Focus();
                else _close.Focus();
            }
        }
    }

    private void SetVerifiedSummary(bool show)
    {
        _verifiedSummary = show;
        var table = _status.Parent!;
        SuspendLayout();
        table.SuspendLayout();
        try
        {
            // Avoid an input form + success icon taller than the viewport at
            // high DPI. Only authenticated, fully acknowledged completion uses
            // this summary. Legacy/nonverified results keep the original form.
            foreach (var control in _entryControls) control.Visible = !show;
            _again.Visible = show;
            AcceptButton = show ? _close : _get;
            int width = (int)Math.Round((show ? 380 : 488) * DeviceDpi / 96d);
            _status.MinimumSize = Size.Empty;
            _status.MaximumSize = new Size(width, 0);
            _status.MinimumSize = new Size(width, 0);
        }
        finally { table.ResumeLayout(true); ResumeLayout(true); }
        PerformLayout();
    }

    private void RestoreReceiveEntry()
    {
        if (_busy || !_verifiedSummary) return;
        _lastFile = null;
        _thumb.Visible = false;
        _show.Visible = false;
        _status.Text = "";
        _bar.Value = 0;
        SetVerifiedSummary(false);
        _code.Focus();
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
