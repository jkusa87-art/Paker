using Paker.Core;
using System.Net;
using System.Security.Cryptography;

if (args.Contains("--android-host")) { await AndroidHostProbe.Run(); return; }

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var root = Path.Combine(Path.GetTempPath(), "paker-transfer-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var source = Path.Combine(root, "origin.bin");
    var bytes = RandomNumberGenerator.GetBytes(256 * 1024 + 17);
    File.WriteAllBytes(source, bytes);
    string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    var now = DateTimeOffset.UtcNow;
    var qr = LanQr.Create(new[] { IPAddress.Parse("192.168.10.8"), IPAddress.Parse("8.8.8.8") }, 47322, token, now.AddMinutes(5).UtcDateTime);
    Check(LanQr.TryParse(qr, out var invite, now) && invite!.Token == token && invite.EndPoints.Count == 1, "QR round trip");
    Check(!LanQr.TryParse(qr, out _, now.AddMinutes(6)), "expired QR accepted");
    Check(!LanQr.TryParse(qr!.Replace("192.168.10.8", "8.8.8.8"), out _, now), "public endpoint accepted");
    Check(!LanQr.TryParse(qr.Replace("192.168.10.8", "127.0.0.1"), out _, now), "loopback QR accepted");
    Check(!LanQr.TryParse(qr.Replace("192.168.10.8", "192.168.010.8"), out _, now), "noncanonical address accepted");
    var image = LanQrImage.Render(qr!, 300);
    var decoded = LanQrImage.Decode(image, 300, 300);
    Check(decoded?.Token == token && decoded.EndPoints.Count == 1, "real QR pixel round trip");
    var rotated = new int[image.Length];
    for (int y = 0; y < 300; y++) for (int x = 0; x < 300; x++) rotated[x * 300 + 299 - y] = image[y * 300 + x];
    Check(LanQrImage.Decode(rotated, 300, 300)?.Token == token, "rotated QR image");
    Check(LanQrImage.Decode(new int[300 * 300], 300, 300) == null, "blank image recognized");
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
    using (var sender = new LanSender(source))
    {
        sender.Start(0, 0);
        string part = Path.Combine(root, "receive.part"), destination = Path.Combine(root, "receive.bin");
        var result = await LanReceiver.ReceiveVerifiedAsync(new IPEndPoint(IPAddress.Loopback, sender.Port), sender.Code,
            (offer, ct) => { Check(offer.Size == bytes.Length && offer.FileName == "origin.bin", "offer"); return Task.FromResult(true); },
            offer => File.Create(part),
            (offer, hash, ct) =>
            {
                Check(sender.State != LanSendState.Done && !sender.IntegrityVerified, "premature success");
                Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(part))) == hash, "written digest");
                File.Move(part, destination);
                return Task.CompletedTask;
            }, ct: timeout.Token);
        Check(result.Verified && result.SenderConfirmed && sender.IntegrityVerified && sender.State == LanSendState.Done, "missing verified completion");
        Check(File.ReadAllBytes(destination).SequenceEqual(bytes), "saved bytes differ");
    }
    using (var sender = new LanSender(source))
    {
        sender.Start(0, 0);
        var ep = new IPEndPoint(IPAddress.Loopback, sender.Port);
        var declined = await LanReceiver.ReceiveVerifiedAsync(ep, sender.Code, (_, _) => Task.FromResult(false),
            _ => throw new Exception("opened after decline"), (_, _, _) => throw new Exception("committed after decline"), ct: timeout.Token);
        Check(declined.Status == LanReceiveStatus.Declined && !declined.Verified && !sender.IntegrityVerified, "decline");
    }
    using (var sender = new LanSender(source))
    {
        sender.Start(0, 0);
        try
        {
            await LanReceiver.ReceiveVerifiedAsync(new IPEndPoint(IPAddress.Loopback, sender.Port), sender.Code,
                (_, _) => Task.FromResult(true), _ => new MemoryStream(),
                (_, _, _) => throw new IOException("injected final storage failure"), ct: timeout.Token);
            throw new Exception("failure accepted");
        }
        catch (IOException e) when (e.Message == "injected final storage failure") { }
        Check(!sender.IntegrityVerified && sender.State != LanSendState.Done, "failed storage acknowledged");
    }
    using (var sender = new LanSender(source))
    {
        sender.Start(0, 0);
        var result = await LanReceiver.ReceiveAsync(new IPEndPoint(IPAddress.Loopback, sender.Port), sender.Code,
            (_, _) => new MemoryStream(), ct: timeout.Token,
            commitDestination: () => { Check(sender.State != LanSendState.Done, "legacy premature ACK"); return Task.CompletedTask; });
        Check(result.Status == LanReceiveStatus.Ok && !result.Verified && !sender.IntegrityVerified, "legacy falsely verified");
    }
    // Real socket: corrupted digest and truncated payload must not reach final save.
    foreach (bool truncated in new[] { false, true })
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            var peer = Task.Run(async () =>
            {
                using var client = await listener.AcceptTcpClientAsync(timeout.Token);
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, false, 1024, true);
                await reader.ReadLineAsync(timeout.Token);
                var offer = System.Text.Encoding.UTF8.GetBytes("OFFER 4 " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("test.bin")) + " " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("test")) + "\n");
                await stream.WriteAsync(offer, timeout.Token);
                Check(await reader.ReadLineAsync(timeout.Token) == "ACCEPT", "offer not accepted");
                await stream.WriteAsync(truncated ? new byte[] { 1, 2 } : new byte[] { 1, 2, 3, 4 }, timeout.Token);
                if (!truncated) await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes("SHA256 " + new string('0', 64) + "\n"), timeout.Token);
            });
            bool committed = false;
            try
            {
                await LanReceiver.ReceiveVerifiedAsync(endpoint, "123", (_, _) => Task.FromResult(true), _ => new MemoryStream(),
                    (_, _, _) => { committed = true; return Task.CompletedTask; }, ct: timeout.Token);
                throw new Exception("corrupted or truncated transfer accepted");
            }
            catch (IOException) { }
            await peer;
            Check(!committed, "failed transfer reached final commit");
        }
        finally { listener.Stop(); }
    }
    using (var sender = new LanSender(source))
    {
        sender.Start(0, 0);
        string? actualQr = sender.GetQrPayload();
        if (LanQr.TryParse(actualQr, out var actual))
        {
            var ep = new IPEndPoint(IPAddress.Loopback, sender.Port);
            var first = await LanReceiver.ReceiveVerifiedAsync(ep, actual!.Token, (_, _) => Task.FromResult(false), _ => throw new Exception(), (_, _, _) => throw new Exception(), ct: timeout.Token);
            Check(first.Status == LanReceiveStatus.Declined, "QR decline");
            var stopAt = DateTime.UtcNow.AddSeconds(3);
            while (sender.State == LanSendState.Sending && DateTime.UtcNow < stopAt) await Task.Delay(20, timeout.Token);
            var replay = await LanReceiver.ReceiveVerifiedAsync(ep, actual.Token, (_, _) => throw new Exception("replayed QR accepted"), _ => throw new Exception(), (_, _, _) => throw new Exception(), ct: timeout.Token);
            Check(replay.Status == LanReceiveStatus.Gone && sender.GetQrPayload() == null, "QR replay");
        }
        else Console.WriteLine("QR replay socket check skipped: no private interface");
    }
    string target = Path.Combine(root, "verify.bin");
    File.WriteAllBytes(target, bytes);
    string digest = LanSavedFile.Digest(target, timeout.Token);
    LanSavedFile.Check(target, digest, timeout.Token);
    File.WriteAllBytes(target, new byte[] { 1, 2, 3 });
    try { LanSavedFile.Check(target, digest, timeout.Token); throw new Exception("changed destination accepted"); }
    catch (IOException) { }
    Console.WriteLine("LAN transfer and real QR integration checks passed");
}
finally { Directory.Delete(root, true); }
