using Foundation;
using Paker.Core;
using UIKit;

namespace Paker.iOS;

public static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

[Register("AppDelegate")]
public class AppDelegate : UIApplicationDelegate
{
    public override UIWindow? Window { get; set; }
    private HomeViewController? _home;
    private NSUrl? _pending;

    public static string? SavedLanguage
    {
        get => NSUserDefaults.StandardUserDefaults.StringForKey("lang");
        set { NSUserDefaults.StandardUserDefaults.SetString(value ?? "auto", "lang"); }
    }

    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        L.Init(SavedLanguage ?? "auto");
        _home = new HomeViewController();
        var nav = new UINavigationController(_home);
        nav.NavigationBar.TintColor = Ui.Orange;
        Window = new UIWindow(UIScreen.MainScreen.Bounds) { RootViewController = nav, TintColor = Ui.Orange };
        Window.MakeKeyAndVisible();
        if (_pending != null) { var u = _pending; _pending = null; _ = _home.OpenIncoming(u); }
        return true;
    }

    /// <summary>Plik otwarty w Pakerze z innej aplikacji (Pliki, Poczta, Safari, „Udostępnij”).</summary>
    public override bool OpenUrl(UIApplication app, NSUrl url, NSDictionary options)
    {
        if (_home == null) { _pending = url; return true; }
        _ = _home.OpenIncoming(url);
        return true;
    }

    /// <summary>Ponowne zbudowanie interfejsu po zmianie języka.</summary>
    public void Reload()
    {
        _home = new HomeViewController();
        var nav = new UINavigationController(_home);
        nav.NavigationBar.TintColor = Ui.Orange;
        if (Window != null) Window.RootViewController = nav;
    }
}
