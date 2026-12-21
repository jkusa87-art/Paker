using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Paker.Core;

internal static class AndroidHostProbe
{
    public static async Task Run()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var ct = timeout.Token;
        string folder = Path.Combine(Path.GetTempPath(), "paker-emulator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var bytes = Enumerable.Range(0, 100_017).Select(i => (byte)(i % 251)).ToArray();
            var expected = Convert.ToHexString(SHA256.HashData(bytes));
            var path = Path.Combine(folder, "paker-native-ci.bin");
            File.WriteAllBytes(path, bytes);
            using (var sender = new LanSender(path, code: "123"))
            {
                sender.Start(47322, 0);
                if (sender.Port != 47322) throw new IOException("Unexpected host sender port");
                Console.WriteLine("READY_HOST"); Console.Out.Flush();
                while (sender.State != LanSendState.Done) { ct.ThrowIfCancellationRequested(); await Task.Delay(100, ct); }
                if (!sender.IntegrityVerified) throw new IOException("Android failed to verify file");
            }
            // adb forward is established before test start; wait for its Android listener.
            var endpoint = new IPEndPoint(IPAddress.Loopback, 47323);
            var part = Path.Combine(folder, "reply.part"); var final = Path.Combine(folder, "reply.bin");
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var r = await LanReceiver.ReceiveVerifiedAsync(endpoint, "456",
                        (offer, _) => Task.FromResult(offer.FileName == "paker-native-reply.bin" && offer.Size == bytes.Length),
                        _ => File.Create(part),
                        (_, digest, cancel) => { if (digest != expected) throw new IOException("Unexpected Android fixture"); File.Move(part, final); LanSavedFile.Check(final, digest, cancel); return Task.CompletedTask; }, ct: ct);
                    if (r.Status == LanReceiveStatus.ProtocolUnavailable) { await Task.Delay(200, ct); continue; }
                    if (!r.Verified || !r.SenderConfirmed || !File.ReadAllBytes(final).SequenceEqual(bytes)) throw new IOException("Android -> host failed");
                    break;
                }
                catch (SocketException) { await Task.Delay(200, ct); }
                catch (IOException) when (!File.Exists(part) && !File.Exists(final)) { await Task.Delay(200, ct); }
            }
            Console.WriteLine("PASS_HOST");
        }
        finally { Directory.Delete(folder, true); }
    }
}
