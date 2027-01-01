namespace Paker.Core;

/// <summary>Local QR-only encoder and image decoder. No network or URL handling.</summary>
public static class LanQrImage
{
    public static int[] Render(string payload, int size)
    {
        if (size is < 128 or > 1024 || !LanQr.TryParse(payload, out _)) throw new ArgumentException("Invalid QR invitation");
        // Najmniejszy kod, czyli największe pola na ekranie, a w nim najmocniejsza korekcja, jaka się zmieści.
        var pola = QrZapis.Utworz(payload, 0, podnies: true);
        int n = pola.GetLength(0), pole = size / (n + 8); // jasny margines: co najmniej 4 pola z każdej strony
        if (pole < 1) throw new InvalidOperationException("Unexpected QR dimensions");
        int brzeg = (size - n * pole) / 2;
        var argb = new int[size * size];
        Array.Fill(argb, -1);
        for (int y = 0; y < n * pole; y++)
            for (int x = 0; x < n * pole; x++)
                if (pola[y / pole, x / pole]) argb[(y + brzeg) * size + x + brzeg] = unchecked((int)0xff000000);
        return argb;
    }

    public static LanQrInvitation? Decode(int[] argb, int width, int height)
        => LanQr.TryParse(DecodeText(argb, width, height), out var invitation) ? invitation : null;

    public static string? DecodeText(int[] argb, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 4_000_000 || argb.Length != (long)width * height) return null;
        var szary = new byte[argb.Length];
        for (int i = 0; i < argb.Length; i++)
        {
            int p = argb[i], alfa = p >> 24 & 255, jasnosc = ((p >> 16 & 255) * 77 + (p >> 8 & 255) * 150 + (p & 255) * 29) >> 8;
            szary[i] = (byte)(alfa == 255 ? jasnosc : jasnosc * alfa / 255 + 255 - alfa); // przezroczyste tło = białe
        }
        return QrOdczyt.Czytaj(szary, width, height, 6000);
    }

    // Camera NV21 preview data begins with a contiguous luminance plane.
    // The caller supplies only this plane; decode synchronously off the UI thread.
    public static string? DecodeLuma(byte[] luma, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 2_000_000 || luma.Length != (long)width * height) return null;
        return QrOdczyt.Czytaj(luma, width, height);
    }
}
