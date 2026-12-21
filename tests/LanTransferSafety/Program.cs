using Paker.Core;
using System.Net;
using System.Security.Cryptography;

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
    Console.WriteLine("LAN transfer integration checks passed");
}
finally { Directory.Delete(root, true); }
