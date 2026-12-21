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

    private async Task ReceiveFromComputer()
    {
        // Android 9 i starsze: zapis do Pobranych wymaga zgody
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) &&
            CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) != Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.WriteExternalStorage }, 1);
            await Dialogs.Info(this, L.T("Uprawnienia"), L.T("Zezwól Pakerowi na zapis plików i spróbuj ponownie."));
            return;
        }

        while (true)
        {
            var (ok, peers) = await Run(L.T("Szukam urządzeń w sieci…"), (_, busy, ct) =>
                LanReceiver.DiscoverAsync(TimeSpan.FromSeconds(2.5), ct).GetAwaiter().GetResult(), usePassword: false, indeterminate: true);
            if (!ok || peers == null) return;

            var options = peers.Select(p => $"💻  {p.Name}  ({p.EndPoint.Address})").ToList();
            options.Add(L.T("⌨  Wpisz adres urządzenia…"));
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

    private async Task DownloadFrom(IPEndPoint ep, string pcName)
    {
        string? message = null;
        while (true)
        {
            var code = await Dialogs.Code(this, pcName, message);
            if (code == null) return;
            code = code.Trim();
            if (!LanProtocol.IsValidCode(code))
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
                if (result.Status == LanReceiveStatus.ProtocolUnavailable && Confirm(L.T("Starsza wersja Pakera. Odebrać bez zdalnej weryfikacji integralności?"), ct).GetAwaiter().GetResult())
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

    /// <summary>Postęp bez przełączania wątków (Busy.Set jest bezpieczne z dowolnego wątku).</summary>
    private sealed class Reporter<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
