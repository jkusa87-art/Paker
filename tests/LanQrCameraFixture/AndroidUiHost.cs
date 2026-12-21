using System.Net;
using Paker.Core;

internal static class AndroidUiHost
{
    private static readonly byte[] Bytes = Enumerable.Range(0, 10017).Select(x => (byte)(x % 251)).ToArray();

    public static async Task Send(string invitationPath)
    {
        string name = "paker-visual-receiver.bin";
        string root = Path.Combine(Path.GetTempPath(), "paker-visual-host-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string file = Path.Combine(root, name);
            File.WriteAllBytes(file, Bytes);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(110));
            using var sender = new LanSender(file, deviceName: "CI loopback host");
            sender.Start(47322, 0);
            if (sender.Port != 47322 || !LanQr.TryParse(sender.GetQrPayload(), out var invite))
                throw new IOException("Host sender did not produce an invitation");
            // Emulator's alias of the isolated host; use the actual one-time token.
            var qr = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, sender.Port, invite!.Token, sender.ExpiresUtc)!;
            // Atomic create; don't write partial payload for the adb process.
            File.WriteAllText(invitationPath + ".tmp", qr);
            File.Move(invitationPath + ".tmp", invitationPath);
            while (sender.State != LanSendState.Done) { timeout.Token.ThrowIfCancellationRequested(); await Task.Delay(100, timeout.Token); }
            if (!sender.IntegrityVerified) throw new IOException("Android receiver did not confirm verified write");
            Console.WriteLine("PASS host sender verified");
        }
        finally { File.Delete(invitationPath); File.Delete(invitationPath + ".tmp"); Directory.Delete(root, true); }
    }

    public static async Task Receive(string code)
    {
        string root = Path.Combine(Path.GetTempPath(), "paker-visual-host-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string part = Path.Combine(root, "file.part"), final = Path.Combine(root, "file.bin");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            var result = await LanReceiver.ReceiveVerifiedAsync(new IPEndPoint(IPAddress.Loopback, 47324), code,
                (offer, _) => Task.FromResult(offer.FileName == "paker-visual-sender.bin" && offer.Size == Bytes.Length),
                _ => File.Create(part),
                (_, digest, ct) =>
                {
                    File.Move(part, final);
                    LanSavedFile.Check(final, digest, ct);
                    if (!File.ReadAllBytes(final).SequenceEqual(Bytes)) throw new IOException("Host output bytes differ");
                    return Task.CompletedTask;
                }, ct: timeout.Token);
            if (!result.Verified || !result.SenderConfirmed) throw new IOException("Android sender did not confirm verified write");
            Console.WriteLine("PASS host receiver verified");
        }
        finally { Directory.Delete(root, true); }
    }
}
