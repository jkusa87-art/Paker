using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Paker.Core;

if (args is ["--send", var inviteFile]) { await AndroidUiHost.Send(inviteFile); return; }
if (args is ["--receive", var pin]) { await AndroidUiHost.Receive(pin); return; }
if (args is ["--verify-video-frame", var videoFramePath, var videoReferencePath])
{
    var videoFrame = ReadFrame(videoFramePath, true);
    var videoReference = ReadFrame(videoReferencePath);
    if (videoFrame.W != videoReference.W || videoFrame.H != videoReference.H ||
        videoFrame.Pixels.Length != (long)videoFrame.W*videoFrame.H*3/2)
        throw new InvalidDataException("Unexpected decoded fixture video dimensions");
    var videoCode = LanQrImage.DecodeLuma(
        videoFrame.Pixels.AsSpan(0, videoFrame.W*videoFrame.H).ToArray(), videoFrame.W, videoFrame.H);
    var originalCode = LanQrImage.DecodeLuma(videoReference.Pixels, videoReference.W, videoReference.H);
    if (videoCode != originalCode || !LanQr.TryParse(videoCode, out _))
        throw new InvalidDataException("Video encoding changed the test QR");
    Console.WriteLine("Fixture video frame preserves exact valid invitation");
    return;
}
if (args is ["--inspect-frame", var framePath, var referencePath])
{
    // Private runner diagnostic. Never write image pixels, URL, endpoint or
    // token to logs. A fixture sample cannot satisfy the camera UI test.
    var actual = ReadFrame(framePath, true);
    var reference = ReadFrame(referencePath);
    int w = actual.W, h = actual.H;
    byte[] data = actual.Pixels.AsSpan(0, w*h).ToArray();
    long expectedBuffer = (long)w * h * 3 / 2;
    Console.WriteLine($"Camera callback: actual buffer={actual.Pixels.Length}, expected contiguous NV21={expectedBuffer}");
    // Only diagnose layouts physically supported by the actual buffer.
    // Swapped dimensions check a metadata mismatch; conventional row padding
    // and a stride inferred from full NV21 byte count check the luma layout.
    // No such alternative is used by production or satisfies UI assertions.
    foreach (var layout in new[] { (W: w, H: h), (W: h, H: w) }.Distinct())
    {
        int inferred = 2L * actual.Pixels.Length % (3L * layout.H) == 0
            ? (int)(2L * actual.Pixels.Length / (3L * layout.H)) : 0;
        var strides = new[] { layout.W, inferred }
            .Concat(new[]{16, 32, 64, 128}.Select(alignment => (layout.W + alignment - 1) / alignment * alignment))
            .Where(stride => stride >= layout.W &&
                (long)stride * layout.H * 3 / 2 <= actual.Pixels.Length)
            .Distinct();
        foreach (int stride in strides)
        {
            byte[] candidate = new byte[layout.W*layout.H];
            for (int y = 0; y < layout.H; y++)
                Buffer.BlockCopy(actual.Pixels, y*stride, candidate, y*layout.W, layout.W);
            var extent = DarkBounds(candidate, layout.W, layout.H);
            string? qr = LanQrImage.DecodeLuma(candidate, layout.W, layout.H);
            Console.WriteLine($"Layout {layout.W}x{layout.H}, stride={stride}, exact NV21={(long)stride*layout.H*3/2 == actual.Pixels.Length}: extent={extent.W}x{extent.H}, QR={qr != null}, valid Paker={LanQr.TryParse(qr, out _)}");
            if (layout.W != w || layout.H != h || stride != w)
                CompareNormalized(candidate, layout.W, layout.H, reference);
        }
    }
    int min = data.Min(), max = data.Max();
    int dark = data.Count(b => b < 80), light = data.Count(b => b > 175);
    string? decoded = LanQrImage.DecodeLuma(data, w, h);
    Console.WriteLine($"Camera sample {w}x{h}: luma min={min}, max={max}, dark={100.0*dark/data.Length:F1}%, light={100.0*light/data.Length:F1}%, QR={decoded != null}, valid Paker invitation={LanQr.TryParse(decoded, out _)}");
    var actualBounds = DarkBounds(data, actual.W, actual.H);
    var refBounds = DarkBounds(reference.Pixels, reference.W, reference.H);
    Console.WriteLine($"Dark extent actual: {actualBounds.W}x{actualBounds.H}; reference: {refBounds.W}x{refBounds.H}");
    CompareNormalized(data, w, h, reference);
    return;
}

// A fresh synthetic invitation, never connected to a listening host and never
// logged. Android emulator receives this PNG as its real camera output, not as
// a scanner result or as an injected application message.
bool poster = args.Length == 2 && args[1] == "--poster";
if (args.Length != 1 && !poster) throw new ArgumentException("Supply a PNG output path (optionally --poster)");
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var payload = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, 47322, token, DateTime.UtcNow.AddMinutes(9))!;
// A sensor-oriented portrait source. A previous 1280x720 fixture and this
// portrait fixture both reached the camera callback but yielded distorted QR
// extents; the simple rotate/stretch hypothesis is not proved. Keep this
// source fixed while comparing actual raw buffer size/strides independently.
// This only changes CI's synthetic camera input, never production decoding.
const int side = 512, width = 720;
// For the explicitly square virtual-scene poster, keep the same geometry
// of the synthetic code and white border on a square texture. File/video
// probes retain their existing sensor-oriented portrait source.
int height = poster ? 720 : 1280;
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

static void CompareNormalized(byte[] data, int w, int h, (int W, int H, byte[] Pixels) reference)
{
    var actualBounds = DarkBounds(data, w, h);
    var refBounds = DarkBounds(reference.Pixels, reference.W, reference.H);
    if (actualBounds.W > 0 && actualBounds.H > 0 && refBounds.W > 0 && refBounds.H > 0)
    {
        const int normSide = 384;
        var norm = Normalize(data, w, actualBounds, normSide);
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
}
static (int W, int H, byte[] Pixels) ReadFrame(string path, bool fullCameraBuffer = false)
{
    using var file = new BinaryReader(File.OpenRead(path));
    int w = file.ReadInt32(), h = file.ReadInt32();
    long length = file.BaseStream.Length - 8;
    if (w <= 0 || h <= 0 || (long)w * h > 2_000_000 ||
        (fullCameraBuffer ? length < (long)w*h || length > 4_000_000 : length != (long)w*h))
        throw new InvalidDataException("Invalid private camera diagnostic size");
    return (w, h, file.ReadBytes((int)length));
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
