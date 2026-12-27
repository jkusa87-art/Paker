using System.Reflection;
using Foundation;
using Paker.Core;
using UIKit;

namespace Paker.iOS;

/// <summary>Ekran startowy: otwieranie archiwów, pakowanie, przesyłanie plików z/do komputera.</summary>
public class HomeViewController : UIViewController
{
    public static string Repo =>
        typeof(HomeViewController).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateRepo")?.Value is { Length: > 0 } r
            ? r : "jkusa87-art/Paker";

    public static string Version => NSBundle.MainBundle.ObjectForInfoDictionary("CFBundleShortVersionString")?.ToString() ?? "";

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        Title = "Paker";
        View!.BackgroundColor = UIColor.SystemBackground;
        NavigationItem.BackButtonTitle = "";

        var logo = new UIImageView(UIImage.FromBundle("mascot.png")) { ContentMode = UIViewContentMode.ScaleAspectFit };
        logo.HeightAnchor.ConstraintEqualTo(150).Active = true;
        var title = new UILabel { Text = "Paker", Font = UIFont.BoldSystemFontOfSize(34), TextColor = Ui.Orange, TextAlignment = UITextAlignment.Center };
        var sub = new UILabel
        {
            Text = L.T("Rozpakowuje ZIP, RAR, 7z, TAR i inne.\nPakuje do ZIP (także z hasłem) i 7z."),
            Font = UIFont.SystemFontOfSize(15), TextColor = UIColor.SecondaryLabel, TextAlignment = UITextAlignment.Center, Lines = 0,
        };

        UIButton Btn(string text, bool primary, Func<UIButton, Task> action)
        {
            var c = primary ? UIButtonConfiguration.FilledButtonConfiguration : UIButtonConfiguration.GrayButtonConfiguration;
            c.Title = text;
            c.CornerStyle = UIButtonConfigurationCornerStyle.Large;
            c.ContentInsets = new NSDirectionalEdgeInsets(14, 16, 14, 16);
            if (primary) c.BaseBackgroundColor = Ui.Orange; else c.BaseForegroundColor = UIColor.Label;
            var b = UIButton.GetButton(c, null);
            b.TouchUpInside += async (_, _) => await action(b);
            return b;
        }

        var bOpen = Btn(L.T("📂  Otwórz archiwum"), true, async _ => await OpenArchivePicker());
        var bPack = Btn(L.T("🗜️  Spakuj pliki"), false, async _ =>
        {
            var files = await Ui.PickFiles(this, true);
            if (files.Count > 0) await Packing.Pack(this, files);
        });
        var bReceive = Btn(L.T("📥  Odbierz z innego urządzenia"), false, async _ => await Transfer.Receive(this));
        var bSend = Btn(L.T("📤  Wyślij na inne urządzenie"), false, async _ =>
        {
            var files = await Ui.PickFiles(this, true);
            if (files.Count > 0) await Transfer.Send(this, files);
        });
        var bFiles = Btn(L.T("📁  Pokaż pliki Pakera"), false, _ => { Ui.ShowInFiles(Ui.Documents); return Task.CompletedTask; });
        var hint = new UILabel
        {
            Text = L.T("Wskazówka: archiwum otworzysz też prosto z aplikacji Pliki, Poczty albo Safari („Udostępnij” → Paker). Wypakowane i odebrane pliki znajdziesz w Plikach: Na moim iPhonie → Paker."),
            Font = UIFont.SystemFontOfSize(13), TextColor = UIColor.SecondaryLabel, TextAlignment = UITextAlignment.Center, Lines = 0,
        };

        var stack = new UIStackView(new UIView[] { logo, title, sub, bOpen, bPack, bReceive, bSend, bFiles, hint })
        {
            Axis = UILayoutConstraintAxis.Vertical, Spacing = 12, TranslatesAutoresizingMaskIntoConstraints = false,
        };
        stack.SetCustomSpacing(4, title);
        stack.SetCustomSpacing(20, sub);
        stack.SetCustomSpacing(22, bFiles);
        var scroll = new UIScrollView { TranslatesAutoresizingMaskIntoConstraints = false, AlwaysBounceVertical = true };
        scroll.AddSubview(stack);
        View.AddSubview(scroll);
        var g = View.SafeAreaLayoutGuide;
        // szerokość: cały ekran telefonu minus marginesy, ale na iPadzie najwyżej 520 pt
        var fill = stack.WidthAnchor.ConstraintEqualTo(scroll.FrameLayoutGuide.WidthAnchor, 1, -56);
        fill.Priority = 750;
        NSLayoutConstraint.ActivateConstraints(new[]
        {
            scroll.TopAnchor.ConstraintEqualTo(g.TopAnchor),
            scroll.BottomAnchor.ConstraintEqualTo(g.BottomAnchor),
            scroll.LeadingAnchor.ConstraintEqualTo(g.LeadingAnchor),
            scroll.TrailingAnchor.ConstraintEqualTo(g.TrailingAnchor),
            stack.TopAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.TopAnchor, 16),
            stack.BottomAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.BottomAnchor, -24),
            stack.CenterXAnchor.ConstraintEqualTo(scroll.CenterXAnchor),
            stack.WidthAnchor.ConstraintLessThanOrEqualTo(scroll.FrameLayoutGuide.WidthAnchor, 1, -56),
            stack.WidthAnchor.ConstraintLessThanOrEqualTo(520),
            fill,
        });

        NavigationItem.RightBarButtonItem = new UIBarButtonItem(UIImage.GetSystemImage("ellipsis.circle"), BuildMenu());
    }

    private UIMenu BuildMenu()
    {
        var how = UIAction.Create(L.T("Jak to działa"), UIImage.GetSystemImage("play.circle"), null,
            _ => UIApplication.SharedApplication.OpenUrl(new NSUrl($"https://pakersoft.com/pomoc/?app=paker&lang={L.Language}"), new UIApplicationOpenUrlOptions(), null));
        var help = UIAction.Create(L.T("Jak przesyłać pliki między urządzeniami"), UIImage.GetSystemImage("questionmark.circle"), null,
            _ => UIApplication.SharedApplication.OpenUrl(new NSUrl(LanProtocol.HelpUrl(Repo)), new UIApplicationOpenUrlOptions(), null));
        var lang = UIAction.Create("🌐 " + (L.Language == "en" ? "Language" : L.T("Język") + " / Language"), null, null, async _ => await ChooseLanguage());
        var site = UIAction.Create(L.T("Strona programu"), UIImage.GetSystemImage("link"), null,
            _ => UIApplication.SharedApplication.OpenUrl(new NSUrl("https://pakersoft.com/"), new UIApplicationOpenUrlOptions(), null));
        var about = UIAction.Create(L.T("O programie"), UIImage.GetSystemImage("info.circle"), null, async _ =>
            await Ui.Alert(this, L.T("O programie"),
                L.F("Paker {0}\nDarmowy archiwizator – licencja GPL v3.\nhttps://github.com/{1}\n\n", Version, Repo) +
                L.T("Rozpakowuje: ZIP, RAR (także RAR5 i z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST.\n") +
                L.T("Pakuje: ZIP (z hasłem AES-256), 7z, TAR.GZ.\n\nKorzysta z biblioteki SharpCompress (MIT).")));
        return UIMenu.Create(new UIMenuElement[] { how, help, lang, site, about });
    }

    private async Task ChooseLanguage()
    {
        var names = new[] { L.T("Język systemu") }.Concat(L.Languages.Select(l => l.Name)).ToArray();
        var c = await Ui.Choose(this, L.Language == "en" ? "Language" : L.T("Język") + " / Language", null, names);
        if (c < 0) return;
        var code = c == 0 ? "auto" : L.Languages[c - 1].Code;
        AppDelegate.SavedLanguage = code;
        L.Init(code);
        (UIApplication.SharedApplication.Delegate as AppDelegate)?.Reload();
    }

    private async Task OpenArchivePicker()
    {
        var files = await Ui.PickFiles(this, false);
        if (files.Count == 1) await OpenArchive(files[0]);
    }

    public async Task OpenArchive(string path)
    {
        var vc = await ArchiveViewController.Open(this, path, Path.GetFileName(path));
        if (vc != null) NavigationController?.PushViewController(vc, true);
    }

    /// <summary>Plik przekazany z innej aplikacji: archiwum – otwieramy, inny plik – pytamy, co zrobić.</summary>
    public async Task OpenIncoming(NSUrl url)
    {
        NavigationController?.PopToRootViewController(false);
        string path;
        try { path = Ui.CopyIncoming(url, Ui.TempDir("in")); }
        catch (Exception e) { await Ui.Alert(this, L.T("Błąd"), e.Message); return; }
        if (ArchiveService.LooksLikeArchive(path)) { await OpenArchive(path); return; }
        var c = await Ui.Choose(this, Path.GetFileName(path), null, new[] { L.T("🗜️  Spakuj"), L.T("💻  Wyślij na inne urządzenie") });
        if (c == 0) await Packing.Pack(this, new List<string> { path });
        else if (c == 1) await Transfer.Send(this, new List<string> { path });
    }
}
