using System.Diagnostics;
using System.Text;
using Paker.Core;

namespace Paker;

/// <summary>
/// Szybki podgląd pliku z archiwum bez „ręcznego” rozpakowywania: obrazy i pliki tekstowe
/// pokazujemy wprost w oknie. Pozostałe (PDF itp.) otwieramy w domyślnym programie.
/// </summary>
internal sealed class PreviewForm : Form
{
    private static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".jfif", ".gif", ".bmp", ".ico", ".tif", ".tiff", ".webp", ".emf", ".wmf" };

    private static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".log", ".md", ".markdown", ".json", ".xml", ".csv", ".tsv", ".ini", ".cfg", ".conf", ".config",
          ".cs", ".js", ".ts", ".jsx", ".tsx", ".html", ".htm", ".css", ".scss", ".less", ".py", ".rb", ".go",
          ".rs", ".c", ".cpp", ".cc", ".h", ".hpp", ".java", ".kt", ".php", ".sql", ".yml", ".yaml", ".toml",
          ".bat", ".cmd", ".ps1", ".sh", ".srt", ".vtt", ".nfo", ".gitignore", ".editorconfig", ".properties", ".gradle", ".m3u", ".reg", ".diff", ".patch" };

    /// <summary>Czy ten plik umiemy pokazać w oknie (obraz albo tekst).</summary>
    public static bool CanPreview(string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        return ImageExt.Contains(ext) || TextExt.Contains(ext);
    }

    private Image? _image;

    public PreviewForm(string tempPath, string displayName)
    {
        Text = displayName + " – " + Ui.AppName + " (" + L.T("podgląd") + ")";
        Icon = Ui.AppIcon;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(840, 600);
        MinimumSize = new Size(380, 280);

        var ext = Path.GetExtension(displayName).ToLowerInvariant();

        // ── pasek dolny ──
        var bar = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8) };
        var open = new Button { Text = L.T("Otwórz w domyślnym programie"), AutoSize = true, Height = 30, Location = new Point(8, 8) };
        open.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(tempPath) { UseShellExecute = true }); } catch (Exception ex) { Ui.Error(this, ex.Message); } };
        var save = new Button { Text = L.T("Zapisz jako…"), AutoSize = true, Height = 30, Location = new Point(open.Right + 8, 8) };
        save.Click += (_, _) => SaveAs(tempPath, displayName);
        var close = new Button { Text = L.T("Zamknij"), AutoSize = true, Height = 30, Anchor = AnchorStyles.Right | AnchorStyles.Top, DialogResult = DialogResult.Cancel };
        bar.Controls.AddRange(new Control[] { open, save, close });
        bar.Resize += (_, _) => close.Location = new Point(bar.Width - close.Width - 8, 8);
        close.Location = new Point(bar.Width - close.Width - 8, 8);
        CancelButton = close;

        Control content;
        try
        {
            if (ImageExt.Contains(ext))
                content = BuildImage(tempPath);
            else
                content = BuildText(tempPath);
        }
        catch (Exception ex)
        {
            content = new Label
            {
                Text = L.F("Nie można wyświetlić podglądu tego pliku:\n{0}\n\nUżyj „Otwórz w domyślnym programie”.", ex.Message),
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray
            };
        }

        Controls.Add(content);
        Controls.Add(bar);
        Theme.Hook(this);
    }

    private Control BuildImage(string path)
    {
        using var fs = File.OpenRead(path);
        using var tmp = Image.FromStream(fs);
        _image = new Bitmap(tmp);
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 24, 24), AutoScroll = false };
        var pic = new PictureBox { Dock = DockStyle.Fill, Image = _image, SizeMode = PictureBoxSizeMode.Zoom };
        var info = new Label
        {
            Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Silver, BackColor = Color.FromArgb(24, 24, 24),
            Text = $"{_image.Width} × {_image.Height} px"
        };
        panel.Controls.Add(pic);
        panel.Controls.Add(info);
        return panel;
    }

    private Control BuildText(string path)
    {
        const long cap = 2 * 1024 * 1024;
        var fi = new FileInfo(path);
        byte[] bytes;
        bool truncated = fi.Length > cap;
        using (var fs = File.OpenRead(path))
        {
            bytes = new byte[(int)Math.Min(fi.Length, cap)];
            int read = 0; while (read < bytes.Length) { int n = fs.Read(bytes, read, bytes.Length - read); if (n == 0) break; read += n; }
            if (read < bytes.Length) Array.Resize(ref bytes, read);
        }
        var text = Decode(bytes);
        if (truncated) text += "\r\n\r\n… " + L.T("(podgląd skrócony – plik jest duży)");

        return new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false,
            ScrollBars = ScrollBars.Both, Font = new Font("Consolas", 10f), Text = text,
            BorderStyle = BorderStyle.None
        };
    }

    /// <summary>Rozpoznaje kodowanie: BOM, inaczej UTF-8, a przy błędzie środkowoeuropejskie (CP1250).</summary>
    private static string Decode(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        try { return new UTF8Encoding(false, true).GetString(b); }
        catch
        {
            try { return Encoding.GetEncoding(1250).GetString(b); }
            catch { return Encoding.Latin1.GetString(b); }
        }
    }

    private void SaveAs(string tempPath, string displayName)
    {
        using var d = new SaveFileDialog { FileName = Path.GetFileName(displayName), Title = L.T("Zapisz jako…") };
        var ext = Path.GetExtension(displayName);
        if (ext.Length > 0) d.Filter = L.F("Plik {0}", ext.TrimStart('.').ToUpperInvariant()) + "|*" + ext + "|" + L.T("Wszystkie pliki") + "|*.*";
        if (d.ShowDialog(this) == DialogResult.OK)
            try { File.Copy(tempPath, d.FileName, true); }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _image?.Dispose();
        base.Dispose(disposing);
    }
}
