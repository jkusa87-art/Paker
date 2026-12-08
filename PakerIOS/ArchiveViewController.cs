using Foundation;
using Paker.Core;
using UIKit;

namespace Paker.iOS;

/// <summary>Otwarte archiwum – wspólne dla wszystkich poziomów folderów.</summary>
internal sealed class ArchiveSession
{
    public required string Path;
    public required string Name;
    public required ArchiveContents Contents;
    public string? Password;
    public Dictionary<string, List<ArchiveItem>> Children = new(StringComparer.OrdinalIgnoreCase);

    public void BuildTree()
    {
        var d = new Dictionary<string, List<ArchiveItem>>(StringComparer.OrdinalIgnoreCase) { [""] = new() };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in Contents.Items)
        {
            if (!seen.Add(i.Path)) continue;
            var parent = i.Path.Contains('/') ? i.Path[..i.Path.LastIndexOf('/')] : "";
            if (!d.TryGetValue(parent, out var l)) d[parent] = l = new();
            l.Add(i);
            if (i.IsDirectory && !d.ContainsKey(i.Path)) d[i.Path] = new();
        }
        foreach (var l in d.Values)
            l.Sort((a, b) => a.IsDirectory != b.IsDirectory ? (a.IsDirectory ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        Children = d;
    }
}

/// <summary>Lista plików w archiwum (jeden folder); stuknięcie w plik – podgląd, w folder – wejście do środka.</summary>
internal sealed class ArchiveViewController : UITableViewController
{
    private readonly ArchiveSession _s;
    private readonly string _folder;
    private List<ArchiveItem> _items = new();

    private ArchiveViewController(ArchiveSession s, string folder) : base(UITableViewStyle.Plain)
    {
        _s = s;
        _folder = folder;
    }

    /// <summary>Otwiera archiwum (pyta o hasło, gdy trzeba). null = nie udało się / anulowano.</summary>
    public static async Task<ArchiveViewController?> Open(UIViewController vc, string path, string name)
    {
        string? pw = null;
        bool wrong = false;
        while (true)
        {
            var (ok, contents, error) = await Ui.RunCore(vc, L.T("Otwieranie"), (_, _) => ArchiveService.List(path, pw));
            if (error is PakerException { NeedsPassword: true })
            {
                pw = await AskPassword(vc, name, wrong);
                if (pw == null) return null;
                wrong = true;
                continue;
            }
            if (error != null) { await Ui.Alert(vc, L.T("Błąd"), error.Message); return null; }
            if (!ok || contents == null) return null;
            var s = new ArchiveSession { Path = path, Name = name, Contents = contents, Password = pw };
            s.BuildTree();
            return new ArchiveViewController(s, "");
        }
    }

    private static Task<string?> AskPassword(UIViewController vc, string name, bool wrong) =>
        Ui.Prompt(vc, wrong ? L.T("Nieprawidłowe hasło") : L.T("Archiwum z hasłem"),
            (wrong ? L.T("Hasło się nie zgadza. Spróbuj ponownie.\n\n") : "") + L.F("Podaj hasło do „{0}”:", name), "", L.T("Hasło"), secure: true);

    /// <summary>Operacja na archiwum z ponawianiem, gdy potrzebne (inne) hasło.</summary>
    private async Task<(bool ok, T? result)> RunWithPassword<T>(string title, Func<string?, BusyViewController, CancellationToken, T> work)
    {
        while (true)
        {
            var pw = _s.Password;
            var (ok, r, e) = await Ui.RunCore(this, title, (b, ct) => work(pw, b, ct));
            if (e is PakerException { NeedsPassword: true })
            {
                var np = await AskPassword(this, _s.Name, pw != null);
                if (np == null) return (false, default);
                _s.Password = np;
                continue;
            }
            if (e != null) { await Ui.Alert(this, L.T("Błąd"), e.Message); return (false, default); }
            return (ok, r);
        }
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        Title = _folder.Length == 0 ? _s.Name : _folder[(_folder.LastIndexOf('/') + 1)..];
        _items = _s.Children.TryGetValue(_folder, out var l) ? l : new List<ArchiveItem>();
        TableView.RowHeight = 58;

        var files = _s.Contents.Items.Count(i => !i.IsDirectory);
        NavigationItem.Prompt = _folder.Length == 0
            ? L.F("{0} • {1} plików • {2}", _s.Contents.FormatName, files, Ui.Size(_s.Contents.TotalSize)) + (_s.Contents.IsEncrypted ? " • 🔒" : "")
            : null;

        var actions = UIMenu.Create(new UIMenuElement[]
        {
            UIAction.Create(L.T("Wypakuj wszystko"), UIImage.GetSystemImage("square.and.arrow.down"), null, async _ => await ExtractAll()),
            UIAction.Create(L.T("Udostępnij"), UIImage.GetSystemImage("square.and.arrow.up"), null, _ => Ui.Share(this, _s.Path)),
            UIAction.Create(L.T("Wyślij na inne urządzenie"), UIImage.GetSystemImage("laptopcomputer"), null, async _ => await Transfer.ShareOnNetwork(this, _s.Path, _s.Name)),
            UIAction.Create(L.T("Testuj archiwum"), UIImage.GetSystemImage("checkmark.seal"), null, async _ => await TestArchive()),
            UIAction.Create(L.T("Informacje"), UIImage.GetSystemImage("info.circle"), null, async _ => await ShowInfo()),
        });
        NavigationItem.RightBarButtonItem = new UIBarButtonItem(UIImage.GetSystemImage("ellipsis.circle"), actions);
        var extract = new UIBarButtonItem(L.T("Wypakuj wszystko"), UIBarButtonItemStyle.Done, async (_, _) => await ExtractAll());
        SetToolbarItems(new[] { new UIBarButtonItem(UIBarButtonSystemItem.FlexibleSpace), extract, new UIBarButtonItem(UIBarButtonSystemItem.FlexibleSpace) }, false);
    }

    public override void ViewWillAppear(bool animated)
    {
        base.ViewWillAppear(animated);
        NavigationController?.SetToolbarHidden(false, animated);
    }

    public override void ViewWillDisappear(bool animated)
    {
        base.ViewWillDisappear(animated);
        if (NavigationController?.TopViewController is not ArchiveViewController) NavigationController?.SetToolbarHidden(true, animated);
    }

    public override nint RowsInSection(UITableView tableView, nint section) => _items.Count;

    public override UITableViewCell GetCell(UITableView tableView, NSIndexPath indexPath)
    {
        var cell = tableView.DequeueReusableCell("item") ?? new UITableViewCell(UITableViewCellStyle.Subtitle, "item");
        var i = _items[indexPath.Row];
        cell.TextLabel!.Text = i.Name + (i.IsEncrypted ? "  🔒" : "");
        cell.TextLabel.LineBreakMode = UILineBreakMode.MiddleTruncation;
        cell.DetailTextLabel!.Text = i.IsDirectory ? L.T("Folder") : Ui.Size(i.Size) + (i.Modified is { } m ? "  •  " + m.ToString("yyyy-MM-dd HH:mm") : "");
        cell.DetailTextLabel.TextColor = UIColor.SecondaryLabel;
        cell.ImageView!.Image = UIImage.GetSystemImage(i.IsDirectory ? "folder.fill" : ArchiveService.LooksLikeArchive(i.Name) ? "archivebox.fill" : "doc");
        cell.ImageView.TintColor = i.IsDirectory ? UIColor.SystemYellow : Ui.Orange;
        cell.Accessory = i.IsDirectory ? UITableViewCellAccessory.DisclosureIndicator : UITableViewCellAccessory.None;
        return cell;
    }

    public override async void RowSelected(UITableView tableView, NSIndexPath indexPath)
    {
        tableView.DeselectRow(indexPath, true);
        var item = _items[indexPath.Row];
        if (item.IsDirectory)
        {
            NavigationController?.PushViewController(new ArchiveViewController(_s, item.Path), true);
            return;
        }
        var file = await ExtractOne(item);
        if (file == null) return;
        if (ArchiveService.LooksLikeArchive(file) &&
            await Ui.Confirm(this, L.T("Archiwum w archiwum"), L.F("„{0}” to archiwum. Otworzyć je w Pakerze?", item.Name), L.T("Otwórz"), L.T("Nie")))
        {
            var vc = await Open(this, file, item.Name);
            if (vc != null) NavigationController?.PushViewController(vc, true);
            return;
        }
        Ui.Preview(this, file);
    }

    /// <summary>Kontekstowe menu (przytrzymanie palca): podgląd, udostępnienie, zapis w Pakerze.</summary>
    public override UIContextMenuConfiguration? GetContextMenuConfiguration(UITableView tableView, NSIndexPath indexPath, CoreGraphics.CGPoint point)
    {
        var item = _items[indexPath.Row];
        if (item.IsDirectory) return null;
        return UIContextMenuConfiguration.Create(null, null, _ => UIMenu.Create(new UIMenuElement[]
        {
            UIAction.Create(L.T("Udostępnij"), UIImage.GetSystemImage("square.and.arrow.up"), null, async _ =>
            {
                var f = await ExtractOne(item);
                if (f != null) Ui.Share(this, f, tableView.CellAt(indexPath));
            }),
            UIAction.Create(L.T("Wyślij na inne urządzenie"), UIImage.GetSystemImage("laptopcomputer"), null, async _ =>
            {
                var f = await ExtractOne(item);
                if (f != null) await Transfer.ShareOnNetwork(this, f, item.Name);
            }),
        }));
    }

    private async Task<string?> ExtractOne(ArchiveItem item)
    {
        var dir = Ui.TempDir("view");
        var arc = _s.Path;
        var (ok, _) = await RunWithPassword(L.T("Otwieranie pliku"), (pw, busy, ct) =>
            ArchiveService.Extract(arc, dir, new ExtractOptions { Password = pw, OnlyPaths = new[] { item.Path }, KeepFolders = false }, busy.Progress, ct));
        if (!ok) return null;
        var file = Path.Combine(dir, item.Name);
        if (!File.Exists(file)) file = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).FirstOrDefault() ?? file;
        return File.Exists(file) ? file : null;
    }

    private async Task ExtractAll()
    {
        var baseName = ArchiveService.ArchiveBaseName(_s.Name);
        var dest = Ui.Unique(Path.Combine(Ui.Documents, baseName));
        var arc = _s.Path;
        var (ok, count) = await RunWithPassword(L.T("Wypakowywanie"), (pw, busy, ct) =>
            ArchiveService.Extract(arc, dest, new ExtractOptions { Password = pw, OnConflict = _ => OverwriteChoice.Rename }, busy.Progress, ct));
        if (!ok) { Ui.TryDelete(dest); return; }
        var c = await Ui.Choose(this, L.F("Wypakowano plików: {0}\n\n", count).Trim(),
            L.F("Pliki: Na moim iPhonie → Paker → {0}", Path.GetFileName(dest)), new[] { L.T("📁  Pokaż w Plikach") });
        if (c == 0) Ui.ShowInFiles(dest);
    }

    private async Task TestArchive()
    {
        var arc = _s.Path;
        var (ok, res) = await RunWithPassword(L.T("Testowanie"), (pw, busy, ct) => ArchiveService.Test(arc, pw, busy.Progress, ct));
        if (!ok) return;
        await Ui.Alert(this, res.errors.Count == 0 ? L.T("Archiwum jest poprawne") : L.T("Wykryto błędy"),
            res.errors.Count == 0 ? L.F("Sprawdzono plików: {0}. Nie wykryto błędów.", res.ok) :
                L.F("Błędów: {0}, poprawnych plików: {1}\n\n", res.errors.Count, res.ok) + string.Join("\n", res.errors.Take(10)));
    }

    private async Task ShowInfo()
    {
        var a = _s.Contents;
        await Ui.Alert(this, _s.Name,
            L.F("Format: {0}\nPlików: {1}, folderów: {2}\n", a.FormatName, a.Items.Count(i => !i.IsDirectory), a.Items.Count(i => i.IsDirectory)) +
            L.F("Po rozpakowaniu: {0}\n", Ui.Size(a.TotalSize)) + (a.TotalPacked > 0 ? L.F("Spakowane: {0}\n", Ui.Size(a.TotalPacked)) : "") +
            L.F("Szyfrowanie: {0}\nArchiwum ciągłe: {1}", a.IsEncrypted ? L.T("tak") : L.T("nie"), a.IsSolid ? L.T("tak") : L.T("nie")));
    }
}
