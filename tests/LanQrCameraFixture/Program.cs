using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Paker.Core;

if (args is ["--send", var inviteFile]) { await AndroidUiHost.Send(inviteFile); return; }
if (args is ["--receive", var pin]) { await AndroidUiHost.Receive(pin); return; }
if (args is ["--inspect-frame", var framePath])
{
    // Private runner diagnostic. Never write image pixels, URL, endpoint or
    // token to logs. A fixture sample cannot satisfy the camera UI test.
    using var file = new BinaryReader(File.OpenRead(framePath));
    int w = file.ReadInt32(), h = file.ReadInt32();
    if (w <= 0 || h <= 0 || (long)w * h > 2_000_000 ||
        file.BaseStream.Length != 8 + (long)w * h)
        throw new InvalidDataException("Invalid private camera diagnostic size");
    byte[] data = file.ReadBytes(w * h);
    int min = data.Min(), max = data.Max();
    int dark = data.Count(b => b < 80), light = data.Count(b => b > 175);
    string? decoded = LanQrImage.DecodeLuma(data, w, h);
    Console.WriteLine($"Camera sample {w}x{h}: luma min={min}, max={max}, dark={100.0*dark/data.Length:F1}%, light={100.0*light/data.Length:F1}%, QR={decoded != null}, valid Paker invitation={LanQr.TryParse(decoded, out _)}");
    return;
}

// A fresh synthetic invitation, never connected to a listening host and never
// logged. Android emulator receives this PNG as its real camera output, not as
// a scanner result or as an injected application message.
if (args.Length != 1) throw new ArgumentException("Supply a PNG output path");
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var payload = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, 47322, token, DateTime.UtcNow.AddMinutes(9))!;
// A square source with substantial white quiet space avoids cropping the
// QR when the emulator fits/zooms to a 4:3 or 16:9 preview, including rotation.
// A 512px code retains several pixels per module after scaling.
const int side = 512, width = 1024, height = 1024;
var pixels = LanQrImage.Render(payload, side);
var luma = new byte[width * height];
Array.Fill(luma, (byte)255);
for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
    luma[(y + (height - side) / 2) * width + x + (width - side) / 2] = (byte)(pixels[y * side + x] & 255);
if (!LanQr.TryParse(LanQrImage.DecodeLuma(luma, width, height), out var invite) || invite!.Token != token)
    throw new InvalidOperationException("Fixture is not a valid camera image");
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
