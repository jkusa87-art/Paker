using ZXing;
using ZXing.Common;

namespace Paker.Core;

/// <summary>Local QR-only encoder and image decoder. No network or URL handling.</summary>
public static class LanQrImage
{
    public static int[] Render(string payload, int size)
    {
        if (size is < 128 or > 1024 || !LanQr.TryParse(payload, out _)) throw new ArgumentException("Invalid QR invitation");
        var writer = new BarcodeWriterPixelData
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new EncodingOptions { Width = size, Height = size, Margin = 4, PureBarcode = true }
        };
        var pixels = writer.Write(payload);
        if (pixels.Width != size || pixels.Height != size) throw new InvalidOperationException("Unexpected QR dimensions");
        var argb = new int[size * size];
        for (int i = 0; i < argb.Length; i++)
        {
            int k = i * 4;
            argb[i] = unchecked((int)0xff000000) | (pixels.Pixels[k + 2] << 16) | (pixels.Pixels[k + 1] << 8) | pixels.Pixels[k];
        }
        return argb;
    }

    public static LanQrInvitation? Decode(int[] argb, int width, int height)
        => LanQr.TryParse(DecodeText(argb, width, height), out var invitation) ? invitation : null;

    public static string? DecodeText(int[] argb, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 4_000_000 || argb.Length != (long)width * height) return null;
        var rgb = new byte[argb.Length * 3];
        for (int i = 0; i < argb.Length; i++)
        {
            rgb[i * 3] = (byte)(argb[i] >> 16);
            rgb[i * 3 + 1] = (byte)(argb[i] >> 8);
            rgb[i * 3 + 2] = (byte)argb[i];
        }
        return Read(new RGBLuminanceSource(rgb, width, height, RGBLuminanceSource.BitmapFormat.RGB24));
    }

    // Camera NV21 preview data begins with a contiguous luminance plane.
    // The caller supplies only this plane; decode synchronously off the UI thread.
    public static string? DecodeLuma(byte[] luma, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 2_000_000 || luma.Length != (long)width * height) return null;
        return Read(new PlanarYUVLuminanceSource(luma, width, height, 0, 0, width, height, false));
    }

    private static string? Read(LuminanceSource source)
    {
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions { TryHarder = true, PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE } }
        };
        return reader.Decode(source)?.Text;
    }
}
