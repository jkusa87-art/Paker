using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32;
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

    private const string SettingsKey = @"Software\Paker\Settings";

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
        ClientSize = new Size(520, 500);

        int y = 14;
        Controls.Add(new Label
        {
            Text = L.T("Na telefonie otwórz Pakera i wybierz „Wyślij plik na komputer”. Telefon pokaże kod – wybierz telefon z listy poniżej i wpisz tutaj ten kod."),
            Location = new Point(16, y), Size = new Size(488, 40),
        });
        y += 46;

        Controls.Add(new Label { Text = L.T("Urządzenia, które teraz wysyłają plik:"), Location = new Point(16, y), AutoSize = true });
        y += 22;
        _peers = new ListBox { Location = new Point(16, y), Size = new Size(488, 96), IntegralHeight = false, Font = new Font("Segoe UI", 10f) };
        _searching = new Label
        {
            Text = L.T("Szukam urządzeń w sieci…"), Location = new Point(22, y + 36), Size = new Size(476, 24),
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.DimGray,
        };
        Controls.Add(_searching);
        _searching.BringToFront();
        y += 102;

        Controls.Add(new Label { Text = L.T("albo adres urządzenia:"), Location = new Point(16, y + 4), AutoSize = true });
        _manual = new TextBox { Location = new Point(190, y), Width = 180, PlaceholderText = "192.168.1.20" };
        y += 40;

        Controls.Add(new Label { Text = L.T("Kod z urządzenia wysyłającego:"), Location = new Point(16, y + 14), AutoSize = true });
        _code = new TextBox
        {
            Location = new Point(250, y), Width = 110, MaxLength = 3, TextAlign = HorizontalAlignment.Center,
            Font = new Font("Segoe UI", 22f, FontStyle.Bold),
        };
        _get = new Button { Text = L.T("Pobierz"), Location = new Point(372, y + 6), Size = new Size(132, 34) };
        y += 56;

        Controls.Add(new Label { Text = L.T("Zapisz w:"), Location = new Point(16, y + 4), AutoSize = true });
        _dest = new TextBox { Location = new Point(90, y), Width = 310, ReadOnly = true, Text = InitialFolder(folder) };
        _change = new Button { Text = L.T("Zmień…"), Location = new Point(408, y - 2), Size = new Size(96, 28) };
        y += 40;

        _status = new Label { Location = new Point(16, y), Size = new Size(488, 44), UseMnemonic = false };
        y += 46;
        _bar = new ProgressBar { Location = new Point(16, y), Size = new Size(488, 14), Maximum = 1000, Visible = false };

        _show = new Button { Text = L.T("Pokaż w folderze"), Location = new Point(16, 452), Size = new Size(160, 32), Visible = false };
        _close = new Button { Text = L.T("Zamknij"), DialogResult = DialogResult.Cancel, Location = new Point(394, 452), Size = new Size(110, 32) };
        Controls.AddRange(new Control[] { _peers, _manual, _code, _get, _dest, _change, _status, _bar, _show, _close });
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

    private static string InitialFolder(string? folder)
    {
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) return Path.GetFullPath(folder);
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(SettingsKey);
            if (k?.GetValue("ReceiveFolder") is string s && Directory.Exists(s)) return s;
        }
        catch { }
        return DownloadsFolder();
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
        using var d = new FolderBrowserDialog { SelectedPath = _dest.Text, ShowNewFolderButton = true, UseDescriptionForTitle = true, Description = L.T("Gdzie zapisywać odebrane pliki?") };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _dest.Text = d.SelectedPath;
        try { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("ReceiveFolder", d.SelectedPath); } catch { }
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
        if (!Directory.Exists(dir)) { SetStatus(L.T("Folder docelowy nie istnieje."), true); return; }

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
