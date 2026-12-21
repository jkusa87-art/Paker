using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Net.Wifi;
using Android.OS;
using Android.Views;
using Android.Widget;
using Paker.Core;
using AUri = Android.Net.Uri;

namespace Paker.Droid;

// „Wyślij plik na komputer” – telefon udostępnia plik w sieci Wi-Fi i pokazuje kod,
// który wpisuje się na komputerze (Paker → „Odbierz plik z innego urządzenia…”).
public partial class MainActivity
{
    /// <summary>Wybór plików z telefonu i wysłanie ich.</summary>
    private async Task PickFilesToSend()
    {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("*/*");
        i.PutExtra(Intent.ExtraAllowMultiple, true);
        var r = await StartForResult(i);
        if (r == null) return;
        var uris = new List<AUri>();
        if (r.ClipData != null)
            for (int k = 0; k < r.ClipData.ItemCount; k++) { var u = r.ClipData.GetItemAt(k)?.Uri; if (u != null) uris.Add(u); }
        else if (r.Data != null) uris.Add(r.Data);
        if (uris.Count > 0) await SendUris(uris);
    }

    private async Task SendUris(List<AUri> uris)
    {
        var dir = System.IO.Path.Combine(CacheRoot, "send", Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var (ok, files) = await Run(L.T("Wczytywanie plików"), (_, busy, ct) =>
            {
                var l = new List<string>();
                foreach (var u in uris) { ct.ThrowIfCancellationRequested(); busy.Set(l.Count * 100 / uris.Count, Storage.DisplayName(this, u)); l.Add(Storage.CopyToCache(this, u, dir, null, ct)); }
                return l;
            }, usePassword: false);
            if (!ok || files == null || files.Count == 0) return;
            await SendLocal(files, dir);
        }
        finally { Storage.TryDelete(dir); }
    }

    /// <summary>Jeden plik – bez zmian; kilka plików – najpierw ZIP (jak na komputerze).</summary>
    private async Task SendLocal(List<string> files, string workDir, string? displayName = null)
    {
        string file = files[0];
        if (files.Count > 1)
        {
            var zip = System.IO.Path.Combine(workDir, "zip", L.T("Pliki z telefonu") + $" {DateTime.Now:yyyy-MM-dd HH-mm}.zip");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(zip)!);
            var (ok, _) = await Run(L.T("Pakowanie do wysłania"), (_, busy, ct) =>
            {
                ArchiveService.Create(zip, files, new CreateOptions { Format = OutputFormat.Zip, Level = 3 }, busy.Progress, ct);
                return true;
            }, usePassword: false, lift: LiftMode.Grow);
            if (!ok) return;
            file = zip;
            displayName = null;
        }
        await ShareOnNetwork(file, displayName ?? System.IO.Path.GetFileName(file));
    }

    private string DeviceName()
    {
        try
        {
            var n = Android.Provider.Settings.Global.GetString(ContentResolver, "device_name");
            if (!string.IsNullOrWhiteSpace(n)) return n!;
        }
        catch { }
        var make = Build.Manufacturer ?? "";
        var model = Build.Model ?? "Android";
        return model.StartsWith(make, StringComparison.OrdinalIgnoreCase) || make.Length == 0 ? model : char.ToUpper(make[0]) + make[1..] + " " + model;
    }

    /// <summary>Okno z kodem – działa, dopóki komputer nie pobierze pliku, kod nie wygaśnie albo użytkownik nie zakończy.</summary>
    private async Task ShareOnNetwork(string file, string name)
    {
        if (_lanSharing || _lanReceiving) return;
        _lanSharing = true;
        try { await ShareOnNetworkCore(file, name); }
        finally { _lanSharing = false; }
    }

    private async Task ShareOnNetworkCore(string file, string name)
    {
        // Wiele telefonów odfiltrowuje pakiety rozgłoszeniowe (wyszukiwanie z komputera), gdy nie ma tej blokady.
        WifiManager.MulticastLock? mlock = null;
        try
        {
            var wifi = (WifiManager?)ApplicationContext!.GetSystemService(WifiService);
            mlock = wifi?.CreateMulticastLock("paker-send");
            mlock?.SetReferenceCounted(false);
            mlock?.Acquire();
        }
        catch { mlock = null; }
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        LanSender? sender = null;
        var tcs = new TaskCompletionSource();
        var handler = new Handler(Looper.MainLooper!);
        bool closed = false;

        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(22), Dp(8), Dp(22), Dp(4));
        var howTo = new TextView(this) { Text = L.T("Na drugim urządzeniu otwórz Pakera, wybierz „Odbierz plik”, zeskanuj QR lub wpisz kod:"), TextSize = 14 };
        var code = new TextView(this) { TextSize = 54, Gravity = GravityFlags.Center };
        code.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        code.SetTextColor(Orange);
        code.LetterSpacing = 0.25f;
        var qr = new ImageView(this) { Visibility = ViewStates.Gone };
        qr.LayoutParameters = new LinearLayout.LayoutParams(Dp(248), Dp(248)) { Gravity = GravityFlags.Center };
        Bitmap? qrBitmap = null; string? qrPayload = null;
        var thumb = new ImageView(this) { Visibility = ViewStates.Gone };
        thumb.LayoutParameters = new LinearLayout.LayoutParams(Dp(132), Dp(132)) { Gravity = GravityFlags.Center };
        using var markBitmap = Bitmap.CreateBitmap(LanSuccessMark.Render(128), 128, 128, Bitmap.Config.Argb8888!);
        thumb.SetImageBitmap(markBitmap);
        var info = new TextView(this) { TextSize = 14, Gravity = GravityFlags.Center };
        info.SetSingleLine(true);
        info.Ellipsize = Android.Text.TextUtils.TruncateAt.Middle;
        var status = new TextView(this) { TextSize = 14, Gravity = GravityFlags.Center };
        status.SetPadding(0, Dp(10), 0, Dp(4));
        var bar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000, Visibility = ViewStates.Gone };
        var addr = new TextView(this) { TextSize = 12, Gravity = GravityFlags.Center };
        addr.SetTextColor(Color.Gray);
        addr.SetPadding(0, Dp(8), 0, 0);
        foreach (var v in new View[] { howTo, code, qr, thumb, info, status, bar, addr }) box.AddView(v);
        var scroll = new ScrollView(this);
        scroll.AddView(box);

        var dlg = new AlertDialog.Builder(this)
            .SetTitle(L.T("Wyślij na inne urządzenie"))!
            .SetView(scroll)!
            .SetCancelable(false)!
            .SetNegativeButton(L.T("Zakończ"), (_, _) => { })!
            .SetNeutralButton(L.T("Nowy kod"), (_, _) => { })!
            .Create()!;
        dlg.Show();
        var neutral = dlg.GetButton((int)DialogButtonType.Neutral)!;
        var negative = dlg.GetButton((int)DialogButtonType.Negative)!;
        neutral.Visibility = ViewStates.Gone;

        bool Start()
        {
            sender?.Stop();
            qr.SetImageDrawable(null); qrBitmap?.Dispose(); qrBitmap = null; qrPayload = null; qr.Visibility = ViewStates.Gone;
            try
            {
                sender = new LanSender(file, name, DeviceName());
                sender.Start();
            }
            catch (Exception e)
            {
                sender = null;
                code.Text = "—";
                status.Text = L.T("Nie udało się udostępnić pliku w sieci:") + "\n" + e.Message;
                return false;
            }
            info.Text = $"{sender.FileName}  •  {Ui.Size(sender.FileSize)}";
            var ips = LanProtocol.LocalAddresses();
            var port = sender.Port == LanProtocol.TcpPort ? "" : ":" + sender.Port;
            addr.Text = L.F("To urządzenie: {0}", sender.DeviceName) + "\n" +
                        (ips.Count == 0 ? L.T("Brak połączenia z siecią lokalną.") : L.F("Adres do ręcznego wpisania: {0}", string.Join(", ", ips.Take(2).Select(i => i + port))));
            return true;
        }

        void Tick()
        {
            if (closed) return;
            var s = sender;
            if (s != null)
            {
                var st = s.State;
                bool active = st is LanSendState.Waiting or LanSendState.Sending;
                var payload = st == LanSendState.Waiting ? s.GetQrPayload() : null;
                if (payload != qrPayload)
                {
                    qr.SetImageDrawable(null); qrBitmap?.Dispose(); qrBitmap = null; qrPayload = payload;
                    if (payload != null)
                    {
                        try { const int size = 372; qrBitmap = Bitmap.CreateBitmap(LanQrImage.Render(payload, size), size, size, Bitmap.Config.Argb8888!); qr.SetImageBitmap(qrBitmap); }
                        catch { qrPayload = null; }
                    }
                }
                qr.Visibility = qrBitmap != null ? ViewStates.Visible : ViewStates.Gone;
                bool verifiedSuccess = st == LanSendState.Done && s.IntegrityVerified;
                thumb.Visibility = verifiedSuccess ? ViewStates.Visible : ViewStates.Gone;
                code.Visibility = howTo.Visibility = verifiedSuccess ? ViewStates.Gone : ViewStates.Visible;
                code.Text = active ? s.Code : st == LanSendState.Done && s.IntegrityVerified ? "👍" : "—";
                code.SetTextColor(active ? Orange : st == LanSendState.Done && s.IntegrityVerified ? Color.ParseColor("#E8711C") : Color.Gray);
                bar.Visibility = st == LanSendState.Sending ? ViewStates.Visible : ViewStates.Gone;
                neutral.Visibility = st is LanSendState.Expired or LanSendState.Locked || st == LanSendState.Waiting && s.LastTransferFailed ? ViewStates.Visible : ViewStates.Gone;
                negative.Text = active ? L.T("Zakończ") : L.T("Zamknij");
                status.SetTextColor(st is LanSendState.Locked || (st == LanSendState.Waiting && (s.LastTransferFailed || s.AttemptsLeft < LanProtocol.MaxAttempts))
                    ? Color.ParseColor(Dark ? "#FF9A92" : "#B22222") : Color.ParseColor(Dark ? "#F0F0F0" : "#333333"));
                switch (st)
                {
                    case LanSendState.Waiting:
                        var left = s.ExpiresUtc - DateTime.UtcNow;
                        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                        status.Text = L.F("Czekam na drugie urządzenie… Kod ważny jeszcze {0}.", $"{(int)left.TotalMinutes}:{left.Seconds:00}") + "\n" +
                                      (s.AttemptsLeft < LanProtocol.MaxAttempts ? L.F("Błędny kod! Pozostałe próby: {0}", s.AttemptsLeft) : L.F("Pozostałe próby: {0}", s.AttemptsLeft));
                        if (s.LastTransferFailed) status.Text = L.T("Przesyłanie zostało przerwane.") + "\n" + status.Text;
                        break;
                    case LanSendState.Sending:
                        bar.Progress = s.FileSize == 0 ? 1000 : (int)Math.Clamp(s.BytesSent * 1000 / s.FileSize, 0, 1000);
                        status.Text = L.F("Wysyłanie do {0}… {1} z {2}", s.Receiver ?? "", Ui.Size(s.BytesSent), Ui.Size(s.FileSize));
                        break;
                    case LanSendState.Done:
                        status.Text = s.IntegrityVerified ? L.T("Przesłano pomyślnie") + " • 100%" : L.T("Odbiorca starszej wersji – brak weryfikacji zapisu.");
                        break;
                    case LanSendState.Expired:
                        status.Text = L.T("Kod wygasł – plik nie jest już udostępniany.");
                        break;
                    case LanSendState.Locked:
                        status.Text = L.T("Trzy razy wpisano zły kod – plik przestał być udostępniany.");
                        break;
                    case LanSendState.Stopped:
                        status.Text = L.T("Udostępnianie zatrzymane.");
                        break;
                }
            }
            handler.PostDelayed(Tick, 250);
        }

        neutral.Click += (_, _) => Start();
        negative.Click += (_, _) => dlg.Dismiss();
        dlg.SetOnDismissListener(new DismissAction(() =>
        {
            closed = true;
            thumb.SetImageDrawable(null);
            qr.SetImageDrawable(null); qrBitmap?.Dispose();
            handler.RemoveCallbacksAndMessages(null);
            sender?.Stop();
            tcs.TrySetResult();
        }));
        if (!Start()) neutral.Visibility = ViewStates.Visible;
        Tick();
        await tcs.Task;

        Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        try { mlock?.Release(); } catch { }
    }

    private sealed class DismissAction(Action a) : Java.Lang.Object, IDialogInterfaceOnDismissListener
    {
        public void OnDismiss(IDialogInterface? dialog) => a();
    }
}
