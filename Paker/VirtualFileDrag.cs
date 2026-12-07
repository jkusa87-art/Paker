using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using IComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace Paker;

/// <summary>Plik lub folder przeciągany z archiwum (nazwa względna wobec bieżącego folderu, ze znakami „\”).</summary>
internal sealed record DragEntry(string ArchivePath, string RelativeName, bool IsDirectory, long Size, DateTime? Modified);

/// <summary>
/// Dane przeciągania w postaci „plików wirtualnych” (FileGroupDescriptorW + FileContents), jak w WinRAR i 7-Zip.
/// Nic nie jest rozpakowywane w trakcie przeciągania. Dopiero gdy miejsce docelowe (Eksplorator, pulpit) po upuszczeniu
/// zacznie czytać zawartość, wszystkie przeciągane pliki są rozpakowywane naraz – bez okien i bez blokowania pętli komunikatów.
/// </summary>
internal sealed class VirtualFileDrag : IComDataObject
{
    private const int S_OK = 0, S_FALSE = 1;
    private const int DV_E_FORMATETC = unchecked((int)0x80040064);
    private const int DV_E_TYMED = unchecked((int)0x80040069);
    private const int OLE_E_ADVISENOTSUPPORTED = unchecked((int)0x80040003);
    private const int DATA_S_SAMEFORMATETC = 0x00040130;
    private const int DESCRIPTOR_SIZE = 592;

    private static readonly short CfDescriptor = (short)RegisterClipboardFormat("FileGroupDescriptorW");
    private static readonly short CfContents = (short)RegisterClipboardFormat("FileContents");
    private static readonly short CfEffect = (short)RegisterClipboardFormat("Preferred DropEffect");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("shell32.dll")] private static extern int SHCreateStdEnumFmtEtc(uint cfmt, FORMATETC[] afmt, out IEnumFORMATETC ppenum);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileDescriptor
    {
        public uint dwFlags;
        public Guid clsid;
        public int sizelCx, sizelCy, pointlX, pointlY;
        public uint dwFileAttributes;
        public long ftCreationTime, ftLastAccessTime, ftLastWriteTime;
        public uint nFileSizeHigh, nFileSizeLow;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
    }

    private readonly IReadOnlyList<DragEntry> _entries;
    private readonly Func<IReadOnlyList<string>, IReadOnlyDictionary<string, string>> _extract;
    private readonly object _lock = new();
    private IReadOnlyDictionary<string, string>? _files;
    private bool _tried;

    /// <param name="extract">Rozpakowuje wskazane pliki (ścieżki w archiwum) i zwraca ścieżki plików tymczasowych.</param>
    public VirtualFileDrag(IReadOnlyList<DragEntry> entries, Func<IReadOnlyList<string>, IReadOnlyDictionary<string, string>> extract)
    {
        _entries = entries;
        _extract = extract;
    }

    private IReadOnlyDictionary<string, string> Files()
    {
        lock (_lock)
        {
            if (!_tried)
            {
                _tried = true; // jedna próba – błąd = brak plików, bez powtarzania
                _files = _extract(_entries.Where(e => !e.IsDirectory).Select(e => e.ArchivePath).ToList());
            }
            return _files ?? new Dictionary<string, string>();
        }
    }

    // ───────── IDataObject ─────────

    public int QueryGetData(ref FORMATETC format)
    {
        if (format.cfFormat == CfDescriptor) return (format.tymed & TYMED.TYMED_HGLOBAL) != 0 ? S_OK : DV_E_TYMED;
        if (format.cfFormat == CfContents) return (format.tymed & TYMED.TYMED_ISTREAM) != 0 ? S_OK : DV_E_TYMED;
        if (format.cfFormat == CfEffect) return (format.tymed & TYMED.TYMED_HGLOBAL) != 0 ? S_OK : DV_E_TYMED;
        return DV_E_FORMATETC;
    }

    public void GetData(ref FORMATETC format, out STGMEDIUM medium)
    {
        medium = default;
        if (format.cfFormat == CfDescriptor && (format.tymed & TYMED.TYMED_HGLOBAL) != 0)
        {
            medium.tymed = TYMED.TYMED_HGLOBAL;
            medium.unionmember = BuildDescriptor();
            return;
        }
        if (format.cfFormat == CfEffect && (format.tymed & TYMED.TYMED_HGLOBAL) != 0)
        {
            var h = Marshal.AllocHGlobal(4);
            Marshal.WriteInt32(h, 1); // DROPEFFECT_COPY
            medium.tymed = TYMED.TYMED_HGLOBAL;
            medium.unionmember = h;
            return;
        }
        if (format.cfFormat == CfContents && (format.tymed & TYMED.TYMED_ISTREAM) != 0)
        {
            var i = format.lindex;
            if (i < 0 || i >= _entries.Count || _entries[i].IsDirectory) Marshal.ThrowExceptionForHR(DV_E_FORMATETC);
            var entry = _entries[i];
            var stream = new LazyComStream(entry.Size, () =>
            {
                if (Files().TryGetValue(entry.ArchivePath, out var tmp))
                    return new FileStream(tmp, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                throw new IOException("Nie udało się rozpakować pliku.");
            });
            medium.tymed = TYMED.TYMED_ISTREAM;
            medium.unionmember = Marshal.GetComInterfaceForObject(stream, typeof(IStream));
            return;
        }
        Marshal.ThrowExceptionForHR(DV_E_FORMATETC);
    }

    private IntPtr BuildDescriptor()
    {
        var h = Marshal.AllocHGlobal(4 + _entries.Count * DESCRIPTOR_SIZE);
        Marshal.WriteInt32(h, _entries.Count);
        for (int i = 0; i < _entries.Count; i++)
        {
            var e = _entries[i];
            var d = new FileDescriptor { cFileName = e.RelativeName.Length > 259 ? e.RelativeName[^259..] : e.RelativeName };
            d.dwFlags = 0x4 /*FD_ATTRIBUTES*/ | 0x4000 /*FD_PROGRESSUI*/;
            if (e.IsDirectory) d.dwFileAttributes = 0x10;
            else
            {
                d.dwFileAttributes = 0x80;
                d.dwFlags |= 0x40; /*FD_FILESIZE*/
                d.nFileSizeLow = (uint)(e.Size & 0xFFFFFFFF);
                d.nFileSizeHigh = (uint)(e.Size >> 32);
            }
            if (e.Modified is { } m)
            {
                d.dwFlags |= 0x20; /*FD_WRITESTIME*/
                d.ftLastWriteTime = DateTime.SpecifyKind(m, DateTimeKind.Local).ToFileTimeUtc();
            }
            Marshal.StructureToPtr(d, h + 4 + i * DESCRIPTOR_SIZE, false);
        }
        return h;
    }

    public void GetDataHere(ref FORMATETC format, ref STGMEDIUM medium) => throw new NotImplementedException();

    public int GetCanonicalFormatEtc(ref FORMATETC formatIn, out FORMATETC formatOut)
    {
        formatOut = formatIn;
        formatOut.ptd = IntPtr.Zero;
        return DATA_S_SAMEFORMATETC;
    }

    public void SetData(ref FORMATETC formatIn, ref STGMEDIUM medium, bool release) { } // np. „Performed DropEffect” – ignorujemy

    public IEnumFORMATETC EnumFormatEtc(DATADIR direction)
    {
        if (direction != DATADIR.DATADIR_GET) Marshal.ThrowExceptionForHR(unchecked((int)0x80004001));
        var list = new[]
        {
            new FORMATETC { cfFormat = CfDescriptor, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL },
            new FORMATETC { cfFormat = CfContents, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_ISTREAM },
            new FORMATETC { cfFormat = CfEffect, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL },
        };
        Marshal.ThrowExceptionForHR(SHCreateStdEnumFmtEtc((uint)list.Length, list, out var en));
        return en;
    }

    public int DAdvise(ref FORMATETC pFormatetc, ADVF advf, IAdviseSink adviseSink, out int connection)
    {
        connection = 0;
        return OLE_E_ADVISENOTSUPPORTED;
    }
    public void DUnadvise(int connection) => Marshal.ThrowExceptionForHR(OLE_E_ADVISENOTSUPPORTED);
    public int EnumDAdvise(out IEnumSTATDATA? enumAdvise)
    {
        enumAdvise = null;
        return OLE_E_ADVISENOTSUPPORTED;
    }
}

/// <summary>Strumień COM tylko do odczytu; plik źródłowy (rozpakowany) otwierany dopiero przy pierwszym odczycie.</summary>
internal sealed class LazyComStream : IStream
{
    private readonly long _size;
    private readonly Func<Stream> _open;
    private Stream? _s;

    public LazyComStream(long size, Func<Stream> open) { _size = size; _open = open; }

    private Stream S => _s ??= _open();

    public void Read(byte[] pv, int cb, IntPtr pcbRead)
    {
        var n = S.Read(pv, 0, cb);
        if (pcbRead != IntPtr.Zero) Marshal.WriteInt32(pcbRead, n);
    }

    public void Seek(long dlibMove, int dwOrigin, IntPtr plibNewPosition)
    {
        var pos = S.Seek(dlibMove, (SeekOrigin)dwOrigin);
        if (plibNewPosition != IntPtr.Zero) Marshal.WriteInt64(plibNewPosition, pos);
    }

    public void Stat(out STATSTG pstatstg, int grfStatFlag)
    {
        pstatstg = new STATSTG { type = 2 /*STGTY_STREAM*/, cbSize = _s?.Length ?? _size, grfMode = 0 };
    }

    public void Clone(out IStream ppstm) => throw new NotImplementedException();
    public void CopyTo(IStream pstm, long cb, IntPtr pcbRead, IntPtr pcbWritten)
    {
        var buf = new byte[81920];
        long total = 0;
        while (total < cb)
        {
            var n = S.Read(buf, 0, (int)Math.Min(buf.Length, cb - total));
            if (n <= 0) break;
            pstm.Write(buf, n, IntPtr.Zero);
            total += n;
        }
        if (pcbRead != IntPtr.Zero) Marshal.WriteInt64(pcbRead, total);
        if (pcbWritten != IntPtr.Zero) Marshal.WriteInt64(pcbWritten, total);
    }
    public void Commit(int grfCommitFlags) { }
    public void LockRegion(long libOffset, long cb, int dwLockType) => throw new NotImplementedException();
    public void Revert() { }
    public void SetSize(long libNewSize) => throw new NotImplementedException();
    public void UnlockRegion(long libOffset, long cb, int dwLockType) => throw new NotImplementedException();
    public void Write(byte[] pv, int cb, IntPtr pcbWritten) => throw new NotImplementedException();
}
