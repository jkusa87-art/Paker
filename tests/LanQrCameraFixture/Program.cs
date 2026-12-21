using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Paker.Core;

if (args is ["--send", var inviteFile]) { await AndroidUiHost.Send(inviteFile); return; }
if (args is ["--receive", var pin]) { await AndroidUiHost.Receive(pin); return; }
if (args is ["--inspect-frame", var framePath, var referencePath])
{
    // Private runner diagnostic. Never write image pixels, URL, endpoint or
    // token to logs. A fixture sample cannot satisfy the camera UI test.
    var actual = ReadFrame(framePath);
    var reference = ReadFrame(referencePath);
    int w = actual.W, h = actual.H;
    byte[] data = actual.Pixels;
    int min = data.Min(), max = data.Max();
    int dark = data.Count(b => b < 80), light = data.Count(b => b > 175);
    string? decoded = LanQrImage.DecodeLuma(data, w, h);
    Console.WriteLine($"Camera sample {w}x{h}: luma min={min}, max={max}, dark={100.0*dark/data.Length:F1}%, light={100.0*light/data.Length:F1}%, QR={decoded != null}, valid Paker invitation={LanQr.TryParse(decoded, out _)}");
    var actualBounds = DarkBounds(actual.Pixels, actual.W, actual.H);
    var refBounds = DarkBounds(reference.Pixels, reference.W, reference.H);
    Console.WriteLine($"Dark extent actual: {actualBounds.W}x{actualBounds.H}; reference: {refBounds.W}x{refBounds.H}");
    if (actualBounds.W > 0 && actualBounds.H > 0 && refBounds.W > 0 && refBounds.H > 0)
    {
        const int normSide = 384;
        var norm = Normalize(actual.Pixels, actual.W, actualBounds, normSide);
        var expected = Normalize(reference.Pixels, reference.W, refBounds, normSide);
        int best = 0;
        bool transformedDecode = false;
        // Test the 8 rotations/reflections of a normalized quiet-zone crop.
        // This is diagnosis only: no substitution for the actual UI result.
        for (int flip = 0; flip < 2; flip++)
        for (int rotation = 0; rotation < 4; rotation++)
        {
            var transformed = Transform(norm, normSide, rotation, flip != 0);
            int agreement = 0;
            for (int i = 0; i < expected.Length; i++)
                if ((transformed[i] < 128) == (expected[i] < 128)) agreement++;
            best = Math.Max(best, agreement);
            string? qr = LanQrImage.DecodeLuma(transformed, normSide, normSide);
            transformedDecode |= LanQr.TryParse(qr, out _);
        }
        Console.WriteLine($"Normalized crop: best reference pixel agreement={100.0*best/expected.Length:F1}%, valid Paker QR={transformedDecode}");
    }
    return;
}

// A fresh synthetic invitation, never connected to a listening host and never
// logged. Android emulator receives this PNG as its real camera output, not as
// a scanner result or as an injected application message.
if (args.Length != 1) throw new ArgumentException("Supply a PNG output path");
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var payload = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, 47322, token, DateTime.UtcNow.AddMinutes(9))!;
// The imagefile camera fixture is rendered through the emulator's sensor
// orientation. On the 1280x720 camera callback, a 1280x720 source with a
// 407x407 dark QR extent instead produced 723x229 dark pixels: exactly the
// horizontal and vertical scale of rotating the source and then stretching
// 720x1280 to 1280x720. Use the sensor-oriented portrait source so that a
// quarter turn preserves square QR modules at the actual callback size.
// This only changes CI's synthetic camera input, never production decoding.
const int side = 512, width = 720, height = 1280;
var pixels = LanQrImage.Render(payload, side);
var luma = new byte[width * height];
Array.Fill(luma, (byte)255);
for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
    luma[(y + (height - side) / 2) * width + x + (width - side) / 2] = (byte)(pixels[y * side + x] & 255);
if (!LanQr.TryParse(LanQrImage.DecodeLuma(luma, width, height), out var invite) || invite!.Token != token)
    throw new InvalidOperationException("Fixture is not a valid camera image");
// Validate the expected sensor orientation independently before launching
// Android. This host-side check cannot replace the actual Activity callback.
foreach (bool clockwise in new[] { true, false })
{
    var landscape = new byte[luma.Length];
    for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
    {
        int u = clockwise ? height - 1 - y : y;
        int v = clockwise ? x : width - 1 - x;
        landscape[v * height + u] = luma[y * width + x];
    }
    if (!LanQr.TryParse(LanQrImage.DecodeLuma(landscape, height, width), out var rotated) || rotated!.Token != token)
        throw new InvalidOperationException("Sensor-oriented fixture is not a valid camera image");
}
// Local runner-only reference for objective frame diagnostics, never uploaded.
using (var reference = new BinaryWriter(File.Create(args[0] + ".luma.bin")))
{
    reference.Write(width); reference.Write(height); reference.Write(luma);
}
using var png = File.Create(args[0]);
png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
byte[] header = new byte[13];
BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
header[8] = 8; header[9] = 2;  // 8-bit RGB PNG for broad emulator compatibility.
Chunk("IHDR", header);
using var compressed = new MemoryStream();
using (var z = new ZLibStream(compressed, CompressionLevel.Fastest, true))
{
    var row = new byte[1 + 3 * width];  // PNG filter 0 on each row.
    for (int y = 0; y < height; y++)
    {
        for (int x = 0; x < width; x++) row[1 + 3 * x] = row[2 + 3 * x] = row[3 + 3 * x] = luma[y * width + x];
        z.Write(row);
    }
}
Chunk("IDAT", compressed.ToArray());
Chunk("IEND", Array.Empty<byte>());

void Chunk(string type, byte[] data)
{
    Span<byte> length = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
    png.Write(length);
    byte[] name = Encoding.ASCII.GetBytes(type);
    png.Write(name);
    png.Write(data);
    uint crc = 0xffffffff;
    foreach (byte value in name.Concat(data))
    {
        crc ^= value;
        for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1;
    }
    BinaryPrimitives.WriteUInt32BigEndian(length, ~crc);
    png.Write(length);
}

static (int W, int H, byte[] Pixels) ReadFrame(string path)
{
    using var file = new BinaryReader(File.OpenRead(path));
    int w = file.ReadInt32(), h = file.ReadInt32();
    if (w <= 0 || h <= 0 || (long)w * h > 2_000_000 ||
        file.BaseStream.Length != 8 + (long)w * h)
        throw new InvalidDataException("Invalid private camera diagnostic size");
    return (w, h, file.ReadBytes(w * h));
}
static (int X, int Y, int W, int H) DarkBounds(byte[] data, int w, int h)
{
    int left = w, top = h, right = -1, bottom = -1;
    for (int y = 0; y < h; y++)
    for (int x = 0; x < w; x++)
    {
        if (data[y*w+x] >= 80) continue;
        left = Math.Min(left, x); top = Math.Min(top, y);
        right = Math.Max(right, x); bottom = Math.Max(bottom, y);
    }
    return right < left || bottom < top ? (0, 0, 0, 0) : (left, top, right-left+1, bottom-top+1);
}
static byte[] Normalize(byte[] frame, int frameW, (int X, int Y, int W, int H) b, int side)
{
    const int margin = 32;
    int inner = side - 2*margin;
    var output = new byte[side*side];
    Array.Fill(output, (byte)255);
    for (int y = 0; y < inner; y++)
    for (int x = 0; x < inner; x++)
    {
        int srcY = b.Y + (int)((long)y*b.H/inner);
        int srcX = b.X + (int)((long)x*b.W/inner);
        output[(y+margin)*side+x+margin] = frame[srcY*frameW+srcX];
    }
    return output;
}
static byte[] Transform(byte[] input, int side, int rotation, bool mirror)
{
    byte[] result = new byte[input.Length];
    for (int y = 0; y < side; y++)
    for (int x = 0; x < side; x++)
    {
        int xx = mirror ? side-1-x : x, yy = y;
        for (int i = 0; i < rotation; i++)
            (xx, yy) = (side-1-yy, xx);
        result[yy*side+xx] = input[y*side+x];
    }
    return result;
}
