using System.Diagnostics;
using Paker.Core;

namespace Paker;

/// <summary>
/// „Wyślij przez Paker” – udostępnia plik w sieci lokalnej i pokazuje 3-cyfrowy kod,
/// który trzeba wpisać w Pakerze na telefonie („Pobierz plik”).
/// </summary>
internal sealed class SendForm : Form
{
    private readonly string _file;
    private readonly string _shownName;
    private LanSender? _sender;
    private readonly Label _code, _status, _info, _addr, _hint;
    private readonly PictureBox _thumb;
    private readonly ProgressBar _bar;
    private readonly PictureBox _qr;
    private string? _qrPayload;
    private readonly Button _again, _close;
    private readonly LinkLabel _help;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 250 };
    private LanSendState _lastState = (LanSendState)(-1);

    /// <summary>
    /// Wysyła pliki: jeden plik – bez zmian; wiele plików albo folder – najpierw pakuje do ZIP (w folderze tymczasowym).
    /// </summary>
    public static void Run(IWin32Window? owner, IReadOnlyList<string> sources)
    {
        var items = sources.Where(s => File.Exists(s) || Directory.Exists(s)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (items.Count == 0)
        {
            Ui.Error(owner, L.T("Nie wybrano pliku do wysłania."));
            return;
        }
        CleanOldTemp();
        string file;
        string? temp = null;
        try
        {
            if (items.Count == 1 && File.Exists(items[0]))
                file = items[0];
            else
            {
                var baseName = items.Count == 1
                    ? Path.GetFileName(items[0].TrimEnd('\\', '/'))
                    : Path.GetFileName(Path.GetDirectoryName(items[0])?.TrimEnd('\\', '/') ?? "");
                baseName = LanProtocol.SafeFileName(string.IsNullOrWhiteSpace(baseName) ? "Paker" : baseName);
                temp = Path.Combine(TempRoot, Guid.NewGuid().ToString("N")[..10]);
                Directory.CreateDirectory(temp);
                file = Path.Combine(temp, baseName + ".zip");
                var zip = file;
                // szybka kompresja – w sieci lokalnej liczy się czas, nie ostatni procent rozmiaru
                if (!Ui.Run(owner, L.T("Pakowanie do wysłania"), (pf, p, ct) =>
                        ArchiveService.Create(zip, items, new CreateOptions { Format = OutputFormat.Zip, Level = 3 }, p, ct)))
                    return;
            }
            using var f = new SendForm(file);
            if (owner == null) { f.StartPosition = FormStartPosition.CenterScreen; f.ShowDialog(); }
            else f.ShowDialog(owner);
        }
        finally
        {
            if (temp != null) { try { Directory.Delete(temp, true); } catch { } }
        }
    }

    private static string TempRoot => Path.Combine(Path.GetTempPath(), "Paker-send");

    /// <summary>Usuwa pozostałości po wcześniejszych wysyłkach (np. po awarii).</summary>
    private static void CleanOldTemp()
    {
        try
        {
            if (!Directory.Exists(TempRoot)) return;
            foreach (var d in Directory.GetDirectories(TempRoot))
                if (Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(-1)) { try { Directory.Delete(d, true); } catch { } }
        }
        catch { }
    }

    private SendForm(string file)
    {
        _file = file;
        _shownName = Path.GetFileName(file);
        Text = L.T("Wyślij przez Paker") + " – " + Ui.AppName;
        Icon = Ui.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(500, 400);
        // układ „płynny”: wiersze rosną razem z tekstem i skalą ekranu, więc nic nie jest ucinane
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        const int W = 468;
        Label Lbl(Size? max = null, ContentAlignment al = ContentAlignment.TopCenter) => new Label
        {
            AutoSize = true, MaximumSize = max ?? new Size(W, 0), TextAlign = al, UseMnemonic = false,
            Anchor = AnchorStyles.None, Margin = new Padding(0, 2, 0, 2),
        };

        _hint = Lbl();
        _hint.Text = L.T("Na drugim urządzeniu otwórz Pakera, wybierz „Odbierz plik”, zeskanuj QR lub wpisz kod:");
        _code = Lbl(); _code.Font = new Font("Segoe UI", 44f, FontStyle.Bold); _code.ForeColor = Ui.Accent; _code.Margin = new Padding(0, 6, 0, 6);
        _qr = new PictureBox { Size = new Size(200, 200), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, Visible = false, Margin = new Padding(0, 4, 0, 4) };
        _thumb = new PictureBox { Size = new Size(132, 132), Anchor = AnchorStyles.None, SizeMode = PictureBoxSizeMode.Zoom, Visible = false };
        var mark = new Bitmap(128, 128); var markPixels = LanSuccessMark.Render(128);
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) mark.SetPixel(x, y, Color.FromArgb(markPixels[y * 128 + x]));
        _thumb.Image = mark;
        _info = Lbl();
        _status = Lbl();
        _bar = new ProgressBar { Height = 14, Maximum = 1000, Visible = false, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
        _addr = Lbl(); _addr.ForeColor = Color.DimGray;
        _help = new LinkLabel { Text = L.T("Drugie urządzenie nie widzi komputera?"), AutoSize = true, MaximumSize = new Size(W, 0), Anchor = AnchorStyles.None, Margin = new Padding(0, 6, 0, 6), TextAlign = ContentAlignment.MiddleCenter };
        _help.LinkClicked += (_, _) => ShowHelp();

        _again = new Button { Text = L.T("Nowy kod"), AutoSize = true, MinimumSize = new Size(110, 32), Visible = false, Margin = new Padding(0, 0, 8, 0) };
        _again.Click += (_, _) => StartSharing();
        _close = new Button { Text = L.T("Zakończ"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(110, 32), Margin = new Padding(0) };
        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        buttons.Controls.Add(_close);
        buttons.Controls.Add(_again);

        var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(16, 14, 16, 16), Dock = DockStyle.Fill };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, W));
        foreach (var c in new Control[] { _hint, _code, _qr, _thumb, _info, _status, _bar, _addr, _help, buttons })
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c);
        }
        Controls.Add(table);
        CancelButton = _close;
        Theme.Hook(this);

        _tick.Tick += (_, _) => UpdateView();
        Shown += (_, _) =>
        {
            Activate();
            StartSharing();
        };
        FormClosing += (_, _) => { _tick.Stop(); _sender?.Stop(); _qr.Image?.Dispose(); _thumb.Image?.Dispose(); };
    }

    private void StartSharing()
    {
        _sender?.Stop();
        _sender = null;
        _qr.Image?.Dispose(); _qr.Image = null; _qrPayload = null; _qr.Visible = false;
        try
        {
            var s = new LanSender(_file, _shownName);
            s.Start();
            _sender = s;
        }
        catch (Exception ex)
        {
            _code.Text = "—";
            _status.Text = L.T("Nie udało się udostępnić pliku w sieci:") + "\n" + ex.Message;
            _again.Visible = true;
            return;
        }
        _lastState = (LanSendState)(-1);
        _info.Text = $"{_shownName}  •  {Ui.Size(_sender.FileSize)}";
        var ips = LanProtocol.LocalAddresses();
        var port = _sender.Port == LanProtocol.TcpPort ? "" : ":" + _sender.Port;
        _addr.Text = L.F("Komputer: {0}", _sender.DeviceName) + "\n" +
                     (ips.Count == 0 ? L.T("Brak połączenia z siecią lokalną.") : L.F("Adres do ręcznego wpisania: {0}", string.Join(", ", ips.Take(3).Select(i => i + port))));
        _tick.Start();
        UpdateView();
    }

    private void UpdateView()
    {
        var s = _sender;
        if (s == null) return;
        var st = s.State;
        bool active = st is LanSendState.Waiting or LanSendState.Sending;
        var payload = st == LanSendState.Waiting ? s.GetQrPayload() : null;
        if (payload != _qrPayload)
        {
            _qr.Image?.Dispose(); _qr.Image = null; _qrPayload = payload;
            if (payload != null)
            {
                try
                {
                    const int size = 240;
                    var pixels = LanQrImage.Render(payload, size);
                    var bitmap = new Bitmap(size, size);
                    for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) bitmap.SetPixel(x, y, Color.FromArgb(pixels[y * size + x]));
                    _qr.Image = bitmap;
                }
                catch { _qrPayload = null; }
            }
        }
        _qr.Visible = _qr.Image != null;
        bool verifiedSuccess = st == LanSendState.Done && s.IntegrityVerified;
        _thumb.Visible = verifiedSuccess; _code.Visible = !verifiedSuccess; _hint.Visible = !verifiedSuccess;
        _code.Text = active ? string.Join(" ", s.Code.ToCharArray()) : st == LanSendState.Done && s.IntegrityVerified ? "👍" : "—";
        _code.ForeColor = active ? Ui.Accent : (st == LanSendState.Done && s.IntegrityVerified ? Color.SeaGreen : Color.Gray);

        switch (st)
        {
            case LanSendState.Waiting:
                var left = s.ExpiresUtc - DateTime.UtcNow;
                if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                _status.Text = L.F("Czekam na drugie urządzenie… Kod ważny jeszcze {0}.", $"{(int)left.TotalMinutes}:{left.Seconds:00}") + "\n" +
                               (s.AttemptsLeft < LanProtocol.MaxAttempts ? L.F("Błędny kod! Pozostałe próby: {0}", s.AttemptsLeft) : L.F("Pozostałe próby: {0}", s.AttemptsLeft));
                if (s.LastTransferFailed) _status.Text = L.T("Przesyłanie zostało przerwane.") + "\n" + _status.Text;
                _status.ForeColor = s.LastTransferFailed || s.AttemptsLeft < LanProtocol.MaxAttempts ? Color.Firebrick : ForeColorOf(this);
                break;
            case LanSendState.Sending:
                var pct = s.FileSize == 0 ? 1.0 : (double)s.BytesSent / s.FileSize;
                _status.Text = L.F("Wysyłanie do {0}… {1} z {2}", s.Receiver ?? "", Ui.Size(s.BytesSent), Ui.Size(s.FileSize));
                _status.ForeColor = ForeColorOf(this);
                _bar.Value = (int)Math.Clamp(pct * 1000, 0, 1000);
                break;
            case LanSendState.Done:
                _status.Text = s.IntegrityVerified ? L.T("Przesłano pomyślnie") + " • 100%" : L.T("Odbiorca starszej wersji – brak weryfikacji zapisu.");
                _status.ForeColor = s.IntegrityVerified ? Color.SeaGreen : ForeColorOf(this);
                break;
            case LanSendState.Expired:
                _status.Text = L.T("Kod wygasł – plik nie jest już udostępniany.");
                _status.ForeColor = Color.Gray;
                break;
            case LanSendState.Locked:
                _status.Text = L.T("Trzy razy wpisano zły kod – plik przestał być udostępniany.");
                _status.ForeColor = Color.Firebrick;
                break;
            case LanSendState.Stopped:
                _status.Text = L.T("Udostępnianie zatrzymane.");
                _status.ForeColor = Color.Gray;
                break;
        }

        if (st == _lastState) { _again.Visible = st is LanSendState.Expired or LanSendState.Locked || st == LanSendState.Waiting && s.LastTransferFailed; return; }
        _lastState = st;
        _bar.Visible = st == LanSendState.Sending;
        _again.Visible = st is LanSendState.Expired or LanSendState.Locked || st == LanSendState.Waiting && s.LastTransferFailed;
        _help.Visible = st == LanSendState.Waiting;
        _close.Text = active ? L.T("Zakończ") : L.T("Zamknij");
        if (!active) _tick.Stop();
        if (st == LanSendState.Done && s.IntegrityVerified) { try { System.Media.SystemSounds.Asterisk.Play(); } catch { } }
    }

    private static Color ForeColorOf(Control c) => Theme.IsDark ? Theme.Text : SystemColors.ControlText;

    private void ShowHelp()
    {
        var msg = L.T("Sprawdź, czy oba urządzenia są połączone z tą samą siecią (tym samym routerem Wi-Fi). Sieć dla gości zwykle oddziela urządzenia od siebie.\n\n") +
                  L.T("Jeśli komputera nie ma na liście, wpisz na drugim urządzeniu jego adres pokazany w tym oknie.\n\n");
        if (AppEnv.IsPackaged)
        {
            Ui.Info(this, msg + L.T("Gdy Windows zapyta o dostęp do sieci dla Pakera, kliknij „Zezwól”."));
            return;
        }
        if (Firewall.HasRule())
        {
            Ui.Info(this, msg + L.T("Reguła Zapory Windows dla Pakera jest już dodana."));
            return;
        }
        if (MessageBox.Show(this, msg + L.T("Zapora Windows może blokować połączenia z innych urządzeń. Dodać regułę zezwalającą Pakerowi na odbieranie połączeń? (Windows poprosi o zgodę administratora.)"),
                Ui.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (Firewall.AddRule()) Ui.Info(this, L.T("Dodano regułę Zapory Windows. Spróbuj teraz wyszukać komputer na drugim urządzeniu."));
        else Ui.Error(this, L.T("Nie udało się dodać reguły Zapory Windows."));
    }
}

/// <summary>Reguła Zapory Windows dla wersji z instalatora (wersja ze Sklepu ma ją w manifeście pakietu).</summary>
internal static class Firewall
{
    /// <summary>Ta sama nazwa jest używana w instalatorze (installer/paker.nsi).</summary>
    public const string RuleName = "Paker - Wyslij przez Paker";

    private static string Netsh => Path.Combine(Environment.SystemDirectory, "netsh.exe");

    public static bool HasRule()
    {
        try
        {
            var psi = new ProcessStartInfo(Netsh, $"advfirewall firewall show rule name=\"{RuleName}\" verbose")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            // reguła musi wskazywać na ten Paker.exe (wersja przenośna może leżeć gdzie indziej)
            return p.ExitCode == 0 && output.Contains(ShellIntegration.ExePath, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Dodaje regułę (z podniesieniem uprawnień – Windows pyta o zgodę). Zwraca true, gdy reguła jest dodana.</summary>
    public static bool AddRule()
    {
        try
        {
            var exe = ShellIntegration.ExePath;
            var args = $"/c \"\"{Netsh}\" advfirewall firewall delete rule name=\"{RuleName}\" >nul 2>&1 & " +
                       $"\"{Netsh}\" advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" enable=yes profile=any\"";
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), args)
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(30000);
            return HasRule();
        }
        catch { return false; } // np. odmowa w oknie UAC
    }
}
