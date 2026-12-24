using Android.App;
using Android.OS;
using Android.Views;
using Android.Window;

namespace Paker.Droid;

/// <summary>
/// Android 15+ (targetSdk 35/36): ekran „od krawędzi do krawędzi” jest obowiązkowy, a przycisk Wstecz
/// nie wywołuje już OnBackPressed. Ta klasa odsuwa zawartość od pasków systemowych i klawiatury
/// oraz podpina obsługę Wstecz przez OnBackInvokedCallback (Android 13+). Na starszych systemach nic nie zmienia.
/// </summary>
internal static class SystemUi
{
    /// <summary>Dodaje odstępy od paska stanu, paska nawigacji, wycięcia ekranu i klawiatury.</summary>
    public static void ApplyInsets(Activity activity, View content)
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.VanillaIceCream) return;
        content.SetOnApplyWindowInsetsListener(new InsetsListener(activity));
        content.RequestApplyInsets();
    }

    /// <summary>Obsługa Wstecz. handler zwraca true, gdy sam obsłużył cofnięcie; false – aplikacja idzie w tło.</summary>
    public static void HandleBack(Activity activity, Func<bool> handler)
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu) return; // starsze: działa OnBackPressed
        activity.OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(
            IOnBackInvokedDispatcher.PriorityDefault, new BackCallback(activity, handler));
    }

    private sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        private readonly Activity _a;
        public InsetsListener(Activity a) => _a = a;

        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            var ime = insets.GetInsets(WindowInsets.Type.Ime());
            // Pasek tytułu (ActionBar) na Androidzie 15+ leży NA zawartości (zawartość zaczyna się u samej góry okna),
            // więc odsuwamy ją o faktyczną wysokość paska (tak, żeby logo nie chowało się pod nim).
            int top = bars.Top;
            if (_a.ActionBar?.IsShowing == true)
            {
                var tv = new Android.Util.TypedValue();
                if (_a.Theme!.ResolveAttribute(Android.Resource.Attribute.ActionBarSize, tv, true))
                    top += Android.Util.TypedValue.ComplexToDimensionPixelSize(tv.Data, _a.Resources!.DisplayMetrics!);
            }
            v.SetPadding(bars.Left, top, bars.Right, Math.Max(bars.Bottom, ime.Bottom));
            if (v is ViewGroup g) g.SetClipToPadding(false);
            PakerAds.Edge(v.FindViewWithTag("paker-ads"), bars.Left, bars.Right);
            PakerAds.Edge(v.FindViewWithTag("paker-top"), bars.Left, bars.Right, bars.Top);
            // po ułożeniu ekranu dopasuj do prawdziwego dolnego brzegu paska (np. gdy pasek jest wyższy/niższy)
            v.Post(() => FitBelowBar(v));
            return WindowInsets.Consumed!;
        }

        private void FitBelowBar(View v)
        {
            if (_a.ActionBar?.IsShowing != true) return;
            var id = _a.Resources!.GetIdentifier("action_bar_container", "id", "android");
            var bar = id != 0 ? _a.Window!.DecorView.FindViewById(id) : null;
            if (bar == null || bar.Height <= 0) return;
            var barLoc = new int[2]; bar.GetLocationInWindow(barLoc);
            var vLoc = new int[2]; v.GetLocationInWindow(vLoc);
            int need = Math.Max(0, barLoc[1] + bar.Height - vLoc[1]);
            if (need != v.PaddingTop) v.SetPadding(v.PaddingLeft, need, v.PaddingRight, v.PaddingBottom);
        }
    }

    private sealed class BackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly Activity _a;
        private readonly Func<bool> _handler;
        public BackCallback(Activity a, Func<bool> handler) { _a = a; _handler = handler; }

        public void OnBackInvoked()
        {
            if (!_handler()) _a.MoveTaskToBack(true);
        }
    }
}
