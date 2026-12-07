using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Paker.Core;

/// <summary>
/// Własny zapis archiwum ZIP: UTF-8, ZIP64, Deflate/Store, opcjonalnie szyfrowanie WinZip AES-256 (AE-2).
/// Zgodny z Eksploratorem Windows (bez hasła), 7-Zip, WinRAR, Bandizip, WinZip.
/// Wymaga strumienia wyjściowego z możliwością przewijania.
/// </summary>
internal sealed class ZipFileWriter : IDisposable
{
    private sealed record CentralEntry(byte[] Name, ushort Method, ushort Flags, uint DosTime, uint Crc, long CompSize, long Size, long Offset, bool Encrypted, bool IsDir);

    private readonly Stream _out;
    private readonly byte[]? _password;
    private readonly CompressionLevel? _level; // null = bez kompresji
    private readonly List<CentralEntry> _entries = new();
    private bool _finished;

    /// <summary>Opis (komentarz) całego archiwum – zapisywany w rekordzie końcowym ZIP (UTF-8, do 65535 bajtów).</summary>
    public string? Comment { get; set; }

    public ZipFileWriter(Stream output, string? password, int level)
    {
        if (!output.CanSeek) throw new ArgumentException(L.T("Wymagany strumień z możliwością przewijania."));
        _out = output;
        _password = string.IsNullOrEmpty(password) ? null : Encoding.UTF8.GetBytes(password);
        _level = level <= 0 ? null : level <= 3 ? CompressionLevel.Fastest : level >= 8 ? CompressionLevel.SmallestSize : CompressionLevel.Optimal;
    }

    private static uint ToDos(DateTime t)
    {
        if (t.Year < 1980) t = new DateTime(1980, 1, 1);
        if (t.Year > 2107) t = new DateTime(2107, 12, 31);
        return (uint)(((t.Year - 1980) << 25) | (t.Month << 21) | (t.Day << 16) | (t.Hour << 11) | (t.Minute << 5) | (t.Second / 2));
    }

    private static void W16(Stream s, int v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }
    private static void W32(Stream s, uint v) { W16(s, (int)(v & 0xFFFF)); W16(s, (int)(v >> 16)); }
    private static void W64(Stream s, long v) { W32(s, (uint)(v & 0xFFFFFFFF)); W32(s, (uint)((ulong)v >> 32)); }

    private const ushort FlagEncrypted = 0x0001, FlagUtf8 = 0x0800;

    public void WriteDirectory(string name, DateTime? modified)
    {
        var n = Encoding.UTF8.GetBytes(name.TrimEnd('/') + "/");
        var dos = ToDos(modified ?? DateTime.Now);
        long offset = _out.Position;
        W32(_out, 0x04034b50); W16(_out, 20); W16(_out, FlagUtf8); W16(_out, 0); W32(_out, dos);
        W32(_out, 0); W32(_out, 0); W32(_out, 0); W16(_out, n.Length); W16(_out, 0);
        _out.Write(n);
        _entries.Add(new CentralEntry(n, 0, FlagUtf8, dos, 0, 0, 0, offset, false, true));
    }

    public void WriteFile(string name, Stream source, DateTime modified, long expectedSize)
    {
        var n = Encoding.UTF8.GetBytes(name);
        var dos = ToDos(modified);
        bool enc = _password != null;
        bool zip64 = expectedSize >= 0xFFFF0000L;
        long srcStart = source.CanSeek ? source.Position : -1;
        long offset = _out.Position;
        ushort method = (ushort)(_level == null ? 0 : 8);

        while (true)
        {
            _out.Position = offset;
            ushort flags = (ushort)(FlagUtf8 | (enc ? FlagEncrypted : 0));
            W32(_out, 0x04034b50); W16(_out, enc ? 51 : zip64 ? 45 : 20); W16(_out, flags); W16(_out, enc ? 99 : method); W32(_out, dos);
            long crcPos = _out.Position;
            W32(_out, 0);
            long sizesPos = _out.Position;
            W32(_out, zip64 ? 0xFFFFFFFF : 0); W32(_out, zip64 ? 0xFFFFFFFF : 0);
            W16(_out, n.Length); W16(_out, (enc ? 11 : 0) + (zip64 ? 20 : 0));
            _out.Write(n);
            long zip64Pos = -1;
            if (zip64) { W16(_out, 0x0001); W16(_out, 16); zip64Pos = _out.Position; W64(_out, 0); W64(_out, 0); }
            if (enc) WriteAesExtra(_out, method);

            long headerStart = _out.Position;
            byte[]? keys = null;
            if (enc)
            {
                var salt = RandomNumberGenerator.GetBytes(16);
                keys = Rfc2898DeriveBytes.Pbkdf2(_password!, salt, 1000, HashAlgorithmName.SHA1, 66);
                _out.Write(salt);
                _out.Write(keys, 64, 2);
            }

            var counter = new CrcCountingStream(source);
            AesCtrHmacStream? aes = enc ? new AesCtrHmacStream(_out, keys!.AsSpan(0, 32).ToArray(), keys.AsSpan(32, 32).ToArray()) : null;
            Stream sink = aes ?? (Stream)new NonClosing(_out);
            if (method == 8)
            {
                using var def = new DeflateStream(sink, _level!.Value, leaveOpen: true);
                counter.CopyTo(def, 1 << 20);
            }
            else counter.CopyTo(sink, 1 << 20);
            aes?.FinishAndWriteMac();
            aes?.Dispose();

            long size = counter.Count;
            long compSize = _out.Position - headerStart;
            long end = _out.Position;

            // Dane się nie kompresują (np. JPG, MP4, ZIP) – zapisz bez kompresji, jeśli da się przewinąć źródło.
            if (method == 8 && compSize > size + (enc ? 28 : 0) && srcStart >= 0)
            {
                source.Position = srcStart;
                method = 0;
                _out.SetLength(offset);
                continue;
            }
            if (!zip64 && (compSize >= 0xFFFFFFFFL || size >= 0xFFFFFFFFL))
                throw new PakerException(L.T("Plik przekroczył 4 GB w trakcie pakowania – spróbuj ponownie."));

            uint crc = enc ? 0u : counter.Crc; // AE-2: CRC = 0
            _out.Position = crcPos; W32(_out, crc);
            if (zip64) { _out.Position = zip64Pos; W64(_out, size); W64(_out, compSize); }
            else { _out.Position = sizesPos; W32(_out, (uint)compSize); W32(_out, (uint)size); }
            _out.Position = end;
            _entries.Add(new CentralEntry(n, method, flags, dos, crc, compSize, size, offset, enc, false));
            return;
        }
    }

    private static void WriteAesExtra(Stream s, ushort actualMethod)
    {
        W16(s, 0x9901); W16(s, 7); W16(s, 2); s.WriteByte((byte)'A'); s.WriteByte((byte)'E'); s.WriteByte(3); W16(s, actualMethod);
    }

    public void Dispose()
    {
        if (_finished) return;
        _finished = true;
        long cdStart = _out.Position;
        foreach (var e in _entries)
        {
            bool z64 = e.CompSize >= 0xFFFFFFFFL || e.Size >= 0xFFFFFFFFL || e.Offset >= 0xFFFFFFFFL;
            var extra = new MemoryStream();
            if (z64) { W16(extra, 0x0001); W16(extra, 24); W64(extra, e.Size); W64(extra, e.CompSize); W64(extra, e.Offset); }
            if (e.Encrypted) WriteAesExtra(extra, e.Method);
            W32(_out, 0x02014b50); W16(_out, 51); W16(_out, e.Encrypted ? 51 : z64 ? 45 : 20);
            W16(_out, e.Flags); W16(_out, e.Encrypted ? 99 : e.Method); W32(_out, e.DosTime); W32(_out, e.Crc);
            W32(_out, z64 ? 0xFFFFFFFF : (uint)e.CompSize); W32(_out, z64 ? 0xFFFFFFFF : (uint)e.Size);
            W16(_out, e.Name.Length); W16(_out, (int)extra.Length); W16(_out, 0); W16(_out, 0); W16(_out, 0);
            W32(_out, e.IsDir ? 0x10u : 0x20u);
            W32(_out, z64 ? 0xFFFFFFFF : (uint)e.Offset);
            _out.Write(e.Name);
            extra.Position = 0; extra.CopyTo(_out);
        }
        long cdEnd = _out.Position, cdSize = cdEnd - cdStart;
        bool needZip64 = _entries.Count >= 0xFFFF || cdStart >= 0xFFFFFFFFL || cdSize >= 0xFFFFFFFFL;
        if (needZip64)
        {
            W32(_out, 0x06064b50); W64(_out, 44); W16(_out, 45); W16(_out, 45); W32(_out, 0); W32(_out, 0);
            W64(_out, _entries.Count); W64(_out, _entries.Count); W64(_out, cdSize); W64(_out, cdStart);
            W32(_out, 0x07064b50); W32(_out, 0); W64(_out, cdEnd); W32(_out, 1);
        }
        W32(_out, 0x06054b50); W16(_out, 0); W16(_out, 0);
        W16(_out, needZip64 ? 0xFFFF : _entries.Count); W16(_out, needZip64 ? 0xFFFF : _entries.Count);
        W32(_out, needZip64 ? 0xFFFFFFFF : (uint)cdSize); W32(_out, needZip64 ? 0xFFFFFFFF : (uint)cdStart);
        var comment = string.IsNullOrEmpty(Comment) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(Comment);
        if (comment.Length > 0xFFFF) comment = comment[..0xFFFF];
        W16(_out, comment.Length);
        _out.Write(comment);
        _out.Flush();
    }

    private sealed class NonClosing(Stream inner) : Stream
    {
        public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override void Write(byte[] b, int o, int c) => inner.Write(b, o, c);
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private sealed class CrcCountingStream(Stream inner) : Stream
    {
        public long Count;
        private uint _crc = 0xFFFFFFFF;
        public uint Crc => _crc ^ 0xFFFFFFFF;
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => Count; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] b, int o, int c)
        {
            var n = inner.Read(b, o, c);
            Count += n;
            uint crc = _crc;
            for (int i = o; i < o + n; i++) crc = CrcTable[(crc ^ b[i]) & 0xFF] ^ (crc >> 8);
            _crc = crc;
            return n;
        }
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    /// <summary>AES-CTR (licznik little-endian od 1, jak w WinZip) + HMAC-SHA1 szyfrogramu.</summary>
    private sealed class AesCtrHmacStream : Stream
    {
        private readonly Stream _out;
        private readonly ICryptoTransform _ecb;
        private readonly IncrementalHash _mac;
        private readonly byte[] _counter = new byte[16];
        private readonly byte[] _keystream = new byte[16];
        private int _ksPos = 16;
        private bool _done;

        public AesCtrHmacStream(Stream output, byte[] key, byte[] macKey)
        {
            _out = output;
            var aes = Aes.Create();
            aes.Key = key; aes.Mode = CipherMode.ECB; aes.Padding = PaddingMode.None;
            _ecb = aes.CreateEncryptor();
            _mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA1, macKey);
        }

        private void NextBlock()
        {
            for (int i = 0; i < 16; i++) if (++_counter[i] != 0) break;
            _ecb.TransformBlock(_counter, 0, 16, _keystream, 0);
            _ksPos = 0;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            var tmp = new byte[count];
            for (int i = 0; i < count; i++)
            {
                if (_ksPos == 16) NextBlock();
                tmp[i] = (byte)(buffer[offset + i] ^ _keystream[_ksPos++]);
            }
            _mac.AppendData(tmp);
            _out.Write(tmp, 0, count);
        }

        public void FinishAndWriteMac()
        {
            if (_done) return;
            _done = true;
            var mac = _mac.GetHashAndReset();
            _out.Write(mac, 0, 10);
        }

        protected override void Dispose(bool disposing) { _ecb.Dispose(); _mac.Dispose(); base.Dispose(disposing); }
        public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
    }
}
