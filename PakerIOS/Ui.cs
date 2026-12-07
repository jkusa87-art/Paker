using Foundation;
using Paker.Core;
using QuickLook;
using UIKit;
using UniformTypeIdentifiers;

namespace Paker.iOS;

/// <summary>Wspólne elementy interfejsu: okna z pytaniami (async/await), wybór plików, podgląd, udostępnianie.</summary>
internal static class Ui
{
    public static readonly UIColor Orange = UIColor.FromRGB(0xE8, 0x71, 0x1C);

    public static string Size(long bytes)
    {
        if (bytes < 0) return "";
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{v:0.#} {u[i]}";
    }

    /// <summary>Dokumenty aplikacji – widoczne w aplikacji Pliki jako „Na moim iPhonie → Paker”.</summary>
    public static string Documents =>
        NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.DocumentDirectory, NSSearchPathDomain.User)[0].Path!;

    /// <summary>Nowy pusty folder tymczasowy.</summary>
    public static string TempDir(string kind)
    {
        var d = Path.Combine(Path.GetTempPath(), "paker-" + kind, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        return d;
    }

    public static void TryDelete(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try { if (Directory.Exists(path)) Directory.Delete(path, true); else if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public static string Unique(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    // ───────── okna z pytaniami ─────────

    private static void Anchor(UIAlertController a, UIViewController vc, UIView? anchor)
    {
        // iPad: arkusz akcji musi mieć punkt zaczepienia
        if (a.PopoverPresentationController is { } pop)
        {
            pop.SourceView = anchor ?? vc.View;
            pop.SourceRect = anchor?.Bounds ?? new CoreGraphics.CGRect(vc.View!.Bounds.GetMidX(), vc.View.Bounds.GetMidY(), 1, 1);
            if (anchor == null) pop.PermittedArrowDirections = 0;
        }
    }

    public static Task Alert(UIViewController vc, string title, string? message)
    {
        var tcs = new TaskCompletionSource();
        var a = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
        a.AddAction(UIAlertAction.Create("OK", UIAlertActionStyle.Default, _ => tcs.TrySetResult()));
        vc.PresentViewController(a, true, null);
        return tcs.Task;
    }

    public static Task<bool> Confirm(UIViewController vc, string title, string? message, string? yes = null, string? no = null)
    {
        var tcs = new TaskCompletionSource<bool>();
        var a = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
        a.AddAction(UIAlertAction.Create(no ?? L.T("Anuluj"), UIAlertActionStyle.Cancel, _ => tcs.TrySetResult(false)));
        a.AddAction(UIAlertAction.Create(yes ?? L.T("Tak"), UIAlertActionStyle.Default, _ => tcs.TrySetResult(true)));
        vc.PresentViewController(a, true, null);
        return tcs.Task;
    }

    /// <summary>Lista opcji (arkusz akcji). Zwraca indeks albo -1.</summary>
    public static Task<int> Choose(UIViewController vc, string? title, string? message, string[] options, UIView? anchor = null)
    {
        var tcs = new TaskCompletionSource<int>();
        var a = UIAlertController.Create(title, message, UIAlertControllerStyle.ActionSheet);
        for (int i = 0; i < options.Length; i++)
        {
            int k = i;
            a.AddAction(UIAlertAction.Create(options[i], UIAlertActionStyle.Default, _ => tcs.TrySetResult(k)));
        }
        a.AddAction(UIAlertAction.Create(L.T("Anuluj"), UIAlertActionStyle.Cancel, _ => tcs.TrySetResult(-1)));
        Anchor(a, vc, anchor);
        vc.PresentViewController(a, true, null);
        return tcs.Task;
    }

    /// <summary>Pole tekstowe. null = anulowano.</summary>
    public static Task<string?> Prompt(UIViewController vc, string title, string? message, string initial = "", string placeholder = "",
        UIKeyboardType keyboard = UIKeyboardType.Default, bool secure = false, string? ok = null)
    {
        var tcs = new TaskCompletionSource<string?>();
        var a = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
        a.AddTextField(tf =>
        {
            tf.Text = initial;
            tf.Placeholder = placeholder;
            tf.KeyboardType = keyboard;
            tf.SecureTextEntry = secure;
            tf.ClearButtonMode = UITextFieldViewMode.WhileEditing;
        });
        a.AddAction(UIAlertAction.Create(L.T("Anuluj"), UIAlertActionStyle.Cancel, _ => tcs.TrySetResult(null)));
        a.AddAction(UIAlertAction.Create(ok ?? "OK", UIAlertActionStyle.Default, _ => tcs.TrySetResult(a.TextFields?[0].Text ?? "")));
        vc.PresentViewController(a, true, null);
        return tcs.Task;
    }

    // ───────── pliki ─────────

    /// <summary>Wybór plików (kopie w folderze tymczasowym aplikacji). Pusta lista = anulowano.</summary>
    public static Task<List<string>> PickFiles(UIViewController vc, bool multiple)
    {
        var tcs = new TaskCompletionSource<List<string>>();
        var picker = new UIDocumentPickerViewController(new[] { UTTypes.Item }, true) { AllowsMultipleSelection = multiple };
        picker.Delegate = new PickerDelegate(urls => tcs.TrySetResult(urls.Select(u => u.Path).OfType<string>().ToList()));
        vc.PresentViewController(picker, true, null);
        return tcs.Task;
    }

    private sealed class PickerDelegate(Action<NSUrl[]> done) : UIDocumentPickerDelegate
    {
        public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls) => done(urls);
        public override void WasCancelled(UIDocumentPickerViewController controller) => done(Array.Empty<NSUrl>());
    }

    /// <summary>Kopiuje plik przekazany z innej aplikacji (może wymagać dostępu „security-scoped”) do folderu tymczasowego.</summary>
    public static string CopyIncoming(NSUrl url, string dir)
    {
        bool scoped = url.StartAccessingSecurityScopedResource();
        try
        {
            var name = LanProtocol.SafeFileName(url.LastPathComponent ?? "plik");
            var target = Unique(Path.Combine(dir, name));
            File.Copy(url.Path!, target);
            return target;
        }
        finally { if (scoped) url.StopAccessingSecurityScopedResource(); }
    }

    /// <summary>Systemowe „Udostępnij” (AirDrop, Poczta, „Zachowaj w Plikach”, inne aplikacje).</summary>
    public static void Share(UIViewController vc, string path, UIView? anchor = null)
    {
        var a = new UIActivityViewController(new NSObject[] { NSUrl.FromFilename(path) }, null);
        if (a.PopoverPresentationController is { } pop)
        {
            pop.SourceView = anchor ?? vc.View;
            pop.SourceRect = anchor?.Bounds ?? new CoreGraphics.CGRect(vc.View!.Bounds.GetMidX(), vc.View.Bounds.GetMidY(), 1, 1);
        }
        vc.PresentViewController(a, true, null);
    }

    /// <summary>Otwiera aplikację Pliki w podanym folderze (Na moim iPhonie → Paker → …).</summary>
    public static void ShowInFiles(string path)
    {
        try
        {
            var url = new NSUrl("shareddocuments://" + Uri.EscapeDataString(path).Replace("%2F", "/"));
            UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), null);
        }
        catch { }
    }

    /// <summary>Podgląd pliku (zdjęcia, PDF, dokumenty pakietu Office, wideo…) z przyciskiem udostępniania.</summary>
    public static void Preview(UIViewController vc, string path)
    {
        var q = new QLPreviewController { DataSource = new PreviewSource(path) };
        vc.PresentViewController(q, true, null);
    }

    private sealed class PreviewSource(string path) : QLPreviewControllerDataSource
    {
        public override nint PreviewItemCount(QLPreviewController controller) => 1;
        public override IQLPreviewItem GetPreviewItem(QLPreviewController controller, nint index) => new Item(path);
    }

    private sealed class Item(string path) : QLPreviewItem
    {
        public override NSUrl PreviewItemUrl => NSUrl.FromFilename(path);
        public override string PreviewItemTitle => Path.GetFileName(path);
    }

    // ───────── zadania w tle ─────────

    /// <summary>Uruchamia pracę w tle z oknem postępu. Zwraca wynik albo wyjątek (bez pokazywania błędu).</summary>
    public static async Task<(bool ok, T? result, Exception? error)> RunCore<T>(UIViewController vc, string title, Func<BusyViewController, CancellationToken, T> work)
    {
        var busy = new BusyViewController(title);
        await vc.PresentViewControllerAsync(busy, true);
        try
        {
            var r = await Task.Run(() => work(busy, busy.Cts.Token));
            return (true, r, null);
        }
        catch (OperationCanceledException) { return (false, default, null); }
        catch (Exception e) { return (false, default, e); }
        finally { await busy.DismissViewControllerAsync(true); }
    }

    /// <summary>Jak <see cref="RunCore{T}"/>, ale błąd od razu pokazuje.</summary>
    public static async Task<(bool ok, T? result)> Run<T>(UIViewController vc, string title, Func<BusyViewController, CancellationToken, T> work)
    {
        var (ok, r, e) = await RunCore(vc, title, work);
        if (e != null) await Alert(vc, L.T("Błąd"), e.Message);
        return (ok, r);
    }
}

/// <summary>Okno postępu (pasek + opis + Anuluj) wyświetlane nad bieżącym ekranem.</summary>
internal sealed class BusyViewController : UIViewController
{
    private readonly string _title;
    private readonly UIProgressView _bar = new(UIProgressViewStyle.Default);
    private readonly UILabel _text = new();
    private readonly UIActivityIndicatorView _spin = new(UIActivityIndicatorViewStyle.Medium);
    private long _last;
    public CancellationTokenSource Cts { get; } = new();

    public BusyViewController(string title)
    {
        _title = title;
        ModalPresentationStyle = UIModalPresentationStyle.OverFullScreen;
        ModalTransitionStyle = UIModalTransitionStyle.CrossDissolve;
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View!.BackgroundColor = UIColor.Black.ColorWithAlpha(0.35f);
        var card = new UIView { BackgroundColor = UIColor.SecondarySystemBackground, TranslatesAutoresizingMaskIntoConstraints = false };
        card.Layer.CornerRadius = 14;
        var title = new UILabel { Text = _title, Font = UIFont.BoldSystemFontOfSize(17), TextAlignment = UITextAlignment.Center };
        _text.Font = UIFont.SystemFontOfSize(13);
        _text.TextColor = UIColor.SecondaryLabel;
        _text.TextAlignment = UITextAlignment.Center;
        _text.LineBreakMode = UILineBreakMode.MiddleTruncation;
        _bar.ProgressTintColor = Ui.Orange;
        _bar.Hidden = true;
        _spin.StartAnimating();
        var cancel = UIButton.FromType(UIButtonType.System);
        cancel.SetTitle(L.T("Anuluj"), UIControlState.Normal);
        cancel.TouchUpInside += (_, _) => Cts.Cancel();
        var stack = new UIStackView(new UIView[] { title, _spin, _bar, _text, cancel })
        {
            Axis = UILayoutConstraintAxis.Vertical, Spacing = 12, TranslatesAutoresizingMaskIntoConstraints = false,
        };
        card.AddSubview(stack);
        View.AddSubview(card);
        NSLayoutConstraint.ActivateConstraints(new[]
        {
            card.CenterXAnchor.ConstraintEqualTo(View.CenterXAnchor),
            card.CenterYAnchor.ConstraintEqualTo(View.CenterYAnchor),
            card.WidthAnchor.ConstraintEqualTo(290),
            stack.TopAnchor.ConstraintEqualTo(card.TopAnchor, 20),
            stack.BottomAnchor.ConstraintEqualTo(card.BottomAnchor, -12),
            stack.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, 20),
            stack.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor, -20),
        });
    }

    /// <summary>Postęp 0–100 (albo -1 = nieokreślony) i opis. Można wołać z dowolnego wątku.</summary>
    public void Set(int percent, string text)
    {
        var now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _last) < 100 && percent < 100) return;
        Interlocked.Exchange(ref _last, now);
        BeginInvokeOnMainThread(() =>
        {
            if (percent >= 0)
            {
                _spin.Hidden = true;
                _bar.Hidden = false;
                _bar.SetProgress(Math.Clamp(percent, 0, 100) / 100f, false);
            }
            _text.Text = text;
        });
    }

    public IProgress<ProgressInfo> Progress => new Reporter(this);

    private sealed class Reporter(BusyViewController b) : IProgress<ProgressInfo>
    {
        public void Report(ProgressInfo v) => b.Set(v.Percent, $"{v.CurrentFile}  •  {v.FilesDone}/{v.FilesTotal}");
    }
}
