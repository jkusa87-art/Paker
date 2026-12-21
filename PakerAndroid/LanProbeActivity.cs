#if DEBUG && LAN_TRANSFER_TEST
using Android.App;
using Android.Content;
using Android.OS;
using Android.Provider;
using Android.Graphics;
using Android.Util;
using Paker.Core;
using System.Net;
using Path = System.IO.Path;
using System.Security.Cryptography;

namespace Paker.Droid;

// Compiled only into the isolated, debug CI APK. Never included in production releases.
[Activity(Name = "io.github.jkusa87art.paker.LanProbeActivity", Exported = true)]
public sealed class LanProbeActivity : Activity
{
    private const string Tag = "PAKER_LAN_TEST";
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        Log.Info(Tag, "START activity");
        _ = Task.Run(RunProbe);
    }

    private async Task RunProbe()
    {
        string? work = null;
        try
        {
            Log.Info(Tag, "START probe");
            work = Path.Combine(CacheDir!.AbsolutePath, "lan-native-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var ct = timeout.Token;
            var bytes = Enumerable.Range(0, 100_017).Select(i => (byte)(i % 251)).ToArray();
            string expected = Convert.ToHexString(SHA256.HashData(bytes));
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var qr = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, 47322, token, DateTime.UtcNow.AddMinutes(5))!;
            using (var bitmap = Bitmap.CreateBitmap(LanQrImage.Render(qr, 400), 400, 400, Bitmap.Config.Argb8888!)!)
            using (var jpeg = new MemoryStream())
            {
                if (!bitmap.Compress(Bitmap.CompressFormat.Jpeg!, 85, jpeg)) throw new IOException("JPEG encode failed");
                using var decoded = BitmapFactory.DecodeByteArray(jpeg.ToArray(), 0, (int)jpeg.Length)!;
                int[] pixels = new int[decoded.Width * decoded.Height];
                decoded.GetPixels(pixels, 0, decoded.Width, 0, 0, decoded.Width, decoded.Height);
                if (LanQrImage.Decode(pixels, decoded.Width, decoded.Height)?.Token != token) throw new IOException("Native Android QR decoding failed");
            }

            var luma = LanQrImage.Render(qr, 400).Select(p => (byte)(p & 255)).ToArray();
            if (!LanQr.TryParse(LanQrImage.DecodeLuma(luma, 400, 400), out var scan) || scan!.Token != token)
                throw new IOException("Native Android luminance QR failed");
            Log.Info(Tag, "QR_OK");
            Log.Info(Tag, "LUMA_OK");
            // Desktop host -> Android. Confirm actual MediaStore destination before transport ACK.
            const string name = "paker-native-ci.bin";
            var temporary = Path.Combine(work, name);
            var received = await LanReceiver.ReceiveVerifiedAsync(new IPEndPoint(IPAddress.Parse("10.0.2.2"), 47322), "123",
                (offer, _) => Task.FromResult(offer.FileName == name && offer.Size == bytes.Length),
                _ => File.Create(temporary),
                (_, digest, cancel) =>
                {
                    if (digest != expected) throw new IOException("Unexpected incoming fixture");
                    Storage.SaveVerifiedDownload(this, temporary, digest, cancel);
                    return Task.CompletedTask;
                }, ct: ct);
            if (!received.Verified || !received.SenderConfirmed) throw new IOException("Desktop -> Android confirmation failed");
            var resolver = ContentResolver!;
            using (var cursor = resolver.Query(MediaStore.Downloads.ExternalContentUri, new[] { "_id", "_display_name", "relative_path" }, "_display_name=?", new[] { name }, null))
            {
                if (cursor == null || !cursor.MoveToFirst() || cursor.GetString(1) != name || !cursor.GetString(2)!.Contains("Paker")) throw new IOException("MediaStore destination missing");
                var uri = ContentUris.WithAppendedId(MediaStore.Downloads.ExternalContentUri, cursor.GetLong(0))!;
                using (var final = resolver.OpenInputStream(uri)!) LanSavedFile.Check(final, expected, ct);
                resolver.Delete(uri, null, null);
            }

            Log.Info(Tag, "DOWNLOAD_OK");
            // Android -> desktop host through adb forwarding.
            var outgoing = Path.Combine(work, "paker-native-reply.bin"); File.WriteAllBytes(outgoing, bytes);
            using var sender = new LanSender(outgoing, code: "456");
            sender.Start(47323, 0);
            if (sender.Port != 47323) throw new IOException("Unexpected test sender port");
            Log.Info(Tag, "READY_SEND");
            while (sender.State != LanSendState.Done) { ct.ThrowIfCancellationRequested(); await Task.Delay(100, ct); }
            if (!sender.IntegrityVerified) throw new IOException("Android -> desktop acknowledgement not verified");
            Log.Info(Tag, "PASS");
        }
        catch (Exception ex) { Log.Error(Tag, "FAIL " + ex); }
        finally { try { if (work != null) Directory.Delete(work, true); } catch { } }
    }
}
#endif
