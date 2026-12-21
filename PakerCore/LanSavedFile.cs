using System.Security.Cryptography;

namespace Paker.Core;

public static class LanSavedFile
{
    public static string Digest(Stream input, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        int n;
        while ((n = input.Read(buffer, 0, buffer.Length)) != 0)
        {
            ct.ThrowIfCancellationRequested();
            hash.AppendData(buffer, 0, n);
        }
        ct.ThrowIfCancellationRequested();
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    public static string Digest(string file, CancellationToken ct)
    {
        using var input = File.OpenRead(file);
        return Digest(input, ct);
    }
    public static void Check(Stream input, string expected, CancellationToken ct)
    {
        if (!string.Equals(Digest(input, ct), expected, StringComparison.Ordinal))
            throw new IOException(L.T("Nie można potwierdzić integralności zapisanego pliku."));
    }
    public static void Check(string file, string expected, CancellationToken ct)
    {
        using var input = File.OpenRead(file);
        Check(input, expected, ct);
    }
}
