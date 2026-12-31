using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Paker.Core;

/// <summary>Co udało się odzyskać z uszkodzonego pliku.</summary>
/// <param name="OutputPath">nowy, naprawiony plik</param>
/// <param name="Recovered">pliki przeniesione do nowego archiwum (suma kontrolna się zgadza)</param>
/// <param name="Lost">pliki, których treść jest uszkodzona albo zaginęła</param>
/// <param name="Encrypted">pliki pominięte, bo są zaszyfrowane hasłem</param>
/// <param name="ListFound">spis plików ocalał, więc wiadomo, co powinno być w środku</param>
/// <param name="MissingCore">w dokumencie brakuje części, bez której się nie otworzy</param>
public sealed record RepairReport(string OutputPath, IReadOnlyList<string> Recovered, IReadOnlyList<string> Lost,
    IReadOnlyList<string> Encrypted, bool ListFound, bool MissingCore)
{
    /// <summary>Gotowy komunikat dla użytkownika.</summary>
    public string Message()
    {
        var sb = new StringBuilder();
        sb.Append(Lost.Count + Encrypted.Count == 0 && ListFound
            ? L.F("Plik naprawiony. Odzyskano wszystko, co było w środku (plików: {0}).", Recovered.Count)
            : L.F("Odzyskano plików: {0}.", Recovered.Count));
        if (Lost.Count > 0)
            sb.Append("\n\n").Append(L.F("Nie udało się odzyskać: {0}", Lost.Count)).Append('\n').Append(string.Join("\n", Lost.Take(10))).Append(Lost.Count > 10 ? "\n…" : "");
        if (Encrypted.Count > 0) sb.Append("\n\n").Append(L.F("Pominięto pliki z hasłem: {0}.", Encrypted.Count));
        if (!ListFound) sb.Append("\n\n").Append(L.T("Spis plików zaginął, więc nie wiadomo, czy było ich więcej."));
        if (MissingCore) sb.Append("\n\n").Append(L.T("Brakuje ważnej części dokumentu, więc może się nie otworzyć."));
        return sb.Append("\n\n").Append(L.F("Nowy plik:\n{0}", OutputPath)).Append("\n\n").Append(L.T("Oryginał nie został zmieniony.")).ToString();
    }
}

/// <summary>
/// Naprawa ZIP i dokumentów zbudowanych jak ZIP (DOCX, XLSX, PPTX, ODT, EPUB…).
/// Nie polega na spisie na końcu pliku: przegląda całość, szuka początków kolejnych plików i zostawia te,
/// których treść zgadza się z sumą kontrolną. Uszkodzone miejsce omija i szuka dalej.
/// Oryginału nie zmienia; wynik zapisuje obok, w nowym pliku.
/// </summary>
public static class ArchiveRepair
{
    public static readonly string[] Extensions =
        { ".zip", ".zipx", ".jar", ".apk", ".epub", ".cbz", ".docx", ".docm", ".xlsx", ".xlsm", ".pptx", ".pptm", ".odt", ".ods", ".odp" };

    private static readonly Dictionary<string, string[]> Core = new(StringComparer.OrdinalIgnoreCase)
    {
        [".docx"] = new[] { "[Content_Types].xml", "word/document.xml" }, [".docm"] = new[] { "[Content_Types].xml", "word/document.xml" },
        [".xlsx"] = new[] { "[Content_Types].xml", "xl/workbook.xml" }, [".xlsm"] = new[] { "[Content_Types].xml", "xl/workbook.xml" },
        [".pptx"] = new[] { "[Content_Types].xml", "ppt/presentation.xml" }, [".pptm"] = new[] { "[Content_Types].xml", "ppt/presentation.xml" },
        [".odt"] = new[] { "content.xml" }, [".ods"] = new[] { "content.xml" }, [".odp"] = new[] { "content.xml" },
    };

    private const uint LocalSig = 0x04034b50, CentralSig = 0x02014b50, EndSig = 0x06054b50, DescriptorSig = 0x08074b50;

    private sealed record Found(string Name, long Data, long Packed, long Size, uint Crc, bool Deflated, DateTime Modified);

    public static bool CanRepair(string path) =>
        Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()) && !ArchiveService.IsSecondaryVolume(path);

    /// <summary>Plik ma w środku początek ZIP-a, ale jego spisu nie da się odczytać.</summary>
    public static bool LooksDamaged(string path)
    {
        if (!CanRepair(path)) return false;
        try
        {
            using var fs = Open(path);
            if (NextSignature(fs, 0, Math.Min(fs.Length, 1 << 20), default) is not { Sig: LocalSig }) return false;
            try { using var z = new ZipArchive(fs, ZipArchiveMode.Read); _ = z.Entries.Count; return false; }
            catch (InvalidDataException) { return true; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public static RepairReport Repair(string path, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        path = Path.GetFullPath(path);
        var good = new List<Found>(); var bad = new List<string>(); var locked = new List<string>(); var listed = new List<string>();
        using var fs = Open(path);
        long length = fs.Length, pos = 0; bool list = false;
        while (NextSignature(fs, pos, length, ct) is { } next)
        {
            ct.ThrowIfCancellationRequested();
            pos = next.Pos;
            progress?.Report(new ProgressInfo(good.Count > 0 ? good[^1].Name : "", pos / 2, length, good.Count, 0));
            if (next.Sig == EndSig) { list = true; pos += 22; continue; }
            if (next.Sig == CentralSig) { pos = ReadListed(fs, pos, listed) ?? pos + 4; continue; }
            pos = ReadLocal(fs, pos, length, good, bad, locked, ct);
        }

        // ten sam plik zapisany kilka razy: liczy się ostatni dobry
        var files = new Dictionary<string, Found>(StringComparer.Ordinal); var order = new List<string>();
        foreach (var f in good) { if (!files.ContainsKey(f.Name)) order.Add(f.Name); files[f.Name] = f; }
        var real = order.Where(n => !n.EndsWith('/')).ToList();
        if (real.Count == 0)
            throw new PakerException(locked.Count > 0
                ? L.T("Pliki w tym archiwum są zabezpieczone hasłem. Takich nie umiem naprawić.")
                : L.T("Nie udało się odzyskać żadnego pliku. Dane w środku są zniszczone albo to nie jest plik ZIP."));
        var secret = locked.Distinct().Where(n => !files.ContainsKey(n)).ToList();
        var lost = bad.Concat(listed).Distinct().Where(n => !files.ContainsKey(n) && !secret.Contains(n) && !n.EndsWith('/')).ToList();

        var dir = Path.GetDirectoryName(path)!;
        var temp = Path.Combine(dir, ".paker-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
            {
                long done = 0, total = Math.Max(1, files.Values.Sum(f => f.Packed)); int n = 0;
                foreach (var name in order)
                {
                    ct.ThrowIfCancellationRequested();
                    var f = files[name];
                    // „mimetype” w ODT i EPUB musi zostać nieskompresowany
                    var entry = zip.CreateEntry(name, f.Deflated ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
                    entry.LastWriteTime = f.Modified;
                    if (name.EndsWith('/')) continue;
                    using (var target = entry.Open())
                        if (Unpack(fs, f.Data, f.Packed, f.Deflated, target, ct) != (f.Size, f.Crc)) throw new IOException(L.T("Plik zmienił się w trakcie naprawy."));
                    done += f.Packed; n++;
                    progress?.Report(new ProgressInfo(name, length / 2 + (long)(length / 2 * (double)done / total), length, n, real.Count));
                }
            }
            var ext = Path.GetExtension(path);
            var dest = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + " " + L.T("(naprawiony)") + ext);
            if (File.Exists(dest) || Directory.Exists(dest)) dest = ArchiveService.UniqueName(dest);
            File.Move(temp, dest);
            ArchiveService.CopyZoneIdentifier(ArchiveService.ReadZoneIdentifier(path), dest);
            return new RepairReport(dest, real, lost, secret, list, Core.TryGetValue(ext, out var need) && need.Any(n => !files.ContainsKey(n)));
        }
        finally { try { File.Delete(temp); } catch (IOException) { } }
    }

    private static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);

    /// <summary>Czyta plik zapisany w archiwum od miejsca pos i zwraca miejsce, od którego szukać dalej.</summary>
    private static long ReadLocal(FileStream fs, long pos, long length, List<Found> good, List<string> bad, List<string> locked, CancellationToken ct)
    {
        var h = new byte[30]; long skip = pos + 4;
        if (ReadAt(fs, pos, h) < h.Length) return skip;
        int version = U16(h, 4) & 0xff, flags = U16(h, 6), method = U16(h, 8), nameLength = U16(h, 26), extraLength = U16(h, 28);
        if (version > 63 || nameLength is 0 or > 4096) return skip;
        var tail = new byte[nameLength + extraLength];
        if (ReadAt(fs, pos + 30, tail) < tail.Length) return skip;
        if (NameOf(tail.AsSpan(0, nameLength), flags) is not { } name) return skip;
        long data = pos + 30 + tail.Length, packed = U32(h, 18), size = U32(h, 22); uint crc = U32(h, 14);
        Zip64(tail.AsSpan(nameLength), ref size, ref packed);
        var modified = Time(U16(h, 10), U16(h, 12));
        bool later = (flags & 8) != 0 && packed == 0 && crc == 0; // rozmiar i suma zapisane dopiero za danymi
        long After() => !later && data + packed <= length && IsSignature(fs, data + packed) ? data + packed : skip;

        if (name.EndsWith('/')) { good.Add(new Found(name, data, 0, 0, 0, false, modified)); return data; }
        if ((flags & 1) != 0) { locked.Add(name); return After(); }
        if (method is not (0 or 8)) { bad.Add(name); return After(); }
        bool deflated = method == 8;
        try
        {
            if (later)
            {
                if (deflated)
                {
                    var (n, sum) = Unpack(fs, data, length - data, true, Stream.Null, ct);
                    if (DescriptorAfter(fs, data, n, sum, length) is { } end) { good.Add(new Found(name, data, end.Packed, n, sum, true, modified)); return end.Next; }
                }
                else if (StoredEnd(fs, data, length, ct) is { } end) { good.Add(new Found(name, data, end.Packed, end.Packed, end.Crc, false, modified)); return end.Next; }
            }
            else if (data + packed <= length && Unpack(fs, data, packed, deflated, Stream.Null, ct) == (size, crc))
            {
                good.Add(new Found(name, data, packed, size, crc, deflated, modified)); return data + packed;
            }
        }
        catch (InvalidDataException) { } // zniszczona kompresja: szukamy następnego pliku
        bad.Add(name);
        return After();
    }

    /// <summary>Nazwa ze spisu na końcu archiwum; pozwala powiedzieć, czego brakuje.</summary>
    private static long? ReadListed(FileStream fs, long pos, List<string> listed)
    {
        var h = new byte[46];
        if (ReadAt(fs, pos, h) < h.Length) return null;
        var raw = new byte[U16(h, 28)];
        if (raw.Length is 0 or > 4096 || ReadAt(fs, pos + 46, raw) < raw.Length || NameOf(raw, U16(h, 8)) is not { } name) return null;
        listed.Add(name);
        return pos + 46 + raw.Length + U16(h, 30) + U16(h, 32);
    }

    private static string? NameOf(ReadOnlySpan<byte> raw, int flags)
    {
        var name = ArchiveService.DecodeName(raw.ToArray(), (flags & 0x800) != 0);
        if (name.Any(char.IsControl)) return null;
        var clean = ArchiveService.NormalizeEntryPath(name);
        return clean.Length == 0 ? null : name.EndsWith('/') || name.EndsWith('\\') ? clean + "/" : clean;
    }

    /// <summary>Duże pliki (ponad 4 GB) mają rozmiary w dodatkowym polu.</summary>
    private static void Zip64(ReadOnlySpan<byte> extra, ref long size, ref long packed)
    {
        while (extra.Length >= 4)
        {
            int id = BinaryPrimitives.ReadUInt16LittleEndian(extra), n = BinaryPrimitives.ReadUInt16LittleEndian(extra[2..]);
            if (n > extra.Length - 4) return;
            if (id == 1)
            {
                var v = extra.Slice(4, n);
                if (size == uint.MaxValue && v.Length >= 8) { size = BinaryPrimitives.ReadInt64LittleEndian(v); v = v[8..]; }
                if (packed == uint.MaxValue && v.Length >= 8) packed = BinaryPrimitives.ReadInt64LittleEndian(v);
                if (size < 0 || packed < 0) size = packed = 0;
                return;
            }
            extra = extra[(4 + n)..];
        }
    }

    /// <summary>Zapis „suma, rozmiar spakowany, rozmiar” za danymi. Zgodność wszystkich trzech potwierdza, że plik jest cały.</summary>
    private static (long Packed, long Next)? DescriptorAfter(FileStream fs, long data, long size, uint crc, long length)
    {
        var want = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(want, crc);
        long limit = Math.Min(length, data + size + size / 1000 + 1024), at = data; var buffer = new byte[1 << 16]; var d = new byte[20];
        while (at < limit)
        {
            int n = ReadAt(fs, at, buffer); if (n < 12) return null;
            for (int i = 0; i <= n - 4;)
            {
                int hit = buffer.AsSpan(i, n - i).IndexOf(want); if (hit < 0) break;
                long p = at + i + hit; int got = ReadAt(fs, p, d);
                foreach (var packed in new[] { p - data - 4, p - data })
                {
                    if (packed < 0 || got < 12 || (packed == p - data - 4 && !IsMark(fs, p - 4, DescriptorSig))) continue;
                    if (got >= 20 && BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(4)) == packed && BinaryPrimitives.ReadInt64LittleEndian(d.AsSpan(12)) == size) return (packed, p + 20);
                    if (U32(d, 4) == packed && U32(d, 8) == size) return (packed, p + 12);
                }
                i += hit + 1;
            }
            at += n - 3;
        }
        return null;
    }

    /// <summary>Koniec pliku zapisanego bez kompresji i bez rozmiaru na początku.</summary>
    private static (long Packed, uint Crc, long Next)? StoredEnd(FileStream fs, long data, long length, CancellationToken ct)
    {
        var d = new byte[16]; long at = data;
        while (Find(fs, at, length, s => s == DescriptorSig, ct) is { } hit)
        {
            if (ReadAt(fs, hit.Pos, d) < d.Length) return null;
            long packed = hit.Pos - data; at = hit.Pos + 4;
            if (U32(d, 8) == packed && U32(d, 12) == packed && Unpack(fs, data, packed, false, Stream.Null, ct) == (packed, U32(d, 4))) return (packed, U32(d, 4), hit.Pos + 16);
        }
        return null;
    }

    private static (long Size, uint Crc) Unpack(FileStream fs, long data, long packed, bool deflated, Stream target, CancellationToken ct)
    {
        using var part = new Part(fs, data, packed);
        using Stream source = deflated ? new DeflateStream(part, CompressionMode.Decompress) : part;
        var buffer = new byte[1 << 16]; long size = 0; uint crc = uint.MaxValue; int n;
        while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            for (int i = 0; i < n; i++) crc = CrcTable[(byte)(crc ^ buffer[i])] ^ (crc >> 8);
            target.Write(buffer, 0, n); size += n;
        }
        return (size, ~crc);
    }

    // ───────── szukanie znaczników ZIP ─────────
    private static (long Pos, uint Sig)? NextSignature(FileStream fs, long from, long to, CancellationToken ct) =>
        Find(fs, from, to, s => s is LocalSig or CentralSig or EndSig, ct);

    private static (long Pos, uint Sig)? Find(FileStream fs, long from, long to, Func<uint, bool> wanted, CancellationToken ct)
    {
        var first = new byte[4];
        if (from < to && ReadAt(fs, from, first) == 4 && wanted(U32(first, 0))) return (from, U32(first, 0)); // zwykle plik stoi zaraz za plikiem
        var buffer = new byte[1 << 16];
        while (from < to)
        {
            ct.ThrowIfCancellationRequested();
            int n = ReadAt(fs, from, buffer); if (n < 4) return null;
            for (int i = 0; i <= n - 4;)
            {
                int hit = buffer.AsSpan(i, n - 3 - i).IndexOf((byte)'P'); if (hit < 0) break;
                i += hit; if (wanted(U32(buffer, i))) return from + i < to ? (from + i, U32(buffer, i)) : null;
                i++;
            }
            from += n - 3;
        }
        return null;
    }

    private static bool IsMark(FileStream fs, long pos, uint sig) { var b = new byte[4]; return ReadAt(fs, pos, b) == 4 && U32(b, 0) == sig; }
    private static bool IsSignature(FileStream fs, long pos) { var b = new byte[4]; return ReadAt(fs, pos, b) == 4 && U32(b, 0) is LocalSig or CentralSig or EndSig; }

    private static int ReadAt(FileStream fs, long pos, byte[] buffer)
    {
        fs.Position = pos; int n = 0, k;
        while (n < buffer.Length && (k = fs.Read(buffer, n, buffer.Length - n)) > 0) n += k;
        return n;
    }

    private static int U16(byte[] b, int i) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i));
    private static uint U32(byte[] b, int i) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i));

    private static DateTime Time(int time, int date)
    {
        try { return new DateTime(1980 + (date >> 9), date >> 5 & 15, date & 31, time >> 11, time >> 5 & 63, (time & 31) * 2); }
        catch (ArgumentOutOfRangeException) { return new DateTime(1980, 1, 1); }
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c;
    }).ToArray();

    /// <summary>Fragment pliku jako osobny strumień; nie zamyka oryginału.</summary>
    private sealed class Part : Stream
    {
        private readonly FileStream _fs; private long _at; private readonly long _end;
        public Part(FileStream fs, long start, long length) { _fs = fs; _at = start; _end = start + length; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            count = (int)Math.Min(count, _end - _at); if (count <= 0) return 0;
            _fs.Position = _at; int n = _fs.Read(buffer, offset, count); _at += n; return n;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
