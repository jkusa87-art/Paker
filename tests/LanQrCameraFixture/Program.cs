using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Paker.Core;

if (args is ["--send", var inviteFile]) { await AndroidUiHost.Send(inviteFile); return; }
if (args is ["--receive", var pin]) { await AndroidUiHost.Receive(pin); return; }

// A fresh synthetic invitation, never connected to a listening host and never
// logged. Android emulator receives this PNG as its real camera output, not as
// a scanner result or as an injected application message.
if (args.Length != 1) throw new ArgumentException("Supply a PNG output path");
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var payload = LanQr.Create(new[] { IPAddress.Parse("10.0.2.2") }, 47322, token, DateTime.UtcNow.AddMinutes(9))!;
const int side = 384, width = 640, height = 480;
var pixels = LanQrImage.Render(payload, side);
var luma = new byte[width * height];
Array.Fill(luma, (byte)230);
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
