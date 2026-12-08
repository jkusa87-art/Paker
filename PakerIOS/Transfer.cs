using System.Net;
using Foundation;
using Paker.Core;
using UIKit;

namespace Paker.iOS;

/// <summary>
/// „Wyślij przez Paker” na iPhonie/iPadzie. Kod pokazuje urządzenie wysyłające, wpisuje się go na odbierającym.
/// iOS bez specjalnego uprawnienia od Apple nie pozwala na wyszukiwanie przez rozgłoszenie UDP,
/// więc gdy lista jest pusta, wpisuje się adres IP pokazany na drugim urządzeniu.
/// </summary>
internal static class Transfer
{
    private const string LastAddressKey = "lastPcAddress";

    // ───────── komputer → iPhone ─────────

    public static async Task Receive(UIViewController vc)
    {
        while (true)
        {
            var (ok, peers) = await Ui.Run(vc, L.T("Szukam urządzeń w sieci…"), (_, ct) =>
            {
                try { return LanReceiver.DiscoverAsync(TimeSpan.FromSeconds(2.5), ct).GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { throw; }
                catch { return new List<LanPeer>(); } // iOS może zablokować rozgłoszenie – zostaje adres ręczny
            });
            if (!ok || peers == null) return;

            var options = peers.Select(p => $"💻  {p.Name}  ({p.EndPoint.Address})").ToList();
            options.Add(L.T("⌨  Wpisz adres urządzenia…"));
            options.Add(L.T("🔄  Szukaj ponownie"));
            var c = await Ui.Choose(vc, peers.Count > 0 ? L.T("Wybierz urządzenie") : L.T("Nie znaleziono urządzenia z otwartym oknem „Wyślij przez Paker”"),
                peers.Count > 0 ? null : L.T("Wpisz adres pokazany w oknie „Wyślij przez Paker” na drugim urządzeniu, np. 192.168.1.10"), options.ToArray());
            if (c < 0) return;
            if (c == options.Count - 1) continue;
            if (c < peers.Count) { await Download(vc, peers[c].EndPoint, peers[c].Name); return; }

            var text = await Ui.Prompt(vc, L.T("Adres urządzenia"),
                L.T("Wpisz adres pokazany w oknie „Wyślij przez Paker” na drugim urządzeniu, np. 192.168.1.10"),
                NSUserDefaults.StandardUserDefaults.StringForKey(LastAddressKey) ?? "", "192.168.1.10", UIKeyboardType.DecimalPad);
            if (text == null) continue;
            if (!LanProtocol.TryParseEndPoint(text, out var ep))
            {
                await Ui.Alert(vc, L.T("Błąd"), L.T("To nie jest poprawny adres IP (np. 192.168.1.10 albo 192.168.1.10:47322)."));
                continue;
            }
            NSUserDefaults.StandardUserDefaults.SetString(text.Trim(), LastAddressKey);
            await Download(vc, ep, ep.Address.ToString());
            return;
        }
    }

    private static async Task Download(UIViewController vc, IPEndPoint ep, string pcName)
    {
        string? error = null;
        while (true)
        {
            var code = await Ui.Prompt(vc, error ?? L.T("Kod z drugiego urządzenia"), L.F("Wpisz 3-cyfrowy kod widoczny na urządzeniu „{0}”.", pcName),
                "", "000", UIKeyboardType.NumberPad, ok: L.T("Pobierz"));
            if (code == null) return;
            code = code.Trim();
            if (!LanProtocol.IsValidCode(code)) { error = L.T("Kod składa się z 3 cyfr."); continue; }

            string? part = null, final = null;
            long total = 0;
            var (ok, res, e) = await Ui.RunCore(vc, L.T("Pobieranie z drugiego urządzenia"), (busy, ct) =>
                LanReceiver.ReceiveAsync(ep, code, (name, size) =>
                    {
                        total = size;
                        final = Ui.Unique(Path.Combine(Ui.Documents, name));
                        part = final + ".part";
                        busy.Set(0, name);
                        return File.Create(part);
                    },
                    new Reporter(b => busy.Set(total == 0 ? 100 : (int)(b * 100 / total), $"{Ui.Size(b)} / {Ui.Size(total)}")), ct)
                .GetAwaiter().GetResult());
            if (res?.Status != LanReceiveStatus.Ok && part != null) Ui.TryDelete(part);
            if (e != null) { await Ui.Alert(vc, L.T("Błąd"), e.Message); return; }
            if (!ok || res == null) return;

            switch (res.Status)
            {
                case LanReceiveStatus.WrongCode when res.AttemptsLeft > 0:
                    error = L.F("Zły kod. Pozostałe próby: {0}", res.AttemptsLeft);
                    continue;
                case LanReceiveStatus.Busy:
                    await Ui.Alert(vc, L.T("Plik jest pobierany"), L.T("Ktoś właśnie pobiera ten plik. Spróbuj ponownie za chwilę."));
                    return;
                case LanReceiveStatus.WrongCode:
                case LanReceiveStatus.Gone:
                    await Ui.Alert(vc, L.T("Plik niedostępny"),
                        L.T("Ten plik nie jest już udostępniany: kod wygasł, plik został już pobrany albo trzy razy wpisano zły kod.\n\n") +
                        L.T("Na drugim urządzeniu kliknij „Nowy kod” albo wyślij plik jeszcze raz."));
                    return;
            }

            File.Move(part!, final = Ui.Unique(final!));
            var isArchive = ArchiveService.LooksLikeArchive(final);
            var opts = new List<string>();
            if (isArchive) opts.Add(L.T("📦  Otwórz w Pakerze"));
            opts.Add(L.T("📂  Otwórz"));
            opts.Add(L.T("📤  Udostępnij (wyślij)"));
            opts.Add(L.T("📁  Pokaż pliki Pakera"));
            var c = await Ui.Choose(vc, L.F("Odebrano: {0} ({1})", Path.GetFileName(final), Ui.Size(res.Size)),
                L.T("Plik jest w aplikacji Pliki: Na moim iPhonie → Paker."), opts.ToArray());
            if (c < 0) return;
            var picked = opts[c];
            if (isArchive && c == 0)
            {
                if (vc is HomeViewController home) await home.OpenArchive(final);
                else
                {
                    var avc = await ArchiveViewController.Open(vc, final, Path.GetFileName(final));
                    if (avc != null) vc.NavigationController?.PushViewController(avc, true);
                }
            }
            else if (picked == opts[^3]) Ui.Preview(vc, final);
            else if (picked == opts[^2]) Ui.Share(vc, final);
            else Ui.ShowInFiles(Ui.Documents);
            return;
        }
    }

    private sealed class Reporter(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }

    // ───────── iPhone → komputer ─────────

    /// <summary>Jeden plik – bez zmian; kilka – najpierw ZIP (jak na komputerze i Androidzie).</summary>
    public static async Task Send(UIViewController vc, List<string> files)
    {
        string file = files[0];
        string? temp = null;
        if (files.Count > 1)
        {
            temp = Ui.TempDir("send");
            var zip = Path.Combine(temp, LanProtocol.SafeFileName(L.T("Pliki z telefonu") + $" {DateTime.Now:yyyy-MM-dd HH-mm}") + ".zip");
            var (ok, _) = await Ui.Run(vc, L.T("Pakowanie do wysłania"), (busy, ct) =>
            {
                ArchiveService.Create(zip, files, new CreateOptions { Format = OutputFormat.Zip, Level = 3 }, busy.Progress, ct);
                return true;
            });
            if (!ok) { Ui.TryDelete(temp); return; }
            file = zip;
        }
        try { await ShareOnNetwork(vc, file, Path.GetFileName(file)); }
        finally { Ui.TryDelete(temp); }
    }

    /// <summary>Okno z kodem – działa, dopóki komputer nie pobierze pliku, kod nie wygaśnie albo użytkownik nie zakończy.</summary>
    public static Task ShareOnNetwork(UIViewController vc, string file, string name)
    {
        var s = new SendViewController(file, name);
        var nav = new UINavigationController(s) { ModalPresentationStyle = UIModalPresentationStyle.FormSheet };
        nav.NavigationBar.TintColor = Ui.Orange;
        vc.PresentViewController(nav, true, null);
        return s.Closed;
    }
}

/// <summary>Ekran wysyłania: duży kod, stan, adres IP do ręcznego wpisania na komputerze.</summary>
internal sealed class SendViewController : UIViewController
{
    private readonly string _file, _name;
    private LanSender? _sender;
    private NSTimer? _timer;
    private readonly TaskCompletionSource _closed = new();
    private readonly UILabel _code = new(), _info = new(), _status = new(), _addr = new();
    private readonly UIProgressView _bar = new(UIProgressViewStyle.Default);
    private UIButton _again = null!;

    public Task Closed => _closed.Task;

    public SendViewController(string file, string name) { _file = file; _name = name; }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        Title = L.T("Wyślij na inne urządzenie");
        View!.BackgroundColor = UIColor.SystemBackground;
        NavigationItem.RightBarButtonItem = new UIBarButtonItem(UIBarButtonSystemItem.Done, (_, _) => DismissViewController(true, null));

        var howTo = new UILabel
        {
            Text = L.T("Na drugim urządzeniu otwórz Pakera, wybierz „Odbierz plik” i wpisz kod:"),
            Lines = 0, TextAlignment = UITextAlignment.Center, Font = UIFont.SystemFontOfSize(15), TextColor = UIColor.SecondaryLabel,
        };
        _code.Font = UIFont.MonospacedDigitSystemFontOfSize(64, UIFontWeight.Bold);
        _code.TextAlignment = UITextAlignment.Center;
        _info.TextAlignment = UITextAlignment.Center;
        _info.LineBreakMode = UILineBreakMode.MiddleTruncation;
        _info.Font = UIFont.SystemFontOfSize(15);
        _status.Lines = 0;
        _status.TextAlignment = UITextAlignment.Center;
        _status.Font = UIFont.SystemFontOfSize(15);
        _bar.ProgressTintColor = Ui.Orange;
        _bar.Hidden = true;
        _addr.Lines = 0;
        _addr.TextAlignment = UITextAlignment.Center;
        _addr.Font = UIFont.SystemFontOfSize(13);
        _addr.TextColor = UIColor.SecondaryLabel;
        var cfg = UIButtonConfiguration.TintedButtonConfiguration;
        cfg.Title = L.T("Nowy kod");
        _again = UIButton.GetButton(cfg, null);
        _again.Hidden = true;
        _again.TouchUpInside += (_, _) => Start();

        var stack = new UIStackView(new UIView[] { howTo, _code, _info, _status, _bar, _addr, _again })
        {
            Axis = UILayoutConstraintAxis.Vertical, Spacing = 14, TranslatesAutoresizingMaskIntoConstraints = false,
        };
        View.AddSubview(stack);
        var g = View.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints(new[]
        {
            stack.TopAnchor.ConstraintEqualTo(g.TopAnchor, 24),
            stack.LeadingAnchor.ConstraintEqualTo(g.LeadingAnchor, 24),
            stack.TrailingAnchor.ConstraintEqualTo(g.TrailingAnchor, -24),
        });
        Start();
    }

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        UIApplication.SharedApplication.IdleTimerDisabled = true; // ekran nie gaśnie w trakcie wysyłania
        _timer ??= NSTimer.CreateRepeatingScheduledTimer(0.25, _ => Tick());
    }

    public override void ViewDidDisappear(bool animated)
    {
        base.ViewDidDisappear(animated);
        if (IsBeingDismissed || NavigationController?.IsBeingDismissed == true)
        {
            _timer?.Invalidate();
            _timer = null;
            _sender?.Stop();
            UIApplication.SharedApplication.IdleTimerDisabled = false;
            _closed.TrySetResult();
        }
    }

    private void Start()
    {
        _sender?.Stop();
        _sender = null;
        try
        {
            var s = new LanSender(_file, _name, UIDevice.CurrentDevice.Name);
            s.Start();
            _sender = s;
        }
        catch (Exception e)
        {
            _code.Text = "—";
            _status.Text = L.T("Nie udało się udostępnić pliku w sieci:") + "\n" + e.Message;
            _again.Hidden = false;
            return;
        }
        _info.Text = $"{_sender.FileName}  •  {Ui.Size(_sender.FileSize)}";
        var ips = LanProtocol.LocalAddresses();
        var port = _sender.Port == LanProtocol.TcpPort ? "" : ":" + _sender.Port;
        _addr.Text = L.F("To urządzenie: {0}", _sender.DeviceName) + "\n" +
                     (ips.Count == 0 ? L.T("Brak połączenia z siecią lokalną.") : L.F("Adres do ręcznego wpisania: {0}", string.Join(", ", ips.Take(2).Select(i => i + port)))) + "\n\n" +
                     L.T("Jeśli drugie urządzenie nie widzi iPhone'a na liście, wpisz ten adres w polu „albo adres urządzenia”.");
        Tick();
    }

    private void Tick()
    {
        var s = _sender;
        if (s == null) return;
        var st = s.State;
        bool active = st is LanSendState.Waiting or LanSendState.Sending;
        _code.Text = active ? string.Join(" ", s.Code.ToCharArray()) : "—";
        _code.TextColor = active ? Ui.Orange : st == LanSendState.Done ? UIColor.SystemGreen : UIColor.SystemGray;
        _bar.Hidden = st != LanSendState.Sending;
        _again.Hidden = st is not (LanSendState.Expired or LanSendState.Locked);
        _status.TextColor = st == LanSendState.Locked || (st == LanSendState.Waiting && s.AttemptsLeft < LanProtocol.MaxAttempts)
            ? UIColor.SystemRed : st == LanSendState.Done ? UIColor.SystemGreen : UIColor.Label;
        switch (st)
        {
            case LanSendState.Waiting:
                var left = s.ExpiresUtc - DateTime.UtcNow;
                if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                _status.Text = L.F("Czekam na drugie urządzenie… Kod ważny jeszcze {0}.", $"{(int)left.TotalMinutes}:{left.Seconds:00}") + "\n" +
                               (s.AttemptsLeft < LanProtocol.MaxAttempts ? L.F("Błędny kod! Pozostałe próby: {0}", s.AttemptsLeft) : L.F("Pozostałe próby: {0}", s.AttemptsLeft));
                break;
            case LanSendState.Sending:
                _bar.SetProgress(s.FileSize == 0 ? 1f : (float)s.BytesSent / s.FileSize, false);
                _status.Text = L.F("Wysyłanie do {0}… {1} z {2}", s.Receiver ?? "", Ui.Size(s.BytesSent), Ui.Size(s.FileSize));
                break;
            case LanSendState.Done: _status.Text = L.T("Gotowe! Drugie urządzenie odebrało plik."); break;
            case LanSendState.Expired: _status.Text = L.T("Kod wygasł – plik nie jest już udostępniany."); break;
            case LanSendState.Locked: _status.Text = L.T("Trzy razy wpisano zły kod – plik przestał być udostępniany."); break;
            case LanSendState.Stopped: _status.Text = L.T("Udostępnianie zatrzymane."); break;
        }
    }
}
