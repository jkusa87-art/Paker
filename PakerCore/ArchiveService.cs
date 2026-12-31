using System.Globalization;
using System.Text;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;
using SharpCompress.Writers;
using SharpCompress.Writers.GZip;
using SharpCompress.Writers.SevenZip;
using SharpCompress.Writers.Tar;
using SharpCompress.Writers.Zip;

namespace Paker.Core;

/// <summary>Cała logika pakowania i rozpakowywania – bez zależności od interfejsu.</summary>
public static class ArchiveService
{
    /// <summary>Rozszerzenia, które program rozpoznaje jako archiwa.</summary>
    public static readonly string[] KnownExtensions =
    {
        ".zip", ".zipx", ".jar", ".apk", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".tbz", ".tbz2",
        ".xz", ".txz", ".lz", ".tlz", ".zst", ".arj", ".arc", ".ace", ".z", ".001", ".cbz", ".cbr", ".epub"
    };

    static ArchiveService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    private const int BufferSize = 1 << 20;
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

    // ───────────────────────────── pomocnicze ─────────────────────────────

    private static ReaderOptions MakeReaderOptions(string? password)
    {
        Encoding oem;
        try { oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
        catch { oem = Encoding.GetEncoding(852); }
        return new ReaderOptions
        {
            Password = string.IsNullOrEmpty(password) ? null : password,
            ArchiveEncoding = new ArchiveEncoding
            {
                Default = oem,
                // Nazwy bez flagi UTF-8: jeśli bajty są poprawnym UTF-8 – użyj UTF-8 (TAR, Linux, macOS),
                // w przeciwnym razie strona kodowa OEM (polski Windows: CP852).
                CustomDecoder = (bytes, start, len, type) =>
                {
                    if (type == EncodingType.UTF8) return Encoding.UTF8.GetString(bytes, start, len);
                    try { return StrictUtf8.GetString(bytes, start, len); }
                    catch (DecoderFallbackException) { return oem.GetString(bytes, start, len); }
                },
            },
            LeaveStreamOpen = false,
        };
    }

    /// <summary>Nazwa pliku zapisana w archiwum, tą samą zasadą co przy zwykłym otwieraniu.</summary>
    internal static string DecodeName(byte[] bytes, bool utf8) =>
        MakeReaderOptions(null).ArchiveEncoding.CustomDecoder!(bytes, 0, bytes.Length, utf8 ? EncodingType.UTF8 : EncodingType.Default);

    public static bool LooksLikeArchive(string path)
    {
        var name = Path.GetFileName(path).ToLowerInvariant();
        if (KnownExtensions.Any(e => name.EndsWith(e))) return true;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\.(r\d\d|z\d\d|part\d+\.rar)$")) return true;
        try { return File.Exists(path) && ArchiveFactory.IsArchive(path, out _); } catch { return false; }
    }

    /// <summary>Czy to kolejna (nie pierwsza) część archiwum wieloczęściowego, np. .part2.rar, .r00, .z01, .002.</summary>
    public static bool IsSecondaryVolume(string path)
    {
        var n = Path.GetFileName(path).ToLowerInvariant();
        var m = System.Text.RegularExpressions.Regex.Match(n, @"\.part(\d+)\.rar$");
        if (m.Success) return int.Parse(m.Groups[1].Value) > 1;
        if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\.(r\d\d|z\d\d)$")) return true;
        m = System.Text.RegularExpressions.Regex.Match(n, @"\.(\d{3})$");
        return m.Success && int.Parse(m.Groups[1].Value) > 1;
    }

    private static bool IsCompressedTarName(string path)
    {
        var n = Path.GetFileName(path).ToLowerInvariant();
        return n.EndsWith(".tgz") || n.EndsWith(".tbz") || n.EndsWith(".tbz2") || n.EndsWith(".txz") || n.EndsWith(".tlz") ||
               System.Text.RegularExpressions.Regex.IsMatch(n, @"\.tar\.(gz|bz2|xz|lz|zst|z)$");
    }

    /// <summary>Otwiera archiwum (także wieloczęściowe: .part1.rar, .r00, .z01, .7z.001).</summary>
    private static IArchive OpenArchive(string path, string? password)
    {
        var opts = MakeReaderOptions(password);
        try
        {
            var parts = ArchiveFactory.GetFileParts(path).Select(p => new FileInfo(p)).Where(f => f.Exists).ToList();
            if (parts.Count > 1) return ArchiveFactory.OpenArchive(parts, opts);
        }
        catch { /* to nie jest archiwum wieloczęściowe */ }
        return ArchiveFactory.OpenArchive(path, opts);
    }

    private static Exception TranslateException(Exception ex, string? password)
    {
        if (ex is PakerException or OperationCanceledException) return ex;
        var msg = (ex.Message + " " + ex.InnerException?.Message).ToLowerInvariant();
        if (ex is System.Security.Cryptography.CryptographicException or SharpCompress.Common.CryptographicException || msg.Contains("password") || msg.Contains("encrypt") || msg.Contains("decrypt"))
            return string.IsNullOrEmpty(password) ? new PasswordRequiredException() : new WrongPasswordException(ex);
        // RAR 2–4 przy złym haśle nie zgłasza „złe hasło”, tylko psuje nagłówki/dane
        if (!string.IsNullOrEmpty(password) &&
            (msg.Contains("rar header") || msg.Contains("does not match header") || (ex.StackTrace?.Contains(".Rar") == true && ex is SharpCompress.Common.InvalidFormatException)))
            return new WrongPasswordException(ex);
        if (ex is SharpCompress.Common.InvalidFormatException && ex.StackTrace?.Contains("SevenZip") == true)
            return string.IsNullOrEmpty(password)
                ? new PakerException(L.T("Nie można odczytać archiwum 7z – jest zaszyfrowane (podaj hasło) albo uszkodzone."), ex) { NeedsPassword = true }
                : new WrongPasswordException(ex);
        if (msg.Contains("crc"))
            return string.IsNullOrEmpty(password)
                ? new PakerException(L.T("Błąd sumy kontrolnej (CRC) – archiwum jest uszkodzone."), ex)
                : new WrongPasswordException(ex);
        if (ex is InvalidOperationException && msg.Contains("cannot determine"))
            return new PakerException(L.T("Nie rozpoznano formatu pliku – to nie jest obsługiwane archiwum."), ex);
        return new PakerException(L.T("Błąd archiwum: ") + ex.Message, ex);
    }

    /// <summary>Normalizuje ścieżkę wpisu i zabezpiecza przed wyjściem poza folder docelowy („zip slip”).</summary>
    public static string NormalizeEntryPath(string key)
    {
        var parts = key.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p != "." && p != "..")
            .Select(SanitizeSegment)
            .Where(p => p.Length > 0);
        return string.Join('/', parts);
    }

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³"
    };

    private static string SanitizeSegment(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) sb.Append(c < 32 || "<>:\"|?*".Contains(c) ? '_' : c);
        var r = sb.ToString().TrimEnd(' ', '.');
        if (ReservedNames.Contains(r.Split('.')[0].TrimEnd(' '))) r = "_" + r;
        return r;
    }

    private static string FormatName(ArchiveType t, string path) =>
        IsCompressedTarName(path) ? "TAR (" + Path.GetExtension(path).TrimStart('.').ToUpperInvariant() + ")" :
        t switch { ArchiveType.SevenZip => "7z", ArchiveType.GZip => "GZip", _ => t.ToString().ToUpperInvariant() };

    private static string MethodName(CompressionType c) => c switch
    {
        CompressionType.None => L.T("Bez kompresji"),
        CompressionType.LZMA2 => "LZMA2",
        CompressionType.PPMd => "PPMd",
        CompressionType.ZStandard => "Zstandard",
        _ => c.ToString()
    };

    private static ArchiveItem ToItem(IEntry e) => new(
        NormalizeEntryPath(e.Key ?? ""), e.Key ?? "", e.IsDirectory, e.Size, e.CompressedSize,
        e.LastModifiedTime, e.IsEncrypted, SafeMethod(e), e.Crc);

    private static string SafeMethod(IEntry e)
    {
        try { return MethodName(e.CompressionType) + (e.IsEncrypted ? L.T(" (szyfrowane)") : ""); }
        catch { return e.IsEncrypted ? L.T("Szyfrowane") : "?"; }
    }

    /// <summary>Uzupełnia brakujące foldery (wiele archiwów nie zawiera osobnych wpisów dla folderów).</summary>
    private static List<ArchiveItem> AddImplicitFolders(List<ArchiveItem> items)
    {
        var dirs = new HashSet<string>(items.Where(i => i.IsDirectory).Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        var extra = new List<ArchiveItem>();
        foreach (var i in items)
        {
            var p = i.Path;
            int idx;
            while ((idx = p.LastIndexOf('/')) > 0)
            {
                p = p[..idx];
                if (dirs.Add(p)) extra.Add(new ArchiveItem(p, p + "/", true, 0, 0, null, false, "", 0));
            }
        }
        items.AddRange(extra);
        return items.Where(i => i.Path.Length > 0).ToList();
    }

    // ───────────────────────────── listowanie ─────────────────────────────

    public static ArchiveContents List(string path, string? password = null)
    {
        try
        {
            IArchive? opened = null;
            if (!IsCompressedTarName(path))
            {
                try { opened = OpenArchive(path, password); }
                catch (Exception ex) when (ex.Message.Contains("Cannot determine", StringComparison.OrdinalIgnoreCase)) { opened = null; }
            }
            if (opened != null)
            {
                using var a = opened;
                var entries = a.Entries.ToList();
                bool gzTar = a.Type == ArchiveType.GZip && entries.Count == 1 &&
                             (entries[0].Key ?? "").EndsWith(".tar", StringComparison.OrdinalIgnoreCase);
                if (!gzTar)
                {
                    var items = entries.Select(ToItem).ToList();
                    if (a.Type == ArchiveType.GZip && items.Count == 1 && string.IsNullOrEmpty(items[0].Path))
                        items[0] = items[0] with { Path = Path.GetFileNameWithoutExtension(path) };
                    return new ArchiveContents
                    {
                        FilePath = path,
                        FormatName = FormatName(a.Type, path),
                        IsSolid = a.IsSolid,
                        IsEncrypted = entries.Any(e => e.IsEncrypted),
                        CanModify = OutputFormats.FromFileName(path) != null && a.Type is ArchiveType.Zip or ArchiveType.SevenZip or ArchiveType.Tar,
                        Items = AddImplicitFolders(items),
                    };
                }
            }

            // Strumieniowo (np. .tar.gz, .tar.bz2, .tar.xz)
            using var fs = File.OpenRead(path);
            using var r = ReaderFactory.OpenReader(fs, MakeReaderOptions(password));
            var list = new List<ArchiveItem>();
            while (r.MoveToNextEntry()) list.Add(ToItem(r.Entry));
            return new ArchiveContents
            {
                FilePath = path,
                FormatName = FormatName(r.Type, path),
                IsSolid = true,
                StreamOnly = true,
                CanModify = OutputFormats.FromFileName(path) != null,
                Items = AddImplicitFolders(list),
            };
        }
        catch (Exception ex) { throw TranslateException(ex, password); }
    }

    // ───────────────────────────── rozpakowywanie ─────────────────────────────

    private static bool Selected(string itemPath, ExtractOptions o)
    {
        if (o.OnlyPaths == null) return true;
        foreach (var sel in o.OnlyPaths)
            if (itemPath.Equals(sel, StringComparison.OrdinalIgnoreCase) ||
                itemPath.StartsWith(sel + "/", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static string? TargetPath(string destDir, string itemPath, ExtractOptions o)
    {
        var rel = itemPath;
        if (!string.IsNullOrEmpty(o.StripPrefix))
        {
            var pre = o.StripPrefix.TrimEnd('/') + "/";
            if (rel.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) rel = rel[pre.Length..];
        }
        if (!o.KeepFolders) rel = rel.Contains('/') ? rel[(rel.LastIndexOf('/') + 1)..] : rel;
        if (rel.Length == 0) return null;
        var full = Path.GetFullPath(Path.Combine(destDir, rel.Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ? full : null; // ochrona przed „zip slip”
    }

    // Nie podążamy za istniejącymi dowiązaniami/junctions wewnątrz folderu rozpakowywania.
    // Cel wybrany bezpośrednio przez użytkownika jest korzeniem zaufania; nie jest to izolacja przed
    // innym procesem, który może w tym samym czasie podmieniać katalogi.
    private static void RejectReparsePoint(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Extraction blocked: symbolic link or reparse point: " + path);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    private static void CheckExtractionPath(string destDir, string path)
    {
        var root = Path.GetFullPath(destDir);
        var full = Path.GetFullPath(path);
        var prefix = Path.TrimEndingDirectorySeparator(root);
        if (!Path.EndsInDirectorySeparator(prefix)) prefix += Path.DirectorySeparatorChar;
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(prefix, cmp))
            throw new IOException("Extraction blocked: destination outside extraction directory.");
        RejectReparsePoint(root);
        var current = root;
        foreach (var segment in full[prefix.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            RejectReparsePoint(current);
        }
    }

    internal static string UniqueName(string path)
    {
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    private sealed class ExtractState
    {
        public long Done, Total, Written;
        public long MaxOutputBytes = long.MaxValue;
        public int Entries, MaxEntries = int.MaxValue;
        public string? SourceArchive;
        public int Files, FilesTotal;
        public bool? GlobalOverwrite; // null = pytaj
        public string? ZoneIdentifier; // znacznik „z internetu” archiwum, przenoszony na wypakowane pliki
    }

    private static void CopyWithProgress(Stream src, Stream dst, string name, ExtractState st, IProgress<ProgressInfo>? progress, CancellationToken ct)
    {
        var buf = new byte[BufferSize];
        int n;
        var last = Environment.TickCount64;
        while ((n = src.Read(buf, 0, buf.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            if (n > st.MaxOutputBytes - st.Written) throw new IOException("Extraction output limit exceeded.");
            dst.Write(buf, 0, n);
            st.Written += n;
            st.Done += n;
            if (progress != null && Environment.TickCount64 - last > 100)
            {
                last = Environment.TickCount64;
                progress.Report(new ProgressInfo(name, st.Done, st.Total, st.Files, st.FilesTotal));
            }
        }
    }

    /// <summary>Zwraca ścieżkę do zapisu albo null, gdy plik ma zostać pominięty.</summary>
    private static string? ResolveConflict(string target, ExtractOptions o, ExtractState st)
    {
        if (!File.Exists(target)) return target;
        if (st.GlobalOverwrite == true) return target;
        if (st.GlobalOverwrite == false) return null;
        var choice = o.OnConflict?.Invoke(target) ?? OverwriteChoice.Yes;
        switch (choice)
        {
            case OverwriteChoice.Yes: return target;
            case OverwriteChoice.No: return null;
            case OverwriteChoice.YesToAll: st.GlobalOverwrite = true; return target;
            case OverwriteChoice.NoToAll: st.GlobalOverwrite = false; return null;
            case OverwriteChoice.Rename: return UniqueName(target);
            default: throw new OperationCanceledException();
        }
    }

    private static void WriteOne(IEntry entry, Func<Stream> open, string destDir, ExtractOptions o, ExtractState st,
        IProgress<ProgressInfo>? progress, CancellationToken ct, string? overridePath = null)
    {
        if (++st.Entries > st.MaxEntries) throw new IOException("Extraction entry limit exceeded.");
        var itemPath = overridePath ?? NormalizeEntryPath(entry.Key ?? "");
        var target = TargetPath(destDir, itemPath, o);
        if (target == null) return;
        CheckExtractionPath(destDir, target);
        if (st.SourceArchive != null && target.Equals(st.SourceArchive,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new IOException("Extraction blocked: cannot overwrite the source archive.");
        if (entry.IsDirectory)
        {
            if (o.KeepFolders) Directory.CreateDirectory(target);
            return;
        }
        bool targetExisted = File.Exists(target);
        var final = ResolveConflict(target, o, st);
        if (final == null) { st.Done += entry.Size; st.Files++; return; }
        CheckExtractionPath(destDir, final);
        Directory.CreateDirectory(Path.GetDirectoryName(final)!);
        CheckExtractionPath(destDir, final);
        // Unikatowy plik obok celu; CreateNew nie nadpisze istniejącego pliku ani dowiązania.
        var tmp = Path.Combine(Path.GetDirectoryName(final)!, ".paker-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var src = open())
            using (var dst = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
            {
                created = true;
                CopyWithProgress(src, dst, itemPath, st, progress, ct);
                dst.Flush();
            }
            ct.ThrowIfCancellationRequested();
            CheckExtractionPath(destDir, final);
            // Nie usuwaj istniejącego pliku zanim nowy jest gotowy. Nie nadpisuj pliku,
            // który pojawił się po decyzji użytkownika ani pliku wybranego przez Rename.
            File.Move(tmp, final, targetExisted && string.Equals(target, final, StringComparison.Ordinal));
            CopyZoneIdentifier(st.ZoneIdentifier, final);
            if (entry.LastModifiedTime is { } t && t.Year > 1980)
                try { File.SetLastWriteTime(final, t); } catch { }
        }
        catch
        {
            if (created) try { File.Delete(tmp); } catch { }
            throw;
        }
        st.Files++;
        progress?.Report(new ProgressInfo(itemPath, st.Done, st.Total, st.Files, st.FilesTotal));
    }

    /// <summary>Znacznik „pobrano z internetu” (Mark-of-the-Web) archiwum – null, gdy go nie ma lub poza Windows.</summary>
    internal static string? ReadZoneIdentifier(string archivePath)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try { return File.ReadAllText(archivePath + ":Zone.Identifier"); } catch { return null; }
    }

    /// <summary>Przenosi znacznik pochodzenia z internetu na wypakowany plik, żeby SmartScreen i Office go nie pomijały.</summary>
    internal static void CopyZoneIdentifier(string? zone, string file)
    {
        if (zone == null) return;
        try { File.WriteAllText(file + ":Zone.Identifier", zone); } catch { }
    }

    /// <summary>Wypakowuje archiwum do wskazanego folderu.</summary>
    public static int Extract(string path, string destDir, ExtractOptions o, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        if (o.MaxOutputBytes <= 0 || o.MaxEntries <= 0) throw new ArgumentOutOfRangeException(nameof(o));
        RejectReparsePoint(destDir);
        Directory.CreateDirectory(destDir);
        RejectReparsePoint(destDir);
        var contents = List(path, o.Password);
        if (contents.IsEncrypted && string.IsNullOrEmpty(o.Password)) throw new PasswordRequiredException();
        var selected = contents.Items.Where(i => !i.IsDirectory && Selected(i.Path, o)).ToList();
        if (selected.Count > o.MaxEntries) throw new PakerException("Extraction entry limit exceeded.");
        var total = selected.Sum(i => Math.Max(0, i.Size));
        if (total > o.MaxOutputBytes) throw new PakerException("Extraction output limit exceeded.");
        var st = new ExtractState { Total = total, FilesTotal = selected.Count, ZoneIdentifier = ReadZoneIdentifier(path),
            MaxOutputBytes = o.MaxOutputBytes, MaxEntries = o.MaxEntries, SourceArchive = Path.GetFullPath(path) };
        var gzSingleName = contents.FormatName == "GZip" && contents.Items.Count == 1 ? contents.Items[0].Path : null;

        try
        {
            using var fs = File.OpenRead(path);
            IArchive? arc = null;
            using var _ = new DisposeLater(() => arc?.Dispose());
            foreach (var (e, open) in Sequence(contents, o.Password, fs, d => arc = d))
            {
                ct.ThrowIfCancellationRequested();
                var p = NormalizeEntryPath(e.Key ?? "");
                if (p.Length == 0 && gzSingleName != null) p = gzSingleName;
                if (!Selected(p, o)) continue;
                WriteOne(e, open, destDir, o, st, progress, ct, p);
            }
            return st.Files;
        }
        catch (Exception ex) { throw TranslateException(ex, o.Password); }
    }

    /// <summary>
    /// „Wypakuj inteligentnie”: jeśli archiwum ma jeden folder główny – wypakuj obok,
    /// w przeciwnym razie do nowego folderu nazwanego jak archiwum. Zwraca folder z wynikiem.
    /// </summary>
    public static string SmartExtract(string path, ExtractOptions o, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var contents = List(path, o.Password);
        var roots = contents.Items.Select(i => i.Path.Split('/')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        bool singleFolder = roots.Count == 1 && contents.Items.Any(i => i.IsDirectory && i.Path.Equals(roots[0], StringComparison.OrdinalIgnoreCase));
        bool singleFile = contents.Items.Count == 1 && !contents.Items[0].IsDirectory;
        if ((singleFolder && !Directory.Exists(Path.Combine(parent, roots[0]))) || singleFile)
        {
            Extract(path, parent, o, progress, ct);
            return singleFile ? parent : Path.Combine(parent, roots[0]);
        }
        var dest = Path.Combine(parent, ArchiveBaseName(path));
        if (File.Exists(dest)) dest = UniqueName(dest);
        Extract(path, dest, o, progress, ct);
        return dest;
    }

    /// <summary>Nazwa archiwum bez rozszerzeń (.tar.gz, .part1.rar, .7z.001 itd.).</summary>
    public static string ArchiveBaseName(string path)
    {
        var n = Path.GetFileName(path);
        n = System.Text.RegularExpressions.Regex.Replace(n,
            @"(\.part\d+)?\.(rar|zip|zipx|7z|tar|tgz|tbz2?|txz|tlz|gz|bz2|xz|lz|zst|arj|arc|ace|cbz|cbr|jar|apk|epub)(\.\d{3})?$|\.(tar)\.(gz|bz2|xz|lz|zst)$|\.\d{3}$",
            "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\.tar$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return n.Length == 0 ? L.T("archiwum") : n;
    }

    /// <summary>Przechodzi kolejno przez wszystkie wpisy w najwydajniejszy sposób dla danego archiwum.</summary>
    private static IEnumerable<(IEntry entry, Func<Stream> open)> Sequence(ArchiveContents c, string? password, Stream fs, Action<IArchive> keep)
    {
        if (c.StreamOnly)
        {
            using var r = ReaderFactory.OpenReader(fs, MakeReaderOptions(password));
            while (r.MoveToNextEntry()) yield return (r.Entry, () => r.OpenEntryStream());
            yield break;
        }
        var a = OpenArchive(c.FilePath, password);
        keep(a);
        if (a.IsSolid || a.Type == ArchiveType.SevenZip)
        {
            using var r = a.ExtractAllEntries();
            while (r.MoveToNextEntry()) yield return (r.Entry, () => r.OpenEntryStream());
        }
        else
        {
            foreach (var e in a.Entries) yield return (e, e.OpenEntryStream);
        }
    }

    private sealed class DisposeLater(Action a) : IDisposable { public void Dispose() => a(); }

    // ───────────────────────────── test ─────────────────────────────

    /// <summary>Sprawdza integralność – rozpakowuje wszystko „w próżnię”, weryfikując sumy kontrolne.</summary>
    public static (int ok, List<string> errors) Test(string path, string? password, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        var contents = List(path, password);
        if (contents.IsEncrypted && string.IsNullOrEmpty(password)) throw new PasswordRequiredException();
        var st = new ExtractState { Total = contents.TotalSize, FilesTotal = contents.Items.Count(i => !i.IsDirectory) };
        var errors = new List<string>();
        int ok = 0, pwErrors = 0;
        try
        {
            using var fs = File.OpenRead(path);
            IArchive? a = null;
            using var _ = new DisposeLater(() => a?.Dispose());
            foreach (var (entry, open) in Sequence(contents, password, fs, d => a = d))
            {
                {
                    ct.ThrowIfCancellationRequested();
                    if (entry.IsDirectory) continue;
                    var name = NormalizeEntryPath(entry.Key ?? "");
                    try
                    {
                        using var s = open();
                        CopyWithProgress(s, Stream.Null, name, st, progress, ct);
                        ok++;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        var te = TranslateException(ex, password);
                        if (te is PakerException { NeedsPassword: true }) pwErrors++;
                        errors.Add($"{name}: {te.Message}");
                    }
                    st.Files++;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            errors.Add(TranslateException(ex, password).Message);
        }
        if (errors.Count > 0 && ok == 0 && pwErrors == errors.Count) throw new WrongPasswordException();
        return (ok, errors);
    }

    // ───────────────────────────── pakowanie ─────────────────────────────

    private sealed record SourceEntry(string EntryName, string? FilePath, bool IsDir, long Size, DateTime Modified);

    private static List<SourceEntry> CollectSources(IEnumerable<string> sources, string targetFolder, bool contentsOnly, string? excludeFile)
    {
        var list = new List<SourceEntry>();
        var prefix = string.IsNullOrEmpty(targetFolder) ? "" : targetFolder.Trim('/') + "/";
        foreach (var raw in sources)
        {
            var src = Path.GetFullPath(raw);
            if (File.Exists(src))
            {
                var fi = new FileInfo(src);
                list.Add(new SourceEntry(prefix + fi.Name, fi.FullName, false, fi.Length, fi.LastWriteTime));
            }
            else if (Directory.Exists(src))
            {
                var di = new DirectoryInfo(src);
                var baseName = contentsOnly ? "" : di.Name + "/";
                if (!contentsOnly) list.Add(new SourceEntry(prefix + di.Name, null, true, 0, di.LastWriteTime));
                foreach (var e in di.EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
                {
                    var rel = Path.GetRelativePath(di.FullName, e.FullName).Replace('\\', '/');
                    if (e is DirectoryInfo) list.Add(new SourceEntry(prefix + baseName + rel, null, true, 0, e.LastWriteTime));
                    else if (e is FileInfo f && !string.Equals(f.FullName, excludeFile, StringComparison.OrdinalIgnoreCase))
                        list.Add(new SourceEntry(prefix + baseName + rel, f.FullName, false, f.Length, f.LastWriteTime));
                }
            }
            else throw new PakerException(L.F("Nie znaleziono: {0}", raw));
        }
        return list;
    }

    private static IWriter OpenWriter(Stream output, CreateOptions o, long totalSize, int count)
    {
        int lvl = Math.Clamp(o.Level, 0, 9);
        var enc = new ArchiveEncoding { Default = Encoding.UTF8 };
        switch (o.Format)
        {
            case OutputFormat.Zip:
                return WriterFactory.OpenWriter(output, ArchiveType.Zip,
                    new ZipWriterOptions(lvl == 0 ? CompressionType.None : CompressionType.Deflate, lvl)
                    {
                        ArchiveEncoding = enc,
                        UseZip64 = totalSize > 0xF0000000L || count > 65000,
                        LeaveStreamOpen = true,
                    });
            case OutputFormat.SevenZip:
                return WriterFactory.OpenWriter(output, ArchiveType.SevenZip,
                    new SevenZipWriterOptions(CompressionType.LZMA2) { CompressionLevel = Math.Max(1, lvl), ArchiveEncoding = enc, LeaveStreamOpen = true });
            case OutputFormat.GZip:
                return WriterFactory.OpenWriter(output, ArchiveType.GZip, new GZipWriterOptions(Math.Max(1, lvl)) { LeaveStreamOpen = true });
            default:
                var ct = o.Format switch
                {
                    OutputFormat.TarGz => CompressionType.GZip,
                    OutputFormat.TarBz2 => CompressionType.BZip2,
                                    _ => CompressionType.None
                };
                return WriterFactory.OpenWriter(output, ArchiveType.Tar,
                    new TarWriterOptions(ct, true) { ArchiveEncoding = enc, LeaveStreamOpen = true, CompressionLevel = Math.Max(1, lvl) });
        }
    }

    // ───────────────────────── opis archiwum (komentarz ZIP) ─────────────────────────

    /// <summary>Tylko ZIP ma standardowe miejsce na opis całego archiwum.</summary>
    public static bool SupportsComment(string path)
    {
        var e = Path.GetExtension(path).ToLowerInvariant();
        return e is ".zip" or ".zipx";
    }

    private static bool FindEndRecord(FileStream fs, out long pos, out int len)
    {
        pos = 0; len = 0;
        long total = fs.Length;
        if (total < 22) return false;
        int max = (int)Math.Min(total, 22 + 65535);
        var buf = new byte[max];
        fs.Seek(total - max, SeekOrigin.Begin);
        int got = 0;
        while (got < max) { int n = fs.Read(buf, got, max - got); if (n <= 0) break; got += n; }
        for (int i = max - 22; i >= 0; i--)
        {
            if (buf[i] != 0x50 || buf[i + 1] != 0x4B || buf[i + 2] != 5 || buf[i + 3] != 6) continue;
            int cl = buf[i + 20] | (buf[i + 21] << 8);
            if (i + 22 + cl != max) continue;
            pos = total - max + i; len = cl; return true;
        }
        return false;
    }

    /// <summary>Odczytuje opis archiwum ZIP. Zwraca null, gdy go nie ma albo format go nie obsługuje.</summary>
    public static string? ReadComment(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (!FindEndRecord(fs, out var pos, out var len) || len == 0) return null;
            var b = new byte[len];
            fs.Seek(pos + 22, SeekOrigin.Begin);
            int got = 0;
            while (got < len) { int n = fs.Read(b, got, len - got); if (n <= 0) break; got += n; }
            var text = new System.Text.UTF8Encoding(false, false).GetString(b, 0, got).Replace("\0", "");
            return text.Trim().Length == 0 ? null : text;
        }
        catch { return null; }
    }

    /// <summary>Zapisuje (lub usuwa – pusty tekst) opis archiwum ZIP, bez przepisywania pliku.</summary>
    public static void SetComment(string path, string? comment)
    {
        if (!SupportsComment(path)) throw new PakerException(L.T("Opis archiwum można dodać tylko do plików ZIP."));
        var bytes = string.IsNullOrWhiteSpace(comment) ? Array.Empty<byte>() : System.Text.Encoding.UTF8.GetBytes(comment.Trim());
        if (bytes.Length > 0xFFFF) throw new PakerException(L.T("Opis jest za długi (maksymalnie około 65 000 bajtów)."));
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(path, FileAttributes.Normal);
            using var fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            if (!FindEndRecord(fs, out var pos, out _)) throw new PakerException(L.T("Nie znaleziono końca archiwum ZIP – plik może być uszkodzony."));
            fs.Seek(pos + 20, SeekOrigin.Begin);
            fs.WriteByte((byte)bytes.Length); fs.WriteByte((byte)(bytes.Length >> 8));
            fs.Write(bytes, 0, bytes.Length);
            fs.SetLength(pos + 22 + bytes.Length);
        }
        catch (PakerException) { throw; }
        catch (Exception ex) { throw new PakerException(L.F("Nie udało się zapisać opisu: {0}", ex.Message), ex); }
    }

    /// <summary>Tworzy nowe archiwum z podanych plików i folderów.</summary>
    public static void Create(string destPath, IReadOnlyList<string> sources, CreateOptions o, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        destPath = Path.GetFullPath(destPath);
        var entries = CollectSources(sources, "", o.ContentsOnly, destPath);
        if (o.Format == OutputFormat.GZip && entries.Count(e => !e.IsDir) != 1)
            throw new PakerException(L.T("Format GZ mieści tylko jeden plik. Do wielu plików wybierz TAR.GZ, ZIP albo 7z."));
        WriteArchive(destPath, o, entries, null, null, progress, ct);
    }

    /// <summary>
    /// Modyfikuje istniejące archiwum: usuwa wskazane ścieżki i/lub dodaje nowe pliki (do folderu targetFolder).
    /// Archiwum jest przepisywane do pliku tymczasowego, a potem podmieniane.
    /// </summary>
    public static void Modify(string archivePath, string? password, IReadOnlyCollection<string> removePaths,
        IReadOnlyList<string> addSources, string targetFolder, int level, IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        var fmt = OutputFormats.FromFileName(archivePath) ?? throw new PakerException(L.T("Ten format archiwum można tylko rozpakować – modyfikacja działa dla ZIP, 7z i TAR."));
        var contents = List(archivePath, password);
        if (contents.IsEncrypted && fmt != OutputFormat.Zip)
            throw new PakerException(L.T("Zaszyfrowanego archiwum 7z nie można modyfikować (po zapisie straciłoby hasło). Wypakuj je i utwórz nowe."));
        if (contents.IsEncrypted && string.IsNullOrEmpty(password)) throw new PasswordRequiredException();
        var adds = CollectSources(addSources, targetFolder, false, Path.GetFullPath(archivePath));
        var addNames = new HashSet<string>(adds.Select(a => a.EntryName), StringComparer.OrdinalIgnoreCase);
        var ex = new ExtractOptions { OnlyPaths = removePaths };
        bool Keep(string p) => !(removePaths.Count > 0 && Selected(p, ex)) && !addNames.Contains(p);
        WriteArchive(Path.GetFullPath(archivePath), new CreateOptions { Format = fmt, Level = level, Password = contents.IsEncrypted ? password : null, Comment = fmt == OutputFormat.Zip ? ReadComment(archivePath) : null }, adds, contents, Keep, progress, ct, password);
    }

    private static void WriteArchive(string destPath, CreateOptions o, List<SourceEntry> entries, ArchiveContents? existing,
        Func<string, bool>? keepExisting, IProgress<ProgressInfo>? progress, CancellationToken ct, string? password = null)
    {
        var st = new ExtractState
        {
            Total = entries.Sum(e => e.Size) + (existing?.Items.Where(i => !i.IsDirectory && keepExisting!(i.Path)).Sum(i => i.Size) ?? 0),
            FilesTotal = entries.Count(e => !e.IsDir) + (existing?.Items.Count(i => !i.IsDirectory && keepExisting!(i.Path)) ?? 0),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
        var tmp = destPath + ".paker-tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite, FileShare.None, BufferSize))
            {
                using (var w = OpenSink(fs, o, st.Total, st.FilesTotal))
                {
                    // 1) przepisanie zawartości istniejącego archiwum
                    if (existing != null)
                    {
                        using var srcFs = File.OpenRead(existing.FilePath);
                        IArchive? a = null;
                        using var _ = new DisposeLater(() => a?.Dispose());
                        foreach (var (entry, open) in Sequence(existing, password, srcFs, d => a = d))
                        {
                            ct.ThrowIfCancellationRequested();
                            var p = NormalizeEntryPath(entry.Key ?? "");
                            if (p.Length == 0 || !keepExisting!(p)) continue;
                            if (entry.IsDirectory) { w.Dir(p, entry.LastModifiedTime); continue; }
                            using var es = open();
                            using var ps = new ProgressReadStream(es, n => Advance(n, p));
                            w.File(p, ps, entry.LastModifiedTime ?? DateTime.Now, entry.Size);
                            st.Files++;
                        }
                    }
                    // 2) nowe pliki
                    foreach (var e in entries)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (e.IsDir)
                        {
                            if (o.Format != OutputFormat.GZip) w.Dir(e.EntryName, e.Modified);
                            continue;
                        }
                        using var src = new FileStream(e.FilePath!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferSize);
                        using var ps = new ProgressReadStream(src, n => Advance(n, e.EntryName));
                        w.File(e.EntryName, ps, e.Modified, e.Size);
                        st.Files++;
                    }
                }
            }
            if (File.Exists(destPath)) { File.SetAttributes(destPath, FileAttributes.Normal); File.Delete(destPath); }
            File.Move(tmp, destPath);
            progress?.Report(new ProgressInfo("", st.Total, st.Total, st.FilesTotal, st.FilesTotal));
        }
        catch (Exception ex)
        {
            try { File.Delete(tmp); } catch { }
            throw TranslateException(ex, password);
        }

        void Advance(int n, string name)
        {
            ct.ThrowIfCancellationRequested();
            st.Done += n;
            progress?.Report(new ProgressInfo(name, st.Done, st.Total, st.Files, st.FilesTotal));
        }
    }

    private interface IEntrySink : IDisposable
    {
        void File(string name, Stream s, DateTime modified, long size);
        void Dir(string name, DateTime? modified);
    }

    private static IEntrySink OpenSink(Stream output, CreateOptions o, long total, int count) =>
        o.Format == OutputFormat.Zip
            ? new ZipSink(output, o.Password, o.Level, o.Comment)
            : new WriterSink(OpenWriter(output, o, total, count));

    private sealed class WriterSink(IWriter w) : IEntrySink
    {
        public void File(string name, Stream s, DateTime modified, long size)
        {
            if (w is SharpCompress.Writers.Tar.TarWriter tw) tw.Write(name, s, modified, size);
            else w.Write(name, s, modified);
        }
        public void Dir(string name, DateTime? modified) => w.WriteDirectory(name, modified);
        public void Dispose() => w.Dispose();
    }

    /// <summary>ZIP szyfrowany AES-256 (zgodny z 7-Zip, WinRAR, Bandizip).</summary>
    private sealed class ZipSink(Stream output, string? password, int level, string? comment) : IEntrySink
    {
        private readonly ZipFileWriter _w = new(output, password, level) { Comment = comment };
        public void File(string name, Stream s, DateTime modified, long size) => _w.WriteFile(name, s, modified, size);
        public void Dir(string name, DateTime? modified) => _w.WriteDirectory(name, modified);
        public void Dispose() => _w.Dispose();
    }

    /// <summary>Wypakowuje pojedyncze pliki do folderu tymczasowego (podgląd, przeciąganie do Eksploratora).</summary>
    public static List<string> ExtractToTemp(string archivePath, string? password, IReadOnlyCollection<string> paths, string? stripPrefix,
        IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
        => ExtractToTempMap(archivePath, password, paths, stripPrefix, progress, ct).Values.ToList();

    /// <summary>Jak <see cref="ExtractToTemp"/>, ale zwraca słownik: ścieżka wpisu w archiwum → plik tymczasowy.</summary>
    public static Dictionary<string, string> ExtractToTempMap(string archivePath, string? password, IReadOnlyCollection<string> paths, string? stripPrefix,
        IProgress<ProgressInfo>? progress = null, CancellationToken ct = default)
    {
        var dir = Path.Combine(Path.GetTempPath(), "Paker", Guid.NewGuid().ToString("N")[..8]);
        Extract(archivePath, dir, new ExtractOptions { Password = password, OnlyPaths = paths, StripPrefix = stripPrefix }, progress, ct);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            var rel = string.IsNullOrEmpty(stripPrefix) ? p : p[(stripPrefix.TrimEnd('/').Length + 1)..];
            var full = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full) || Directory.Exists(full)) map[p] = full;
        }
        return map;
    }
}

/// <summary>Strumień tylko-do-odczytu raportujący postęp (powtórne czytanie po przewinięciu nie zawyża postępu).</summary>
internal sealed class ProgressReadStream(Stream inner, Action<int> onRead) : Stream
{
    private long _pos, _high, _pending;
    public override bool CanRead => true;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => inner.Length;
    public override long Position
    {
        get => _pos;
        set { inner.Position = value; _pos = value; }
    }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count)
    {
        var n = inner.Read(buffer, offset, count);
        _pos += n;
        if (_pos > _high) { _pending += _pos - _high; _high = _pos; }
        if (n == 0 || _pending >= 256 * 1024) { if (_pending > 0) onRead((int)_pending); _pending = 0; }
        return n;
    }
    public override long Seek(long offset, SeekOrigin origin) { _pos = inner.Seek(offset, origin); return _pos; }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
