using System.Net;
using Android.Content;
using Android.Content.PM;
using Android.Widget;
using Paker.Core;

namespace Paker.Droid;

// „Pobierz plik” – odbiór pliku wysłanego z komputera („Wyślij przez Paker”) w tej samej sieci Wi-Fi.
public partial class MainActivity
{
    private const string PrefLastAddress = "lastPcAddress";

    private bool _lanReceiving;
    private bool _lanSharing;
    private int _runningWork;
    private bool _handlingIntent;

    private async Task<bool> CheckReceiveStorage()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) &&
            CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) != Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.WriteExternalStorage }, 1);
            await Dialogs.Info(this, L.T("Uprawnienia"), L.T("Zezwól Pakerowi na zapis plików i spróbuj ponownie."));
            return false;
        }
        return true;
    }

    private async Task ReceiveFromComputer()
    {
        if (_lanReceiving || _lanSharing || _runningWork != 0 || _handlingIntent || _pending.Count != 0) return;
        _lanReceiving = true;
        try { if (await CheckReceiveStorage()) await ReceiveFromComputerCore(); }
        finally { _lanReceiving = false; }
    }

    private async Task ReceiveFromComputerCore()
    {

        while (true)
        {
            var (ok, peers) = await Run(L.T("Szukam urządzeń w sieci…"), (_, busy, ct) =>
                LanReceiver.DiscoverAsync(TimeSpan.FromSeconds(2.5), ct).GetAwaiter().GetResult(), usePassword: false, indeterminate: true);
            if (!ok || peers == null) return;

            var options = peers.Select(p => $"💻  {p.Name}  ({p.EndPoint.Address})").ToList();
            options.Add(L.T("⌨  Wpisz adres urządzenia…"));
            options.Add(L.T("📷  Zeskanuj QR aparatem"));
            options.Add(L.T("🖼  Odczytaj QR ze zdjęcia"));
            options.Add(L.T("🔄  Szukaj ponownie"));
            var title = peers.Count > 0 ? L.T("Wybierz urządzenie") : L.T("Nie znaleziono urządzenia z otwartym oknem „Wyślij przez Paker”");
            var c = await Dialogs.Choose(this, title, options.ToArray());
            if (c < 0) return;
            if (c == options.Count - 1) continue; // szukaj ponownie

            if (c < peers.Count)
            {
                await DownloadFrom(peers[c].EndPoint, peers[c].Name);
                return;
            }

            if (c == peers.Count + 1 || c == peers.Count + 2)
            {
                var invitation = await ReadLanQr(c == peers.Count + 1);
                if (invitation == null) continue;
                await ReceiveInvitation(invitation);
                return;
            }

            // ręczny adres (gdy wyszukiwanie jest blokowane przez router lub zaporę)
            var prefs = GetSharedPreferences("paker", FileCreationMode.Private)!;
            var text = await Dialogs.Text(this, L.T("Adres urządzenia"),
                L.T("Wpisz adres pokazany w oknie „Wyślij przez Paker” na drugim urządzeniu, np. 192.168.1.10"),
                prefs.GetString(PrefLastAddress, "") ?? "", "192.168.1.10");
            if (text == null) continue;
            if (!LanProtocol.TryParseEndPoint(text, out var ep))
            {
                await Dialogs.Info(this, L.T("Błąd"), L.T("To nie jest poprawny adres IP (np. 192.168.1.10 albo 192.168.1.10:47322)."));
                continue;
            }
            prefs.Edit()!.PutString(PrefLastAddress, text.Trim())!.Apply();
            await DownloadFrom(ep, ep.Address.ToString());
            return;
        }
    }

    // Same confirmation path for internal scanner, gallery and an external URI.
    // The local subnet and expiry are checked again after the user confirms.
    private async Task ReceiveInvitation(LanQrInvitation invitation)
    {
        var endpoint = invitation.EndPoints.FirstOrDefault(e => LanQr.IsLocalPeer(e.Address));
        if (endpoint == null)
        {
            await Dialogs.Info(this, L.T("Kod QR"), L.T("Urządzenie nie jest w tej samej sieci lokalnej."));
            return;
        }
        if (invitation.Expires <= DateTimeOffset.UtcNow)
        {
            await Dialogs.Info(this, L.T("Kod QR"), L.T("Nieprawidłowy lub wygasły kod QR Pakera."));
            return;
        }
        // Do not dial a network endpoint or reveal a token merely because
        // another app handed us a URI. The file offer has its own confirmation.
        if (!await Dialogs.Confirm(this, L.T("Kod QR"), L.F("Połączyć się z urządzeniem {0}?", endpoint.Address),
                L.T("Odbierz"), L.T("Anuluj"))) return;
        if (invitation.Expires <= DateTimeOffset.UtcNow || !LanQr.IsLocalPeer(endpoint.Address))
        {
            await Dialogs.Info(this, L.T("Kod QR"), L.T("Nieprawidłowy lub wygasły kod QR Pakera."));
            return;
        }
        await DownloadFrom(endpoint, endpoint.Address.ToString(), invitation.Token);
    }

    private async Task ReceiveLanLink(string payload)
    {
        if (!LanQr.TryParse(payload, out var invitation) || invitation == null)
        {
            await Dialogs.Info(this, L.T("Kod QR"), L.T("Nieprawidłowy lub wygasły kod QR Pakera."));
            return;
        }
        _lanReceiving = true;
        try { if (await CheckReceiveStorage()) await ReceiveInvitation(invitation); }
        finally { _lanReceiving = false; }
    }

    private async Task<LanQrInvitation?> ReadLanQr(bool camera)
    {
        try
        {
            string? payload;
            if (camera)
            {
                var response = await StartForResult(new Intent(this, typeof(LanQrScanActivity)));
                if (response == null) return null; // user canceled, no error toast
                var error = response.GetStringExtra(LanQrScanActivity.ErrorKey);
                if (error != null)
                {
                    await Dialogs.Info(this, L.T("Kod QR"), L.T(error == "permission"
                        ? "Brak zgody na aparat. Możesz wybrać zdjęcie lub wpisać kod."
                        : "Aparat niedostępny. Możesz wybrać zdjęcie lub wpisać kod."));
                    return null;
                }
                payload = response.GetStringExtra(LanQrScanActivity.PayloadKey);
            }
            else
            {
                using var intent = new Intent(Intent.ActionOpenDocument);
                intent.AddCategory(Intent.CategoryOpenable);
                intent.SetType("image/*");
                var uri = (await StartForResult(intent))?.Data;
                if (uri == null) return null;
                payload = await Task.Run(() => DecodeQrPhoto(uri));
            }
            if (LanQr.TryParse(payload, out var invitation)) return invitation;
            await Dialogs.Info(this, L.T("Kod QR"), L.T(payload == null
                ? "Nie znaleziono kodu QR na zdjęciu."
                : "Nieprawidłowy lub wygasły kod QR Pakera."));
        }
        catch
        {
            // Never leak session payload or image metadata in a diagnostic.
            await Dialogs.Info(this, L.T("Kod QR"), L.T("Nie można odczytać obrazu. Spróbuj ponownie lub wpisz kod."));
        }
        return null;
    }

    private string? DecodeQrPhoto(Android.Net.Uri imageUri)
    {
        using var bounds = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        using (var input = ContentResolver!.OpenInputStream(imageUri))
            Android.Graphics.BitmapFactory.DecodeStream(input, null, bounds);
        if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0 || bounds.OutWidth > 24000 || bounds.OutHeight > 24000 ||
            (long)bounds.OutWidth * bounds.OutHeight > 100_000_000) throw new IOException("Image bounds");

        string? Read(Android.Graphics.Bitmap? bitmap)
        {
            if (bitmap == null || (long)bitmap.Width * bitmap.Height > 4_000_000) return null;
            var pixels = new int[bitmap.Width * bitmap.Height];
            bitmap.GetPixels(pixels, 0, bitmap.Width, 0, 0, bitmap.Width, bitmap.Height);
            return LanQrImage.DecodeText(pixels, bitmap.Width, bitmap.Height);
        }

        int sample = 1;
        while ((long)((bounds.OutWidth + sample - 1) / sample) * ((bounds.OutHeight + sample - 1) / sample) > 4_000_000) sample *= 2;
        using (var options = new Android.Graphics.BitmapFactory.Options { InSampleSize = sample })
        using (var stream = ContentResolver!.OpenInputStream(imageUri))
        using (var bitmap = Android.Graphics.BitmapFactory.DecodeStream(stream, null, options))
        {
            var found = Read(bitmap);
            if (found != null) return found;
        }

        // If a QR is small on a high-resolution photo of a monitor, the first
        // pass may have erased its modules. Retry a bounded central crop at
        // higher resolution, not an unbounded allocation of the original photo.
        if (sample <= 1) return null;
#pragma warning disable CS0618
        using var regionStream = ContentResolver!.OpenInputStream(imageUri);
        using var decoder = Android.Graphics.BitmapRegionDecoder.NewInstance(regionStream!, false);
#pragma warning restore CS0618
        if (decoder == null) return null;
        int w = Math.Min(1900, bounds.OutWidth), h = Math.Min(1900, bounds.OutHeight);
        int x = (bounds.OutWidth - w) / 2, y = (bounds.OutHeight - h) / 2;
        using var rect = new Android.Graphics.Rect(x, y, x + w, y + h);
        using var cropOptions = new Android.Graphics.BitmapFactory.Options { InSampleSize = 1 };
        using var crop = decoder.DecodeRegion(rect, cropOptions);
        return Read(crop);
    }

    private async Task DownloadFrom(IPEndPoint ep, string pcName, string? qrToken = null)
    {
        string? message = null;
        while (true)
        {
            var code = qrToken ?? await Dialogs.Code(this, pcName, message);
            if (code == null) return;
            code = code.Trim();
            if (!LanProtocol.IsValidCode(code) && !LanQr.IsToken(code))
            {
                message = L.T("Kod składa się z 3 cyfr.");
                continue;
            }

            var dir = System.IO.Path.Combine(CacheRoot, "recv");
            Storage.TryDelete(dir);
            Directory.CreateDirectory(dir);
            string? path = null;
            long total = 0;
            Task<bool> Confirm(string text, CancellationToken ct)
            {
                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                RunOnUiThread(async () =>
                {
                    try { tcs.TrySetResult(!ct.IsCancellationRequested && await Dialogs.Choose(this, text, new[] { L.T("Odbierz"), L.T("Anuluj") }) == 0); }
                    catch (Exception ex) { tcs.TrySetException(ex); }
                });
                return tcs.Task.WaitAsync(ct);
            }
            var (ok, res) = await Run(L.T("Pobieranie z drugiego urządzenia"), (_, busy, ct) =>
            {
                Stream Open(string name, long size)
                {
                    path = System.IO.Path.Combine(dir, name);
                    total = size;
                    busy.Set(0, name);
                    return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                }
                Task Commit(string? digest, CancellationToken token)
                {
                    Storage.SaveVerifiedDownload(this, path!, digest ?? LanSavedFile.Digest(path!, token), token);
                    return Task.CompletedTask;
                }
                var progress = new Reporter<long>(b => busy.Set(total == 0 ? 100 : (int)(b * 100 / total), $"{Ui.Size(b)} / {Ui.Size(total)}"));
                var result = LanReceiver.ReceiveVerifiedAsync(ep, code,
                    (offer, token) => Confirm(L.F("Odebrać {0} ({1}) od {2}?", offer.FileName, Ui.Size(offer.Size), offer.Sender), token),
                    offer => Open(offer.FileName, offer.Size), (_, digest, token) => Commit(digest, token), progress, ct).GetAwaiter().GetResult();
                if (qrToken == null && result.Status == LanReceiveStatus.ProtocolUnavailable && Confirm(L.T("Starsza wersja Pakera. Odebrać bez zdalnej weryfikacji integralności?"), ct).GetAwaiter().GetResult())
                    result = LanReceiver.ReceiveAsync(ep, code, Open, progress, ct, () => Commit(null, ct)).GetAwaiter().GetResult();
                return result;
            }, usePassword: false, lift: LiftMode.Grow);
            if (!ok || res == null) return;

            switch (res.Status)
            {
                case LanReceiveStatus.Declined:
                case LanReceiveStatus.ProtocolUnavailable:
                    return;
                case LanReceiveStatus.WrongCode when res.AttemptsLeft > 0:
                    message = L.F("Zły kod. Pozostałe próby: {0}", res.AttemptsLeft);
                    if (qrToken != null) { await Dialogs.Info(this, L.T("Kod QR"), message); return; }
                    continue;
                case LanReceiveStatus.WrongCode:
                case LanReceiveStatus.Gone:
                    await Dialogs.Info(this, L.T("Plik niedostępny"),
                        L.T("Ten plik nie jest już udostępniany: kod wygasł, plik został już pobrany albo trzy razy wpisano zły kod.\n\n") +
                        L.T("Na drugim urządzeniu kliknij „Nowy kod” albo wyślij plik jeszcze raz."));
                    return;
                case LanReceiveStatus.Busy:
                    await Dialogs.Info(this, L.T("Plik jest pobierany"), L.T("Ktoś właśnie pobiera ten plik. Spróbuj ponownie za chwilę."));
                    return;
            }

            var file = path!;
            var name = res.FileName ?? System.IO.Path.GetFileName(file);
            if (res.Verified && res.SenderConfirmed) await ShowLanSuccess(name, res.Size);
            bool isArchive = ArchiveService.LooksLikeArchive(file);
            var opts = new List<string>();
            if (isArchive) opts.Add(L.T("📦  Otwórz w Pakerze"));
            opts.Add(L.T("📂  Otwórz"));
            opts.Add(L.T("📤  Udostępnij (wyślij)"));
            opts.Add(L.T("✔  OK – zapisano w Pobrane / Paker"));
            var choice = await Dialogs.Choose(this, (res.Verified && res.SenderConfirmed ? "👍 " + L.T("Przesłano pomyślnie") : L.T("Zapisano lokalnie – brak pełnego potwierdzenia nadawcy")) + "\n" + L.F("Odebrano: {0} ({1})", name, Ui.Size(res.Size)), opts.ToArray());
            if (choice < 0) return;
            var picked = opts[choice];
            if (isArchive && choice == 0)
            {
                var keep = System.IO.Path.Combine(CacheRoot, "in");
                Storage.TryDelete(keep);
                Directory.CreateDirectory(keep);
                var copy = System.IO.Path.Combine(keep, name);
                File.Copy(file, copy, true);
                await OpenArchiveFile(copy, name);
            }
            else if (picked == opts[^3])
            {
                try
                {
                    var i = new Intent(Intent.ActionView);
                    i.SetDataAndType(Storage.ProviderUri(this, file), Storage.MimeOf(name));
                    i.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
                    StartActivity(Intent.CreateChooser(i, L.T("Otwórz za pomocą")));
                }
                catch (Exception e) { await Dialogs.Info(this, L.T("Nie można otworzyć"), L.T("Brak aplikacji do otwarcia tego pliku.\n\n") + e.Message); }
            }
            else if (picked == opts[^2])
            {
                var s = new Intent(Intent.ActionSend);
                s.SetType(Storage.MimeOf(name));
                s.PutExtra(Intent.ExtraStream, Storage.ProviderUri(this, file));
                s.AddFlags(ActivityFlags.GrantReadUriPermission);
                StartActivity(Intent.CreateChooser(s, L.T("Udostępnij")));
            }
            return;
        }
    }

    private async Task ShowLanSuccess(string name, long size)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mark = new ImageView(this); var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        using var bitmap = Android.Graphics.Bitmap.CreateBitmap(LanSuccessMark.Render(128), 128, 128, Android.Graphics.Bitmap.Config.Argb8888!);
        mark.SetImageBitmap(bitmap);
        box.AddView(mark, new LinearLayout.LayoutParams(Dp(132), Dp(132)) { Gravity = Android.Views.GravityFlags.Center });
        box.AddView(new TextView(this) { Text = name + " • " + Ui.Size(size) + " • 100%", Gravity = Android.Views.GravityFlags.Center });
        var dialog = new Android.App.AlertDialog.Builder(this).SetTitle(L.T("Przesłano pomyślnie"))!
            .SetView(box)!.SetPositiveButton(L.T("Zamknij"), (_, _) => { })!.Create()!;
        dialog.SetOnDismissListener(new DismissAction(() => tcs.TrySetResult()));
        dialog.Show();
        await tcs.Task;
        mark.SetImageDrawable(null);
    }

    /// <summary>Postęp bez przełączania wątków (Busy.Set jest bezpieczne z dowolnego wątku).</summary>
    private sealed class Reporter<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
