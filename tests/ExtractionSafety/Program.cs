using Paker.Core;
using System.IO.Compression;

var root = Path.Combine(Path.GetTempPath(), "PakerExtractionTest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int passed = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    Console.WriteLine("OK: " + description);
    passed++;
}
void Reject(Action act, string description)
{
    try { act(); }
    catch (Exception e) when (e is IOException or PakerException or OperationCanceledException)
    { Check(true, description); return; }
    throw new Exception("FAIL: " + description);
}
string Zip(string name, params (string path, string content)[] entries)
{
    string path = Path.Combine(root, name);
    using var z = ZipFile.Open(path, ZipArchiveMode.Create);
    foreach (var e in entries)
    {
        using var w = new StreamWriter(z.CreateEntry(e.path).Open());
        w.Write(e.content);
    }
    return path;
}
try
{
    var dest = Path.Combine(root, "dest");
    var outside = Path.Combine(root, "outside");
    Directory.CreateDirectory(outside);
    var zip = Zip("input.zip", ("folder/document.txt", "safe content"));
    Check(ArchiveService.Extract(zip, dest, new ExtractOptions()) == 1, "ordinary extraction");
    var file = Path.Combine(dest, "folder", "document.txt");
    Check(File.ReadAllText(file) == "safe content", "exact output");
    File.WriteAllText(file, "old content");
    ArchiveService.Extract(zip, dest, new ExtractOptions { OnConflict = _ => OverwriteChoice.No });
    Check(File.ReadAllText(file) == "old content", "skip overwrite preserves existing file");
    ArchiveService.Extract(zip, dest, new ExtractOptions { OnConflict = _ => OverwriteChoice.Rename });
    Check(File.ReadAllText(Path.Combine(dest, "folder", "document (2).txt")) == "safe content", "rename preserves existing file");
    ArchiveService.Extract(zip, dest, new ExtractOptions());
    Check(File.ReadAllText(file) == "safe content", "overwrite after successful extraction");
    File.WriteAllText(file, "old");
    using var cts = new CancellationTokenSource();
    Reject(() => ArchiveService.Extract(zip, dest, new ExtractOptions { OnConflict = _ => { cts.Cancel(); return OverwriteChoice.Yes; } }, ct: cts.Token), "cancel during conflict");
    Check(File.ReadAllText(file) == "old", "cancel never removes original");
    Check(!Directory.EnumerateFiles(dest, ".paker-*.tmp", SearchOption.AllDirectories).Any(), "temporary output cleaned");
    Reject(() => ArchiveService.Extract(zip, dest, new ExtractOptions { MaxOutputBytes = 3 }), "output quota");
    var two = Zip("two.zip", ("a.txt", "a"), ("b.txt", "b"));
    Reject(() => ArchiveService.Extract(two, dest, new ExtractOptions { MaxEntries = 1 }), "entry quota");
    var unsafeZip = Zip("paths.zip", ("../outside/escaped.txt", "safe only inside"));
    ArchiveService.Extract(unsafeZip, dest, new ExtractOptions());
    Check(!File.Exists(Path.Combine(outside, "escaped.txt")), "traversal does not escape");
    Check(ArchiveService.NormalizeEntryPath("CON.foo.txt") == "_CON.foo.txt", "multi-extension reserved Windows name");
    Check(ArchiveService.NormalizeEntryPath("LPT¹.log") == "_LPT¹.log", "reserved superscript device name");
    var self = Zip("self.zip", ("self.zip", "not the archive"));
    var originalArchive = File.ReadAllBytes(self);
    Reject(() => ArchiveService.Extract(self, root, new ExtractOptions()), "reject overwrite of source archive");
    Check(File.ReadAllBytes(self).SequenceEqual(originalArchive), "source archive preserved");
    if (!OperatingSystem.IsWindows())
    {
        var rootLink = Path.Combine(root, "rootlink");
        Directory.CreateSymbolicLink(rootLink, outside);
        Reject(() => ArchiveService.Extract(zip, rootLink, new ExtractOptions()), "reject symlink as destination root");
        var dirLink = Path.Combine(dest, "link");
        Directory.CreateSymbolicLink(dirLink, outside);
        var linksZip = Zip("links.zip", ("link/linked.txt", "not outside"));
        Reject(() => ArchiveService.Extract(linksZip, dest, new ExtractOptions()), "reject directory symlink");
        Check(!File.Exists(Path.Combine(outside, "linked.txt")), "directory symlink target unchanged");
        var sentinel = Path.Combine(outside, "sentinel.txt");
        File.WriteAllText(sentinel, "original");
        File.CreateSymbolicLink(Path.Combine(dest, "linked-file.txt"), sentinel);
        var fileZip = Zip("filelink.zip", ("linked-file.txt", "must not overwrite"));
        Reject(() => ArchiveService.Extract(fileZip, dest, new ExtractOptions()), "reject file symlink");
        Check(File.ReadAllText(sentinel) == "original", "file symlink target unchanged");
        var dangling = Path.Combine(dest, "dangling.txt");
        File.CreateSymbolicLink(dangling, Path.Combine(outside, "missing.txt"));
        var danglingZip = Zip("dangling.zip", ("dangling.txt", "must not create"));
        Reject(() => ArchiveService.Extract(danglingZip, dest, new ExtractOptions()), "reject dangling symlink");
        Check(!File.Exists(Path.Combine(outside, "missing.txt")), "dangling target not created");
    }

    // ───────── naprawa uszkodzonych archiwów ─────────
    string Text(int seed) { var r = new Random(seed); return string.Concat(Enumerable.Range(0, 4000).Select(_ => (char)('a' + r.Next(20)))); }
    Dictionary<string, string> Read(string p) { using var z = ZipFile.OpenRead(p); return z.Entries.Where(e => !e.FullName.EndsWith('/')).ToDictionary(e => e.FullName, e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); }); }
    string Damage(string source, string name, Func<byte[], byte[]> change) { var p = Path.Combine(root, name); File.WriteAllBytes(p, change(File.ReadAllBytes(source))); return p; }
    int At(byte[] data, string what, int from = 0) { int i = data.AsSpan(from).IndexOf(System.Text.Encoding.UTF8.GetBytes(what)); return i < 0 ? -1 : i + from; }
    // strumień bez cofania: rozmiary trafiają za dane, jak w plikach tworzonych „w locie”
    string Streamed(string name, params (string path, string content, bool pack)[] entries)
    {
        var p = Path.Combine(root, name); using var file = File.Create(p); using var one = new OneWay(file); using var z = new ZipArchive(one, ZipArchiveMode.Create);
        foreach (var e in entries) { using var w = new StreamWriter(z.CreateEntry(e.path, e.pack ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open()); w.Write(e.content); }
        return p;
    }
    var parts = new[] { ("a.txt", Text(1)), ("folder/żółć.txt", Text(2)), ("c.txt", Text(3)) };
    var whole = Zip("cale.zip", parts);
    Check(!ArchiveRepair.LooksDamaged(whole), "healthy archive is not reported as damaged");
    var noList = Damage(whole, "bez-spisu.zip", b => b[..b.AsSpan().IndexOf(new byte[] { 0x50, 0x4b, 1, 2 })]); var before = File.ReadAllBytes(noList);
    Check(ArchiveRepair.LooksDamaged(noList), "missing list is detected");
    var fixedAll = ArchiveRepair.Repair(noList);
    Check(Read(fixedAll.OutputPath).OrderBy(x => x.Key).SequenceEqual(parts.ToDictionary(x => x.Item1, x => x.Item2).OrderBy(x => x.Key)) && fixedAll is { Lost.Count: 0, ListFound: false }, "every file is back without the list");
    Check(File.ReadAllBytes(noList).SequenceEqual(before), "damaged original is never changed");
    Check(ArchiveRepair.Repair(noList).OutputPath != fixedAll.OutputPath && !Directory.EnumerateFiles(root, ".paker-*.tmp").Any(), "second repair gets its own name and leaves no temporary file");
    var hole = ArchiveRepair.Repair(Damage(whole, "dziura.zip", b => { int i = At(b, "folder/") + 200; for (int k = 0; k < 300; k++) b[i + k] ^= 0x5a; return b; }));
    Check(hole.Lost.SequenceEqual(new[] { "folder/żółć.txt" }) && Read(hole.OutputPath).Keys.SequenceEqual(new[] { "a.txt", "c.txt" }), "damage in the middle costs only that file");
    var noHead = ArchiveRepair.Repair(Damage(whole, "bez-naglowka.zip", b => { int i = At(b, "folder/") - 30; Array.Clear(b, i, 60); return b; }));
    Check(noHead.Lost.SequenceEqual(new[] { "folder/żółć.txt" }) && noHead.Recovered.Count == 2, "file with a destroyed header is named from the list");
    var cut = ArchiveRepair.Repair(Damage(whole, "uciety.zip", b => b[..(At(b, "c.txt") + 500)]));
    Check(cut.Recovered.Count == 2 && cut.Lost.SequenceEqual(new[] { "c.txt" }) && !cut.ListFound, "truncated archive keeps complete files");
    var shifted = ArchiveRepair.Repair(Damage(whole, "przesuniety.zip", b => new byte[777].Concat(b).ToArray()));
    Check(shifted.Recovered.Count == 3, "garbage before the archive");
    var live = Streamed("w-locie.zip", ("a.txt", Text(4), true), ("b.txt", Text(5), false), ("pusty.txt", "", true), ("c.txt", Text(6), true));
    var liveFixed = ArchiveRepair.Repair(Damage(live, "w-locie-uciety.zip", b => b[..b.AsSpan().IndexOf(new byte[] { 0x50, 0x4b, 1, 2 })]));
    Check(Read(liveFixed.OutputPath) is { Count: 4 } l && l["a.txt"] == Text(4) && l["b.txt"] == Text(5) && l["c.txt"] == Text(6) && l["pusty.txt"] == "", "sizes stored after the data");
    var inner = Path.Combine(root, "paczka.zip"); using (var z = ZipFile.Open(inner, ZipArchiveMode.Create)) { z.CreateEntryFromFile(whole, "w-srodku.zip", CompressionLevel.NoCompression); z.CreateEntryFromFile(whole, "drugi.zip"); }
    var nested = ArchiveRepair.Repair(Damage(inner, "paczka-uszkodzona.zip", b => b[..^40]));
    Check(nested.Recovered.SequenceEqual(new[] { "w-srodku.zip", "drugi.zip" }), "archive inside an archive stays one file");
    var word = Zip("pismo.docx", ("[Content_Types].xml", "<Types/>"), ("word/document.xml", Text(7)), ("word/styles.xml", Text(8)));
    Check(ArchiveRepair.Repair(Damage(word, "pismo2.docx", b => b[..^30])) is { MissingCore: false } w1 && w1.OutputPath.EndsWith(".docx"), "document keeps its type");
    Check(ArchiveRepair.Repair(Damage(word, "pismo3.docx", b => { b[At(b, "word/document.xml") + 100] ^= 0xff; return b; })).MissingCore, "missing document body is reported");
    var escape = ArchiveRepair.Repair(Damage(Zip("wyjscie.zip", ("../../obok.txt", "x"), ("ok.txt", "y")), "wyjscie2.zip", b => b[..^30]));
    Check(escape.Recovered.SequenceEqual(new[] { "obok.txt", "ok.txt" }), "unsafe paths are cleaned");
    Reject(() => ArchiveRepair.Repair(Damage(whole, "smieci.zip", b => { new Random(1).NextBytes(b); return b; })), "nothing to recover is an error, not an empty archive");
    using (var stop = new CancellationTokenSource()) { stop.Cancel(); Reject(() => ArchiveRepair.Repair(noList, null, stop.Token), "repair can be cancelled"); }
    // losowe uszkodzenia: nic, co wróciło, nie może się różnić od oryginału
    var original = parts.ToDictionary(x => x.Item1, x => x.Item2); int saved = 0;
    for (int seed = 0; seed < 400; seed++)
    {
        var r = new Random(seed); var p = Damage(whole, "los.zip", b => { for (int k = r.Next(1, 6); k > 0; k--) b[r.Next(b.Length)] = (byte)r.Next(256); return r.Next(3) == 0 ? b[..r.Next(b.Length / 2, b.Length)] : b; });
        try { var report = ArchiveRepair.Repair(p); foreach (var (k, v) in Read(report.OutputPath)) if (original.ContainsKey(k)) { saved++; if (v != original[k]) throw new Exception("FAIL: damaged content passed as good"); } File.Delete(report.OutputPath); }
        catch (PakerException) { }
    }
    Check(saved > 300, $"400 random damages, {saved} files saved, all identical to the original");
}
finally { Directory.Delete(root, true); }
Console.WriteLine($"Passed: {passed}");

sealed class OneWay(Stream inner) : Stream
{
    public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
}
