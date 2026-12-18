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
}
finally { Directory.Delete(root, true); }
Console.WriteLine($"Passed: {passed}");
