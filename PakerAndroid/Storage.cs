using Paker.Core;
using Android.Content;
using Android.Provider;
using Android.Webkit;
using AUri = Android.Net.Uri;

namespace Paker.Droid;

/// <summary>Kopiowanie plików między pamięcią aplikacji a systemem (Pobrane, wybrany folder, udostępnione pliki).</summary>
internal static class Storage
{
    public const string Authority = "io.github.jkusa87art.paker.files";

    public static string DisplayName(Context ctx, AUri uri)
    {
        try
        {
            if (uri.Scheme == "file") return Path.GetFileName(uri.Path ?? "plik");
            using var c = ctx.ContentResolver!.Query(uri, new[] { "_display_name" }, null, null, null);
            if (c != null && c.MoveToFirst())
            {
                var n = c.GetString(0);
                if (!string.IsNullOrWhiteSpace(n)) return n!;
            }
        }
        catch { }
        var last = uri.LastPathSegment ?? "plik";
        return last.Contains('/') ? last[(last.LastIndexOf('/') + 1)..] : last;
    }

    /// <summary>Kopiuje plik wskazany przez URI do folderu w pamięci podręcznej aplikacji.</summary>
    public static string CopyToCache(Context ctx, AUri uri, string dir, Action<long>? onBytes = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(dir);
        var name = SafeName(DisplayName(ctx, uri));
        var target = Unique(Path.Combine(dir, name));
        using var input = ctx.ContentResolver!.OpenInputStream(uri) ?? throw new IOException(L.T("Nie można odczytać pliku."));
        using var output = File.Create(target);
        var buf = new byte[1 << 16];
        int n;
        long total = 0;
        while ((n = input.Read(buf, 0, buf.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            output.Write(buf, 0, n);
            total += n;
            onBytes?.Invoke(total);
        }
        return target;
    }

    /// <summary>Kopiuje cały folder wybrany przez użytkownika (drzewo SAF) do pamięci podręcznej.</summary>
    public static string CopyTreeToCache(Context ctx, AUri treeUri, string dir, CancellationToken ct = default)
    {
        var rootId = DocumentsContract.GetTreeDocumentId(treeUri)!;
        var rootDoc = DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootId)!;
        var rootName = SafeName(DisplayName(ctx, rootDoc));
        var target = Unique(Path.Combine(dir, rootName));
        Directory.CreateDirectory(target);
        CopyChildren(ctx, treeUri, rootId, target, ct);
        return target;
    }

    private static void CopyChildren(Context ctx, AUri treeUri, string parentId, string targetDir, CancellationToken ct)
    {
        var children = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentId)!;
        using var c = ctx.ContentResolver!.Query(children, new[] { "document_id", "_display_name", "mime_type" }, null, null, null);
        if (c == null) return;
        while (c.MoveToNext())
        {
            ct.ThrowIfCancellationRequested();
            var id = c.GetString(0)!;
            var name = SafeName(c.GetString(1) ?? "plik");
            var mime = c.GetString(2);
            if (mime == DocumentsContract.Document.MimeTypeDir)
            {
                var sub = Path.Combine(targetDir, name);
                Directory.CreateDirectory(sub);
                CopyChildren(ctx, treeUri, id, sub, ct);
            }
            else
            {
                var doc = DocumentsContract.BuildDocumentUriUsingTree(treeUri, id)!;
                using var input = ctx.ContentResolver!.OpenInputStream(doc);
                if (input == null) continue;
                using var output = File.Create(Unique(Path.Combine(targetDir, name)));
                input.CopyTo(output);
            }
        }
    }

    public static string SafeName(string name)
    {
        foreach (var ch in "/\\:*?\"<>|") name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "plik" : name.Trim();
    }

    public static string Unique(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    public static string MimeOf(string fileName)
    {
        var ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        var mime = string.IsNullOrEmpty(ext) ? null : MimeTypeMap.Singleton?.GetMimeTypeFromExtension(ext);
        return mime ?? ext switch
        {
            "7z" => "application/x-7z-compressed",
            "rar" => "application/vnd.rar",
            "gz" or "tgz" => "application/gzip",
            "bz2" => "application/x-bzip2",
            "tar" => "application/x-tar",
            _ => "application/octet-stream",
        };
    }

    public static AUri ProviderUri(Context ctx, string file) =>
        AndroidX.Core.Content.FileProvider.GetUriForFile(ctx, Authority, new Java.IO.File(file))!;

    // ───────────────────────── zapis wyników ─────────────────────────

    /// <summary>
    /// Zapisuje folder (lub pojedynczy plik) do Pobrane/Paker/&lt;subfolder&gt;.
    /// Android 10+: przez MediaStore (bez uprawnień), starsze: bezpośrednio do folderu Pobrane.
    /// Zwraca liczbę zapisanych plików.
    /// </summary>
    public static int SaveToDownloads(Context ctx, string source, string subfolder, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var files = EnumerateFiles(source);
        int count = 0;
        foreach (var (full, rel) in files)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(rel);
            var relDir = Path.GetDirectoryName(rel)?.Replace('\\', '/') ?? "";
            var name = Path.GetFileName(rel);
            var dest = string.Join('/', new[] { "Paker", subfolder, relDir }.Where(s => !string.IsNullOrEmpty(s)));
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                var values = new ContentValues();
                values.Put("_display_name", name);
                values.Put("mime_type", MimeOf(name));
                values.Put("relative_path", Android.OS.Environment.DirectoryDownloads + "/" + dest);
                values.Put("is_pending", 1);
                var resolver = ctx.ContentResolver!;
                var uri = resolver.Insert(MediaStore.Downloads.ExternalContentUri, values) ?? throw new IOException(L.T("Nie można utworzyć pliku w folderze Pobrane."));
                using (var output = resolver.OpenOutputStream(uri) ?? throw new IOException(L.T("Brak dostępu do folderu Pobrane.")))
                using (var input = File.OpenRead(full))
                    input.CopyTo(output);
                var done = new ContentValues();
                done.Put("is_pending", 0);
                resolver.Update(uri, done, null, null);
            }
            else
            {
#pragma warning disable CA1422, CS0618
                var root = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDownloads)!.AbsolutePath;
#pragma warning restore CA1422, CS0618
                var dir = Path.Combine(root, dest.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(dir);
                File.Copy(full, Unique(Path.Combine(dir, name)));
            }
            count++;
        }
        return count;
    }

    // One incoming file; verify actual destination and only then return to the LAN acknowledgement.
    public static void SaveVerifiedDownload(Context ctx, string source, string expected, CancellationToken ct)
    {
        string name = SafeName(Path.GetFileName(source));
        void Copy(Stream output)
        {
            using var input = File.OpenRead(source);
            var buffer = new byte[65536];
            int n;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0) { ct.ThrowIfCancellationRequested(); output.Write(buffer, 0, n); }
            output.Flush();
            ct.ThrowIfCancellationRequested();
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            var values = new ContentValues();
            values.Put("_display_name", name);
            values.Put("mime_type", MimeOf(name));
            values.Put("relative_path", Android.OS.Environment.DirectoryDownloads + "/Paker");
            values.Put("is_pending", 1);
            var resolver = ctx.ContentResolver!;
            var uri = resolver.Insert(MediaStore.Downloads.ExternalContentUri, values) ?? throw new IOException(L.T("Nie można utworzyć pliku w folderze Pobrane."));
            try
            {
                using (var output = resolver.OpenOutputStream(uri) ?? throw new IOException(L.T("Brak dostępu do folderu Pobrane."))) Copy(output);
                using (var input = resolver.OpenInputStream(uri) ?? throw new IOException("Cannot read saved file")) LanSavedFile.Check(input, expected, ct);
                var done = new ContentValues();
                done.Put("is_pending", 0);
                if (resolver.Update(uri, done, null, null) != 1) throw new IOException("Cannot publish saved file");
                using (var input = resolver.OpenInputStream(uri) ?? throw new IOException("Cannot read saved file")) LanSavedFile.Check(input, expected, ct);
            }
            catch { try { resolver.Delete(uri, null, null); } catch { } throw; }
        }
        else
        {
#pragma warning disable CA1422, CS0618
            var root = Android.OS.Environment.GetExternalStoragePublicDirectory(Android.OS.Environment.DirectoryDownloads)!.AbsolutePath;
#pragma warning restore CA1422, CS0618
            var dir = Path.Combine(root, "Paker");
            Directory.CreateDirectory(dir);
            var target = Unique(Path.Combine(dir, name));
            bool created = false;
            try
            {
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { created = true; Copy(output); output.Flush(true); }
                LanSavedFile.Check(target, expected, ct);
            }
            catch { if (created) try { File.Delete(target); } catch { } throw; }
        }
    }

    /// <summary>Zapisuje folder (lub plik) do folderu wybranego przez użytkownika (drzewo SAF).</summary>
    public static int SaveToTree(Context ctx, AUri treeUri, string source, string? subfolder, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var resolver = ctx.ContentResolver!;
        var rootId = DocumentsContract.GetTreeDocumentId(treeUri)!;
        var rootDoc = DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootId)!;
        if (!string.IsNullOrEmpty(subfolder))
            rootDoc = DocumentsContract.CreateDocument(resolver, rootDoc, DocumentsContract.Document.MimeTypeDir, subfolder) ?? rootDoc;
        var dirs = new Dictionary<string, AUri>(StringComparer.Ordinal) { [""] = rootDoc };

        AUri DirFor(string relDir)
        {
            if (dirs.TryGetValue(relDir, out var u)) return u;
            var parentRel = relDir.Contains('/') ? relDir[..relDir.LastIndexOf('/')] : "";
            var parent = DirFor(parentRel);
            var name = relDir.Contains('/') ? relDir[(relDir.LastIndexOf('/') + 1)..] : relDir;
            var created = DocumentsContract.CreateDocument(resolver, parent, DocumentsContract.Document.MimeTypeDir, name)
                          ?? throw new IOException(L.T("Nie można utworzyć folderu ") + name);
            dirs[relDir] = created;
            return created;
        }

        int count = 0;
        foreach (var (full, rel) in EnumerateFiles(source))
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(rel);
            var relDir = Path.GetDirectoryName(rel)?.Replace('\\', '/') ?? "";
            var name = Path.GetFileName(rel);
            var doc = DocumentsContract.CreateDocument(resolver, DirFor(relDir), MimeOf(name), name)
                      ?? throw new IOException(L.T("Nie można utworzyć pliku ") + name);
            using (var output = resolver.OpenOutputStream(doc) ?? throw new IOException(L.T("Brak dostępu do folderu.")))
            using (var input = File.OpenRead(full))
                input.CopyTo(output);
            count++;
        }
        return count;
    }

    private static List<(string full, string rel)> EnumerateFiles(string source)
    {
        if (File.Exists(source)) return new() { (source, Path.GetFileName(source)) };
        return Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Select(f => (f, Path.GetRelativePath(source, f).Replace('\\', '/'))).ToList();
    }

    public static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}
