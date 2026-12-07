namespace Paker;

/// <summary>
/// Dane przeciągania z odroczonym rozpakowaniem: pliki są rozpakowywane dopiero wtedy, gdy miejsce docelowe
/// (np. pulpit) faktycznie o nie poprosi – czyli po upuszczeniu, a nie w chwili rozpoczęcia przeciągania.
/// </summary>
internal sealed class LazyFileDrag : DataObject
{
    private readonly Func<string[]?> _extract;
    private readonly object _lock = new();
    private bool _done;
    private string[] _files = Array.Empty<string>();

    public LazyFileDrag(Func<string[]?> extract)
    {
        _extract = extract;
        // Atrapa tylko po to, by format „lista plików” był widoczny dla celu upuszczenia (bez konwersji na FileName/FileNameW).
        SetData(DataFormats.FileDrop, false, new[] { Path.Combine(Path.GetTempPath(), "Paker") });
    }

    public override object? GetData(string format, bool autoConvert)
    {
        if (string.Equals(format, DataFormats.FileDrop, StringComparison.OrdinalIgnoreCase)) return Resolve();
        return base.GetData(format, autoConvert);
    }

    private string[] Resolve()
    {
        lock (_lock)
        {
            if (!_done)
            {
                _done = true; // jedna próba: anulowanie lub błąd = pusta lista, bez ponownego pytania o hasło
                _files = _extract() ?? Array.Empty<string>();
            }
            return _files;
        }
    }
}
