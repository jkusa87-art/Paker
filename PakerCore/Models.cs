using Paker.Core;
namespace Paker.Core;

/// <summary>Pojedynczy element archiwum (plik lub folder).</summary>
public sealed record ArchiveItem(
    string Path,          // znormalizowana ścieżka z separatorem '/'
    string Key,           // oryginalny klucz wpisu w archiwum
    bool IsDirectory,
    long Size,
    long PackedSize,
    DateTime? Modified,
    bool IsEncrypted,
    string Method,
    long Crc)
{
    public string Name => Path.Contains('/') ? Path[(Path.LastIndexOf('/') + 1)..] : Path;
}

public sealed class ArchiveContents
{
    public required string FilePath { get; init; }
    public required string FormatName { get; init; }
    public bool IsSolid { get; init; }
    public bool IsEncrypted { get; init; }
    public bool CanModify { get; init; }
    /// <summary>Archiwum czytane wyłącznie strumieniowo (np. .tar.gz, ARJ, ACE).</summary>
    public bool StreamOnly { get; init; }
    public required IReadOnlyList<ArchiveItem> Items { get; init; }
    public long TotalSize => Items.Where(i => !i.IsDirectory).Sum(i => i.Size);
    public long TotalPacked => Items.Where(i => !i.IsDirectory).Sum(i => Math.Max(0, i.PackedSize));
}

/// <summary>Formaty, które program potrafi tworzyć.</summary>
public enum OutputFormat { Zip, SevenZip, Tar, TarGz, TarBz2, GZip }

public static class OutputFormats
{
    public static string Extension(OutputFormat f) => f switch
    {
        OutputFormat.Zip => ".zip",
        OutputFormat.SevenZip => ".7z",
        OutputFormat.Tar => ".tar",
        OutputFormat.TarGz => ".tar.gz",
        OutputFormat.TarBz2 => ".tar.bz2",
        OutputFormat.GZip => ".gz",
        _ => ".zip"
    };

    public static string DisplayName(OutputFormat f) => f switch
    {
        OutputFormat.Zip => "ZIP",
        OutputFormat.SevenZip => "7z (LZMA2)",
        OutputFormat.Tar => "TAR",
        OutputFormat.TarGz => "TAR.GZ",
        OutputFormat.TarBz2 => "TAR.BZ2",
        OutputFormat.GZip => L.T("GZ (jeden plik)"),
        _ => f.ToString()
    };

    /// <summary>Rozpoznaje format po nazwie pliku (do modyfikacji istniejącego archiwum).</summary>
    public static OutputFormat? FromFileName(string path)
    {
        var n = System.IO.Path.GetFileName(path).ToLowerInvariant();
        if (n.EndsWith(".tar.gz") || n.EndsWith(".tgz")) return OutputFormat.TarGz;
        if (n.EndsWith(".tar.bz2") || n.EndsWith(".tbz2") || n.EndsWith(".tbz")) return OutputFormat.TarBz2;
        if (n.EndsWith(".tar")) return OutputFormat.Tar;
        if (n.EndsWith(".zip")) return OutputFormat.Zip;
        if (n.EndsWith(".7z")) return OutputFormat.SevenZip;
        return null;
    }
}

public readonly record struct ProgressInfo(string CurrentFile, long BytesDone, long BytesTotal, int FilesDone, int FilesTotal)
{
    public int Percent => BytesTotal <= 0 ? 0 : (int)Math.Clamp(BytesDone * 100 / BytesTotal, 0, 100);
}

public enum OverwriteChoice { Yes, No, YesToAll, NoToAll, Rename, Cancel }

public sealed class ExtractOptions
{
    public string? Password { get; set; }
    /// <summary>Jeśli ustawione – wypakowane zostaną tylko elementy o tych ścieżkach (oraz zawartość wskazanych folderów).</summary>
    public IReadOnlyCollection<string>? OnlyPaths { get; set; }
    /// <summary>Prefiks ścieżki do obcięcia (np. bieżący folder w archiwum, aby wypakować „od tego miejsca”).</summary>
    public string? StripPrefix { get; set; }
    /// <summary>Pyta co zrobić z istniejącym plikiem. Gdy null – nadpisuje.</summary>
    public Func<string, OverwriteChoice>? OnConflict { get; set; }
    /// <summary>Maksymalna suma wypakowanych bajtów (1 TiB domyślnie; można zmienić w wywołaniu API).</summary>
    public long MaxOutputBytes { get; set; } = 1L << 40;
    /// <summary>Limit przetwarzanych wpisów (pliki i katalogi).</summary>
    public int MaxEntries { get; set; } = 1_000_000;
    public bool KeepFolders { get; set; } = true;
}

public sealed class CreateOptions
{
    public OutputFormat Format { get; set; } = OutputFormat.Zip;
    /// <summary>0 = bez kompresji … 9 = maksymalna.</summary>
    public int Level { get; set; } = 6;
    /// <summary>Przy tworzeniu kopii zapasowej – nie dołączaj folderu nadrzędnego, tylko jego zawartość.</summary>
    public bool ContentsOnly { get; set; }
    /// <summary>Hasło (tylko ZIP – szyfrowanie AES-256).</summary>
    public string? Password { get; set; }
    /// <summary>Opis archiwum (tylko ZIP).</summary>
    public string? Comment { get; set; }
}

public class PakerException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Interfejs powinien zapytać o hasło i spróbować ponownie.</summary>
    public bool NeedsPassword { get; init; }
}
public sealed class PasswordRequiredException : PakerException
{
    public PasswordRequiredException() : base(L.T("Archiwum jest zaszyfrowane – podaj hasło.")) { NeedsPassword = true; }
}
public sealed class WrongPasswordException : PakerException
{
    public WrongPasswordException(Exception? inner = null) : base(L.T("Nieprawidłowe hasło albo uszkodzone archiwum."), inner) { NeedsPassword = true; }
}
