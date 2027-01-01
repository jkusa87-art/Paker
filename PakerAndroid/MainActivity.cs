using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using Paker.Core;
using AUri = Android.Net.Uri;

namespace Paker.Droid;

[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { Intent.CategoryLeanbackLauncher })] // kafelek na Android TV
[Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
    Theme = "@style/PakerTheme",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
                           ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode)]
// Otwieranie archiwów z menedżera plików, przeglądarki, poczty, komunikatorów
[IntentFilter(new[] { Intent.ActionView }, Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataMimeTypes = new[]
    {
        "application/zip", "application/x-zip-compressed", "application/x-rar-compressed", "application/vnd.rar", "application/x-rar",
        "application/x-7z-compressed", "application/x-tar", "application/gzip", "application/x-gzip", "application/x-compressed-tar",
        "application/x-bzip2", "application/x-xz", "application/zstd", "application/x-lzip", "application/java-archive",
        "application/vnd.comicbook+zip", "application/vnd.comicbook-rar", "application/octet-stream",
    })]
// Only the dedicated local-transfer URI, no broad web/HTTP filter.
[IntentFilter(new[] { Intent.ActionView }, Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = LanQr.LinkScheme, DataHost = LanQr.LinkHost, DataPathPrefix = "/v1/")]
// „Udostępnij” → Spakuj w Pakerze
[IntentFilter(new[] { Intent.ActionSend, Intent.ActionSendMultiple }, Categories = new[] { Intent.CategoryDefault },
    DataMimeType = "*/*", Label = "@string/pack_with_paker")]
public partial class MainActivity : Activity
{
    private static readonly Color Orange = Color.ParseColor("#F97316");
    // wspólna paleta Paker (STANDARD.md strony PakerSoft.com)
    private Color Ink => Color.ParseColor(Dark ? "#F3F6FB" : "#101828");
    private Color Muted => Color.ParseColor(Dark ? "#B3BFD3" : "#4B5870");
    private Color Card => Color.ParseColor(Dark ? "#141B2A" : "#FFFFFF");
    private Color AccentText => Color.ParseColor(Dark ? "#FDBA74" : "#9A3412");

    // stan archiwum
    private ArchiveContents? _arc;
    private string? _arcPath;
    private string _arcName = "";
    private string? _pw;
    private string _folder = "";
    private Dictionary<string, List<ArchiveItem>> _children = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);

    // widoki
    private View _home = null!;
    private LinearLayout _browser = null!;
    private TextView _path = null!;
    private ListView _list = null!;
    private LinearLayout _noteBox = null!;
    private TextView _noteText = null!;
    private bool _noteOpen;
    private Button _extractAll = null!, _extractSel = null!;
    private ItemsAdapter _adapter = null!;

    private readonly Dictionary<int, TaskCompletionSource<Intent?>> _pending = new();
    private readonly HashSet<int> _allowEmptyResults = new();
    private int _nextRequest = 100;

    private string CacheRoot => CacheDir!.AbsolutePath;

    /// <summary>Motyw: "auto" (jak w systemie), "light", "dark".</summary>
    private string ThemePref => GetSharedPreferences("paker", FileCreationMode.Private)!.GetString("theme", "auto") ?? "auto";
    internal bool IsDarkTheme => Dark;
    private bool Dark => PakerSettings.IsDark(this);
    private bool _drawnDark; // motyw, w którym zbudowano ekran

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        _drawnDark = Dark;
        SetTheme(_drawnDark ? Resource.Style.PakerThemeDark : Resource.Style.PakerTheme);
        base.OnCreate(savedInstanceState);
        PakerSettings.PaintWindow(this, _drawnDark);
        L.Init(GetSharedPreferences("paker", FileCreationMode.Private)!.GetString("lang", "auto"));
        BuildUi();
        ShowHome();
        if (savedInstanceState == null) _ = HandleIntent(Intent);
        SystemUi.HandleBack(this, GoBack);
#if !PLAY_STORE
        AndroidUpdater.CheckInBackground(this);
#endif
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        _ = HandleIntent(intent);
    }

    // ───────────────────────── interfejs ─────────────────────────

    private int Dp(float v) => Dialogs.Dp(this, v);

    private Button BigButton(string text, bool primary)
    {
        var b = new Button(this) { Text = text };
        b.SetAllCaps(false);
        b.TextSize = 17;
        b.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));
        if (primary)
        {
            b.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Orange);
            b.SetTextColor(Color.ParseColor("#101828"));
        }
        var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(10) };
        b.LayoutParameters = lp;
        return b;
    }

    private Action? _arrangeHome;

    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        // system przełączył jasny/ciemny; otwartego archiwum nie zamykamy, zmieni się po powrocie na ekran startowy
        if (Dark != _drawnDark && _home.Visibility == ViewStates.Visible) { Recreate(); return; }
        _arrangeHome?.Invoke();
    }

    private void BuildUi()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(29)) Window!.NavigationBarContrastEnforced = false; // belka jednym kolorem do samej krawędzi
        var root = new FrameLayout(this);
        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };

        // ── standardowa belka: logo, nazwa, opis, ustawienia ──
        var topBar = new LinearLayout(this) { Orientation = Orientation.Horizontal, Tag = "paker-top", Visibility = ViewStates.Gone };
        topBar.SetGravity(GravityFlags.CenterVertical);
        topBar.SetBackgroundColor(Card);
        topBar.SetPadding(Dp(12), Dp(2), Dp(12), Dp(2));
        var topLogo = new ImageView(this);
        topLogo.SetImageResource(Resource.Drawable.mascot);
        topBar.AddView(topLogo, new LinearLayout.LayoutParams(Dp(32), Dp(32)) { RightMargin = Dp(10) });
        var topText = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var topName = new TextView(this) { Text = "Paker by Paker", TextSize = 16 };
        topName.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        // „by Paker” mniejszą czcionką obok nazwy (wzór: Czytnik PDF by Paker)
        var named = new Android.Text.SpannableString("Paker by Paker");
        named.SetSpan(new Android.Text.Style.RelativeSizeSpan(0.76f), 5, 14, Android.Text.SpanTypes.ExclusiveExclusive);
        named.SetSpan(new Android.Text.Style.ForegroundColorSpan(Muted), 5, 14, Android.Text.SpanTypes.ExclusiveExclusive);
        topName.TextFormatted = named;
        var topSub = new TextView(this) { Text = L.T("Rozpakowuje ZIP, RAR, 7z, TAR i inne.\nPakuje do ZIP (także z hasłem) i 7z.").Split('\n')[0], TextSize = 12 };
        foreach (var t in new[] { topName, topSub }) { t.SetTextColor(t == topSub ? Muted : Ink); t.SetSingleLine(true); t.SetIncludeFontPadding(false); topText.AddView(t); }
        topBar.AddView(topText, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        var topGear = new ImageButton(this) { ContentDescription = L.T("Ustawienia") };
        topGear.SetImageBitmap(PakerIcons.Gear(96, Ink));
        var gearRing = new Android.Graphics.Drawables.GradientDrawable();
        gearRing.SetShape(Android.Graphics.Drawables.ShapeType.Oval);
        gearRing.SetStroke(Dp(2), Color.Argb(115, 127, 127, 127));
        topGear.Background = gearRing;
        topGear.SetScaleType(ImageView.ScaleType.FitCenter);
        topGear.SetPadding(Dp(8), Dp(8), Dp(8), Dp(8));
        topGear.Click += (_, _) => ShowSettings();
        topBar.AddView(topGear, new LinearLayout.LayoutParams(Dp(36), Dp(36)));

        // ── ekran startowy ──
        var homeBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
        homeBox.SetGravity(GravityFlags.CenterHorizontal);
        homeBox.SetPadding(Dp(28), Dp(24), Dp(28), Dp(24));
        var logo = new ImageView(this);
        logo.SetImageResource(Resource.Drawable.mascot);
        logo.LayoutParameters = new LinearLayout.LayoutParams(Dp(170), Dp(170)) { Gravity = GravityFlags.CenterHorizontal };
        var title = new TextView(this) { Text = "Paker", TextSize = 34, Gravity = GravityFlags.Center };
        title.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        title.SetTextColor(Ink);
        var sub = new TextView(this)
        {
            Text = L.T("Rozpakowuje ZIP, RAR, 7z, TAR i inne.\nPakuje do ZIP (także z hasłem) i 7z."),
            TextSize = 15, Gravity = GravityFlags.Center,
        };
        sub.SetTextColor(Muted);
        sub.SetPadding(0, Dp(4), 0, Dp(16));
        var bOpen = BigButton(L.T("📂  Otwórz archiwum"), true);
        var bPackFiles = BigButton(L.T("🗜️  Spakuj pliki"), false);
        var bPackFolder = BigButton(L.T("📁  Spakuj folder"), false);
        var bReceive = BigButton(L.T("📥  Odbierz z innego urządzenia"), false);
        var bSend = BigButton(L.T("📤  Wyślij na inne urządzenie"), false);
        bOpen.Click += async (_, _) => await PickArchive();
        bPackFiles.Click += async (_, _) => await PickFilesToPack();
        bPackFolder.Click += async (_, _) => await PickFolderToPack();
        bReceive.Click += async (_, _) => await ReceiveFromComputer();
        bSend.Click += async (_, _) => await PickFilesToSend();
        var hint = new TextView(this)
        {
            Text = L.T("Wskazówka: archiwum możesz też otworzyć prosto z menedżera plików albo z załącznika, ") +
                   L.T("a pliki spakować przez „Udostępnij” → Paker."),
            TextSize = 13, Gravity = GravityFlags.Center,
        };
        hint.SetTextColor(Muted);
        hint.SetPadding(0, Dp(22), 0, 0);
        // telefon trzymany bokiem: logo po lewej, przyciski po prawej, żeby nic nie było ucięte
        var homeHead = new LinearLayout(this) { Orientation = Orientation.Vertical };
        homeHead.SetGravity(GravityFlags.Center);
        var homeButtons = new LinearLayout(this) { Orientation = Orientation.Vertical };
        foreach (var v in new View[] { logo, title, sub }) homeHead.AddView(v);
        foreach (var v in new View[] { bOpen, bPackFiles, bPackFolder, bReceive, bSend, hint }) homeButtons.AddView(v);
        homeBox.AddView(homeHead);
        homeBox.AddView(homeButtons);
        _arrangeHome = () =>
        {
            bool side = PakerAds.Sideways(this), slim = PakerAds.Slim(this); // telewizor: też obok siebie, ale jest miejsce na większe przyciski i logo
            bool thin = _home.Visibility == ViewStates.Visible; // standardowa belka Paker zamiast paska tytułu
            topBar.SetMinimumHeight(Dp(slim ? 44 : 52));
            topBar.Visibility = thin ? ViewStates.Visible : ViewStates.Gone;
            if (thin) ActionBar?.Hide(); else ActionBar?.Show();
            page.RequestApplyInsets();
            if ((hint.Parent == homeHead) != side)
            {
                (hint.Parent as ViewGroup)?.RemoveView(hint);
                (side ? homeHead : homeButtons).AddView(hint);
            }
            hint.TextSize = slim ? 12 : 13;
            hint.SetPadding(0, Dp(side ? 8 : 22), 0, 0);
            sub.TextSize = slim ? 13 : 15;
            foreach (var b in new[] { bOpen, bPackFiles, bPackFolder, bReceive, bSend })
            {
                b.TextSize = slim ? 15 : 17;
                b.SetMinHeight(Dp(slim ? 44 : 48));
                b.SetMinimumHeight(Dp(slim ? 44 : 48));
                b.SetPadding(Dp(16), Dp(side ? slim ? 8 : 10 : 14), Dp(16), Dp(side ? slim ? 8 : 10 : 14));
                b.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(side ? slim ? 2 : 6 : 10) };
            }
            homeBox.Orientation = side ? Orientation.Horizontal : Orientation.Vertical;
            homeBox.SetGravity(side ? GravityFlags.CenterVertical : GravityFlags.CenterHorizontal);
            homeBox.SetPadding(Dp(28), Dp(side ? 4 : 24), Dp(28), Dp(side ? 4 : 24));
            logo.LayoutParameters = new LinearLayout.LayoutParams(Dp(slim ? 80 : side ? 150 : 170), Dp(slim ? 80 : side ? 150 : 170)) { Gravity = GravityFlags.CenterHorizontal };
            title.TextSize = slim ? 24 : 34;
            sub.SetPadding(0, Dp(4), 0, Dp(side ? 0 : 16));
            homeHead.LayoutParameters = side ? new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(24) } : new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            homeButtons.LayoutParameters = side ? new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) : new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        };
        var homeScroll = new ScrollView(this) { FillViewport = true };
        homeScroll.AddView(homeBox);
        _home = homeScroll;

        // ── przeglądanie archiwum ──
        _browser = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _path = new TextView(this) { TextSize = 14 };
        _path.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));
        _path.SetBackgroundColor(Color.ParseColor(Dark ? "#3A2A20" : "#FFF1E6"));
        _path.SetTextColor(AccentText);
        _path.SetSingleLine(true);
        _path.Ellipsize = Android.Text.TextUtils.TruncateAt.Start;
        _list = new ListView(this);
        _list.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f);
        _adapter = new ItemsAdapter(this);
        _list.Adapter = _adapter;
        _list.ItemClick += async (_, e) => await OnItemClick(e.Position);
        var bottom = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        bottom.SetPadding(Dp(10), Dp(4), Dp(10), Dp(8));
        _extractAll = BigButton(L.T("Wypakuj wszystko"), true);
        _extractSel = BigButton(L.T("Wypakuj zaznaczone"), false);
        _extractAll.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        _extractSel.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        _extractAll.TextSize = _extractSel.TextSize = 15;
        _extractAll.Click += async (_, _) => await Extract(selectedOnly: false);
        _extractSel.Click += async (_, _) => await Extract(selectedOnly: true);
        bottom.AddView(_extractAll);
        bottom.AddView(_extractSel);
        // opis archiwum (komentarz ZIP) – pod listą, tylko gdy plik go zawiera
        _noteBox = new LinearLayout(this) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone };
        _noteBox.SetBackgroundColor(Color.ParseColor(Dark ? "#3A2A20" : "#FFF1E6"));
        _noteBox.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));
        var noteTitle = new TextView(this) { Text = L.T("Opis archiwum"), TextSize = 12 };
        noteTitle.SetTextColor(AccentText);
        noteTitle.SetTypeface(noteTitle.Typeface, Android.Graphics.TypefaceStyle.Bold);
        _noteText = new TextView(this) { TextSize = 14 };
        _noteText.SetTextColor(Ink);
        _noteText.SetMaxLines(3);
        _noteText.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        _noteBox.AddView(noteTitle);
        _noteBox.AddView(_noteText);
        _noteBox.Click += (_, _) =>
        {
            _noteOpen = !_noteOpen;
            _noteText.SetMaxLines(_noteOpen ? 1000 : 3);
        };
        _browser.AddView(_path);
        _browser.AddView(_list);
        _browser.AddView(_noteBox);
        _browser.AddView(bottom);

        root.AddView(_home);
        root.AddView(_browser);
        // ekran aplikacji, a pod nim baner z innymi programami Paker
        page.AddView(topBar, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        page.AddView(root, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        page.AddView(PakerAds.Create(this, "paker"));
        page.SetBackgroundColor(PakerSettings.Background(_drawnDark));
        SetContentView(page);
        PakerPilot.Attach(Window);
        SystemUi.ApplyInsets(this, page);
        _arrangeHome();
    }

    private void ShowHome()
    {
        _home.Visibility = ViewStates.Visible;
        _browser.Visibility = ViewStates.Gone;
        _arrangeHome?.Invoke();
        Title = "Paker";
        if (ActionBar != null) ActionBar.Subtitle = null;
        InvalidateOptionsMenu();
        if (Dark != _drawnDark) Recreate();
    }

    private void ShowBrowser()
    {
        _home.Visibility = ViewStates.Gone;
        _browser.Visibility = ViewStates.Visible;
        _arrangeHome?.Invoke();
        Title = _arcName;
        if (ActionBar != null) ActionBar.Subtitle = _arc?.FormatName + (_arc?.IsEncrypted == true ? " 🔒" : "");
        InvalidateOptionsMenu();
    }

    public override bool OnCreateOptionsMenu(IMenu? menu)
    {
        if (menu == null) return false;
        if (_arc != null)
        {
            menu.Add(0, 1, 0, L.T("Wypakuj wszystko"));
            menu.Add(0, 2, 0, L.T("Testuj archiwum"));
            menu.Add(0, 3, 0, L.T("Informacje"));
            menu.Add(0, 10, 0, L.T("Wyślij na inne urządzenie"));
            menu.Add(0, 4, 0, L.T("Zamknij archiwum"));
        }
        // Na ekranie startowym te same czynności są dużymi przyciskami, więc menu „⋮” się nie pojawia.
        // standard Paker: w prawym górnym rogu tylko ustawienia; tryb i język są w środku
        var gear = menu.Add(0, 14, 92, L.T("Ustawienia"))!;
        gear.SetIcon(new Android.Graphics.Drawables.BitmapDrawable(Resources, PakerIcons.Gear(96, Ink)));
        gear.SetShowAsAction(ShowAsAction.Always);
        return true;
    }

    public override bool OnOptionsItemSelected(IMenuItem item) => HandleMenu(item.ItemId) || base.OnOptionsItemSelected(item);

    private bool HandleMenu(int id)
    {
        switch (id)
        {
            case 1: _ = Extract(false); break;
            case 2: _ = TestArchive(); break;
            case 3: _ = ShowInfo(); break;
            case 4: CloseArchive(); break;
            case 5: _ = PickArchive(); break;
#if !PLAY_STORE
            case 6: AndroidUpdater.CheckManually(this); break;
#endif
            case 14: ShowSettings(); break;
            case 9: _ = ReceiveFromComputer(); break;
            case 10: if (_arcPath != null) _ = ShareOnNetwork(_arcPath, _arcName); break;
            case 11: _ = PickFilesToSend(); break;
            case 12:
                try { StartActivity(new Intent(Intent.ActionView, AUri.Parse(LanProtocol.HelpUrl(AndroidUpdater.Repo)))); } catch { }
                break;
            case 7:
                _ = Dialogs.Info(this, L.T("O programie"),
                    L.F("Paker {0}\nDarmowy archiwizator – licencja GPL v3.\nhttps://github.com/{1}\n\n", AndroidUpdater.Current, AndroidUpdater.Repo) +
                    L.T("Rozpakowuje: ZIP, RAR (także RAR5 i z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST.\n") +
                    L.T("Pakuje: ZIP (z hasłem AES-256), 7z, TAR.GZ.\n\nKorzysta z biblioteki SharpCompress (MIT)."));
                break;
            default: return false;
        }
        return true;
    }

#pragma warning disable CS0672, CA1422
    /// <summary>Pilot telewizora i klawiatura: strzałki chodzą po przyciskach.</summary>
    public override bool DispatchKeyEvent(KeyEvent? e) => e != null && PakerPilot.Key(this, e) || base.DispatchKeyEvent(e);

    public override void OnBackPressed()
    {
        if (!GoBack()) base.OnBackPressed();
    }

    /// <summary>Wstecz: folder wyżej, potem zamknięcie archiwum. false = nic do cofnięcia.</summary>
    private bool GoBack()
    {
        if (_arc != null && _folder.Length > 0) { GoUp(); return true; }
        if (_arc != null) { CloseArchive(); return true; }
        return false;
    }
#pragma warning restore CS0672, CA1422

    private void ShowSettings()
    {
        var links = new List<(string, Action)> { (L.T("Jak to działa"), () => { try { StartActivity(new Intent(Intent.ActionView, AUri.Parse($"https://pakersoft.com/pomoc/?app=paker&lang={L.Language}"))); } catch { } }), (L.T("Jak przesyłać pliki między urządzeniami"), () => HandleMenu(12)) };
#if !PLAY_STORE
        links.Add((L.T("Sprawdź aktualizacje"), () => HandleMenu(6)));
#endif
        links.Add((L.T("Strona programu"), () => { try { StartActivity(new Intent(Intent.ActionView, AUri.Parse("https://pakersoft.com/"))); } catch { } }));
        links.Add((L.T("O programie"), () => HandleMenu(7)));
        var prefs = GetSharedPreferences("paker", FileCreationMode.Private)!;
        PakerSettings.Show(this, Dark, L.T("Ustawienia"), L.T("Zamknij"), new[] { L.T("System"), L.T("Jasny"), L.T("Ciemny") }, ThemePref,
            L.T("Język"), L.T("Język systemu"), L.Languages, prefs.GetString("lang", "auto") ?? "auto", links,
            t => { prefs.Edit()!.PutString("theme", t)!.Apply(); Recreate(); },
            code => { prefs.Edit()!.PutString("lang", code)!.Apply(); L.Init(code); Recreate(); });
    }

    // ───────────────────────── wyniki innych ekranów ─────────────────────────

    private Task<Intent?> StartForResult(Intent i, bool allowEmptyResult = false)
    {
        var code = _nextRequest++;
        var tcs = new TaskCompletionSource<Intent?>();
        _pending[code] = tcs;
        if (allowEmptyResult) _allowEmptyResults.Add(code);
        try { StartActivityForResult(i, code); }
        catch (ActivityNotFoundException) { _pending.Remove(code); _allowEmptyResults.Remove(code); tcs.TrySetResult(null); Toast.MakeText(this, L.T("Brak aplikacji do wyboru plików."), ToastLength.Long)?.Show(); }
        return tcs.Task;
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        bool allowEmpty = _allowEmptyResults.Remove(requestCode);
        if (_pending.Remove(requestCode, out var tcs)) tcs.TrySetResult(resultCode == Result.Ok ? data ?? (allowEmpty ? new Intent() : null) : null);
    }

    private async Task HandleIntent(Intent? intent)
    {
        if (intent == null) return;
        bool transferLink = intent.Action == Intent.ActionView && intent.Data?.Scheme == LanQr.LinkScheme;
        if (_handlingIntent || _lanReceiving || _lanSharing || _runningWork != 0 || _pending.Count != 0)
        {
            if (transferLink) Toast.MakeText(this, L.T("Zakończ bieżącą operację i spróbuj ponownie."), ToastLength.Long)?.Show();
            return;
        }
        _handlingIntent = true;
        try
        {
            if (transferLink)
            {
                // Consume before an await or activity recreation; never re-run a saved invitation.
                Intent = new Intent(this, typeof(MainActivity));
                await ReceiveLanLink(intent.Data!.ToString());
            }
            else if (intent.Action == Intent.ActionView && intent.Data != null)
                await OpenArchiveUri(intent.Data);
            else if (intent.Action == Intent.ActionSend)
            {
#pragma warning disable CA1422, CS0618
                if (intent.GetParcelableExtra(Intent.ExtraStream) is AUri u) await PackOrSend(new List<AUri> { u });
#pragma warning restore CA1422, CS0618
            }
            else if (intent.Action == Intent.ActionSendMultiple)
            {
#pragma warning disable CA1422, CS0618
                var list = intent.GetParcelableArrayListExtra(Intent.ExtraStream)?.Cast<object>().OfType<AUri>().ToList();
#pragma warning restore CA1422, CS0618
                if (list is { Count: > 0 }) await PackOrSend(list);
            }
        }
        finally
        {
            _handlingIntent = false;
            Intent = new Intent(this, typeof(MainActivity)); // nie powtarzaj akcji po powrocie
        }
    }

    /// <summary>„Udostępnij → Paker”: spakować czy wysłać na komputer?</summary>
    private async Task PackOrSend(List<AUri> uris)
    {
        var c = await Dialogs.Choose(this, uris.Count == 1 ? Storage.DisplayName(this, uris[0]) : L.F("{0} elementów", uris.Count),
            new[] { L.T("🗜️  Spakuj"), L.T("💻  Wyślij na inne urządzenie") });
        if (c == 0) await PackUris(uris);
        else if (c == 1) await SendUris(uris);
    }

    // ───────────────────────── zadania w tle ─────────────────────────

    /// <summary>Uruchamia operację z oknem postępu; gdy potrzebne hasło – pyta i ponawia.</summary>
    private async Task<(bool ok, T? result)> Run<T>(string title, Func<string?, Busy, CancellationToken, T> work, bool usePassword = true, bool indeterminate = false, LiftMode lift = LiftMode.Steady)
    {
        _runningWork++;
        try { return await RunCore(title, work, usePassword, indeterminate, lift); }
        finally { _runningWork--; }
    }

    private async Task<(bool ok, T? result)> RunCore<T>(string title, Func<string?, Busy, CancellationToken, T> work, bool usePassword, bool indeterminate, LiftMode lift)
    {
        bool wrong = false;
        while (true)
        {
            var pw = usePassword ? _pw : null;
            var busy = new Busy(this, title, indeterminate, lift);
            try
            {
                var r = await Task.Run(() => work(pw, busy, busy.Cts.Token));
                return (true, r);
            }
            catch (System.OperationCanceledException) { return (false, default); }
            catch (PakerException e) when (e.NeedsPassword && usePassword)
            {
                wrong = pw != null;
                busy.Dispose();
                var np = await Dialogs.Password(this, _arcName, wrong);
                if (np == null) return (false, default);
                _pw = np;
                continue;
            }
            catch (PakerException e) { busy.Dispose(); await Dialogs.Info(this, L.T("Błąd"), e.Message); return (false, default); }
            catch (Exception e) { busy.Dispose(); await Dialogs.Info(this, L.T("Błąd"), e.Message); return (false, default); }
            finally { busy.Dispose(); }
        }
    }

    // ───────────────────────── otwieranie ─────────────────────────

    private async Task PickArchive()
    {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("*/*");
        var r = await StartForResult(i);
        if (r?.Data != null) await OpenArchiveUri(r.Data);
    }

    private async Task OpenArchiveUri(AUri uri)
    {
        var name = Storage.DisplayName(this, uri);
        var dir = System.IO.Path.Combine(CacheRoot, "in");
        Storage.TryDelete(dir);
        _pw = null;
        _arcName = name;
        var (ok, path) = await Run(L.T("Wczytywanie archiwum"), (_, busy, ct) =>
            Storage.CopyToCache(this, uri, dir, n => busy.Set(-1, $"{Ui.Size(n)}"), ct), usePassword: false, indeterminate: true);
        if (!ok || path == null) return;
        await OpenArchiveFile(path, name);
    }

    private async Task OpenArchiveFile(string path, string name)
    {
        _arcName = name;
        var (ok, contents) = await Run(L.T("Otwieranie"), (pw, busy, ct) => ArchiveService.List(path, pw), indeterminate: true);
        if (!ok || contents == null) return;
        _arc = contents;
        _arcPath = path;
        _children = BuildTree(contents.Items);
        _selected.Clear();
        var note = ArchiveService.ReadComment(path);
        _noteOpen = false;
        _noteText.SetMaxLines(3);
        _noteText.Text = note ?? "";
        _noteBox.Visibility = string.IsNullOrWhiteSpace(note) ? ViewStates.Gone : ViewStates.Visible;
        ShowFolder("");
        ShowBrowser();
    }

    private static Dictionary<string, List<ArchiveItem>> BuildTree(IReadOnlyList<ArchiveItem> items)
    {
        var d = new Dictionary<string, List<ArchiveItem>>(StringComparer.OrdinalIgnoreCase) { [""] = new() };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in items)
        {
            if (!seen.Add(i.Path)) continue;
            var parent = i.Path.Contains('/') ? i.Path[..i.Path.LastIndexOf('/')] : "";
            if (!d.TryGetValue(parent, out var l)) d[parent] = l = new();
            l.Add(i);
            if (i.IsDirectory && !d.ContainsKey(i.Path)) d[i.Path] = new();
        }
        foreach (var l in d.Values)
            l.Sort((a, b) => a.IsDirectory != b.IsDirectory ? (a.IsDirectory ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return d;
    }

    private void CloseArchive()
    {
        _arc = null;
        if (_arcPath != null) Storage.TryDelete(System.IO.Path.GetDirectoryName(_arcPath)!);
        _arcPath = null;
        _pw = null;
        _folder = "";
        _selected.Clear();
        ShowHome();
    }

    private void ShowFolder(string folder)
    {
        _folder = folder;
        var items = _children.TryGetValue(folder, out var l) ? l : new List<ArchiveItem>();
        _adapter.SetItems(folder.Length > 0, items);
        _path.Text = "📦 " + _arcName + (folder.Length > 0 ? " / " + folder.Replace("/", " / ") : "");
        UpdateButtons();
        _list.SetSelection(0);
    }

    private void GoUp() => ShowFolder(_folder.Contains('/') ? _folder[.._folder.LastIndexOf('/')] : "");

    internal bool IsSelected(ArchiveItem i) => _selected.Contains(i.Path);

    internal void ToggleSelected(ArchiveItem i, bool on)
    {
        if (on) _selected.Add(i.Path); else _selected.Remove(i.Path);
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _extractSel.Visibility = _selected.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
        _extractSel.Text = L.F("Wypakuj zaznaczone ({0})", _selected.Count);
        if (ActionBar != null && _arc != null)
        {
            var files = _arc.Items.Count(i => !i.IsDirectory);
            ActionBar.Subtitle = L.F("{0} • {1} plików • {2}", _arc.FormatName, files, Ui.Size(_arc.TotalSize)) + (_arc.IsEncrypted ? " • 🔒" : "");
        }
    }

    private async Task OnItemClick(int position)
    {
        var item = _adapter.Get(position);
        if (item == null) { GoUp(); return; }
        if (item.IsDirectory) { ShowFolder(item.Path); return; }
        await OpenItem(item);
    }

    /// <summary>Podgląd pliku z archiwum w innej aplikacji (zdjęcia, PDF, dokumenty…).</summary>
    private async Task OpenItem(ArchiveItem item)
    {
        var dir = System.IO.Path.Combine(CacheRoot, "view", Guid.NewGuid().ToString("N")[..8]);
        var arc = _arcPath!;
        var (ok, _) = await Run(L.T("Otwieranie pliku"), (pw, busy, ct) =>
            ArchiveService.Extract(arc, dir, new ExtractOptions { Password = pw, OnlyPaths = new[] { item.Path }, KeepFolders = false }, busy.Progress, ct));
        if (!ok) return;
        var file = System.IO.Path.Combine(dir, item.Name);
        if (!File.Exists(file)) file = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).FirstOrDefault() ?? file;
        if (ArchiveService.LooksLikeArchive(file) && await Dialogs.Confirm(this, L.T("Archiwum w archiwum"), L.F("„{0}” to archiwum. Otworzyć je w Pakerze?", item.Name), L.T("Otwórz"), L.T("Nie")))
        {
            await OpenArchiveFile(file, item.Name);
            return;
        }
        try
        {
            var i = new Intent(Intent.ActionView);
            i.SetDataAndType(Storage.ProviderUri(this, file), Storage.MimeOf(item.Name));
            i.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
            StartActivity(Intent.CreateChooser(i, L.T("Otwórz za pomocą")));
        }
        catch (Exception e) { await Dialogs.Info(this, L.T("Nie można otworzyć"), L.T("Brak aplikacji do otwarcia tego pliku.\n\n") + e.Message); }
    }

    // ───────────────────────── wypakowywanie ─────────────────────────

    private async Task<(bool ok, AUri? tree)> AskDestination(string baseName)
    {
        var c = await Dialogs.Choose(this, L.T("Gdzie wypakować?"), new[] { L.F("Pobrane / Paker / {0}", baseName), L.T("Wybierz inny folder…") });
        if (c < 0) return (false, null);
        if (c == 1)
        {
            var r = await StartForResult(new Intent(Intent.ActionOpenDocumentTree));
            return r?.Data == null ? (false, null) : (true, r.Data);
        }
        if (!OperatingSystem.IsAndroidVersionAtLeast(29) &&
            CheckSelfPermission(Android.Manifest.Permission.WriteExternalStorage) != Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.WriteExternalStorage }, 1);
            await Dialogs.Info(this, L.T("Uprawnienia"), L.T("Zezwól Pakerowi na zapis plików i spróbuj ponownie."));
            return (false, null);
        }
        return (true, null);
    }

    private async Task Extract(bool selectedOnly)
    {
        if (_arc == null || _arcPath == null) return;
        var baseName = ArchiveService.ArchiveBaseName(_arcName);
        var (go, tree) = await AskDestination(baseName);
        if (!go) return;
        var only = selectedOnly ? _selected.ToList() : null;
        var strip = selectedOnly && _folder.Length > 0 ? _folder : null;
        var outDir = System.IO.Path.Combine(CacheRoot, "out", Guid.NewGuid().ToString("N")[..8]);
        var arc = _arcPath;
        try
        {
            var (ok, count) = await Run(L.T("Wypakowywanie"), (pw, busy, ct) =>
            {
                ArchiveService.Extract(arc, outDir, new ExtractOptions { Password = pw, OnlyPaths = only, StripPrefix = strip }, busy.Progress, ct);
                var p = new Progress<string>(f => busy.Set(-1, L.T("Zapisywanie: ") + f));
                return tree == null
                    ? Storage.SaveToDownloads(this, outDir, baseName, p, ct)
                    : Storage.SaveToTree(this, tree, outDir, baseName, p, ct);
            }, lift: LiftMode.Shrink);
            if (!ok) return;
            await Dialogs.Info(this, L.T("Gotowe"),
                L.F("Wypakowano plików: {0}\n\n", count) + (tree == null ? L.F("Folder: Pobrane / Paker / {0}", baseName) : L.F("Folder: {0} w wybranym miejscu", baseName)));
            _selected.Clear();
            _adapter.NotifyDataSetChanged();
            UpdateButtons();
        }
        finally { Storage.TryDelete(outDir); }
    }

    private async Task TestArchive()
    {
        if (_arcPath == null) return;
        var arc = _arcPath;
        var (ok, res) = await Run(L.T("Testowanie"), (pw, busy, ct) =>
        {
            return ArchiveService.Test(arc, pw, busy.Progress, ct);
        });
        if (!ok) return;
        await Dialogs.Info(this, res.errors.Count == 0 ? L.T("Archiwum jest poprawne") : L.T("Wykryto błędy"),
            res.errors.Count == 0 ? L.F("Sprawdzono plików: {0}. Nie wykryto błędów.", res.ok) :
                L.F("Błędów: {0}, poprawnych plików: {1}\n\n", res.errors.Count, res.ok) + string.Join("\n", res.errors.Take(10)));
    }

    private async Task ShowInfo()
    {
        if (_arc == null) return;
        var a = _arc;
        await Dialogs.Info(this, _arcName,
            L.F("Format: {0}\nPlików: {1}, folderów: {2}\n", a.FormatName, a.Items.Count(i => !i.IsDirectory), a.Items.Count(i => i.IsDirectory)) +
            L.F("Po rozpakowaniu: {0}\n", Ui.Size(a.TotalSize)) + (a.TotalPacked > 0 ? L.F("Spakowane: {0}\n", Ui.Size(a.TotalPacked)) : "") +
            L.F("Szyfrowanie: {0}\nArchiwum ciągłe: {1}", (a.IsEncrypted ? L.T("tak") : L.T("nie")), (a.IsSolid ? L.T("tak") : L.T("nie"))));
    }

    // ───────────────────────── pakowanie ─────────────────────────

    private async Task PickFilesToPack()
    {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("*/*");
        i.PutExtra(Intent.ExtraAllowMultiple, true);
        var r = await StartForResult(i);
        if (r == null) return;
        var uris = new List<AUri>();
        if (r.ClipData != null)
            for (int k = 0; k < r.ClipData.ItemCount; k++) { var u = r.ClipData.GetItemAt(k)?.Uri; if (u != null) uris.Add(u); }
        else if (r.Data != null) uris.Add(r.Data);
        if (uris.Count > 0) await PackUris(uris);
    }

    private async Task PickFolderToPack()
    {
        var r = await StartForResult(new Intent(Intent.ActionOpenDocumentTree));
        if (r?.Data == null) return;
        var tree = r.Data;
        var dir = System.IO.Path.Combine(CacheRoot, "pack", Guid.NewGuid().ToString("N")[..8]);
        var (ok, folder) = await Run(L.T("Wczytywanie folderu"), (_, busy, ct) => Storage.CopyTreeToCache(this, tree, dir, ct), usePassword: false, indeterminate: true);
        if (!ok || folder == null) { Storage.TryDelete(dir); return; }
        await PackLocal(new List<string> { folder }, System.IO.Path.GetFileName(folder), dir);
    }

    private async Task PackUris(List<AUri> uris)
    {
        var dir = System.IO.Path.Combine(CacheRoot, "pack", Guid.NewGuid().ToString("N")[..8]);
        var (ok, files) = await Run(L.T("Wczytywanie plików"), (_, busy, ct) =>
        {
            var l = new List<string>();
            foreach (var u in uris) { ct.ThrowIfCancellationRequested(); busy.Set(l.Count * 100 / uris.Count, Storage.DisplayName(this, u)); l.Add(Storage.CopyToCache(this, u, dir, null, ct)); }
            return l;
        }, usePassword: false);
        if (!ok || files == null) { Storage.TryDelete(dir); return; }
        var suggested = files.Count == 1 ? System.IO.Path.GetFileNameWithoutExtension(files[0]) : L.T("Archiwum");
        await PackLocal(files, suggested, dir);
    }

    private async Task PackLocal(List<string> sources, string suggested, string tempDir)
    {
        try
        {
            var opt = await Dialogs.Pack(this, suggested, sources.Count == 1 && Directory.Exists(sources[0])
                ? Directory.EnumerateFiles(sources[0], "*", SearchOption.AllDirectories).Count() : sources.Count);
            if (opt == null) return;
            var outDir = System.IO.Path.Combine(CacheRoot, "created");
            Storage.TryDelete(outDir);
            var dest = System.IO.Path.Combine(outDir, opt.Name + OutputFormats.Extension(opt.Format));
            var (ok, saved) = await Run(L.T("Pakowanie"), (_, busy, ct) =>
            {
                ArchiveService.Create(dest, sources, new CreateOptions { Format = opt.Format, Level = opt.Level, Password = opt.Password }, busy.Progress, ct);
                busy.Set(-1, L.T("Zapisywanie w Pobranych…"));
                return Storage.SaveToDownloads(this, dest, "", null, ct);
            }, usePassword: false, lift: LiftMode.Grow);
            if (!ok) return;
            var size = new FileInfo(dest).Length;
            var choice = await Dialogs.Choose(this, L.F("Gotowe: {0} ({1})", System.IO.Path.GetFileName(dest), Ui.Size(size)),
                new[] { L.T("📤  Udostępnij (wyślij)"), L.T("📦  Otwórz w Pakerze"), L.T("💻  Wyślij na inne urządzenie"), L.T("✔  OK – zapisano w Pobrane / Paker") });
            if (choice == 0)
            {
                var s = new Intent(Intent.ActionSend);
                s.SetType(Storage.MimeOf(dest));
                s.PutExtra(Intent.ExtraStream, Storage.ProviderUri(this, dest));
                s.AddFlags(ActivityFlags.GrantReadUriPermission);
                StartActivity(Intent.CreateChooser(s, L.T("Wyślij archiwum")));
            }
            else if (choice == 1)
            {
                var keep = System.IO.Path.Combine(CacheRoot, "in");
                Storage.TryDelete(keep);
                Directory.CreateDirectory(keep);
                var copy = System.IO.Path.Combine(keep, System.IO.Path.GetFileName(dest));
                File.Copy(dest, copy, true);
                await OpenArchiveFile(copy, System.IO.Path.GetFileName(dest));
            }
            else if (choice == 2)
                await ShareOnNetwork(dest, System.IO.Path.GetFileName(dest));
        }
        finally { Storage.TryDelete(tempDir); }
    }
}

/// <summary>Lista elementów archiwum.</summary>
internal sealed class ItemsAdapter(MainActivity a) : BaseAdapter
{
    private bool _hasUp;
    private List<ArchiveItem> _items = new();

    public void SetItems(bool hasUp, List<ArchiveItem> items) { _hasUp = hasUp; _items = items; NotifyDataSetChanged(); }

    public ArchiveItem? Get(int position) => _hasUp ? (position == 0 ? null : _items[position - 1]) : _items[position];

    public override int Count => _items.Count + (_hasUp ? 1 : 0);
    public override Java.Lang.Object? GetItem(int position) => null;
    public override long GetItemId(int position) => position;

    public override View GetView(int position, View? convertView, ViewGroup? parent)
    {
        var row = convertView as LinearLayout ?? CreateRow();
        var icon = (ImageView)row.GetChildAt(0)!;
        var texts = (LinearLayout)row.GetChildAt(1)!;
        var name = (TextView)texts.GetChildAt(0)!;
        var info = (TextView)texts.GetChildAt(1)!;
        var check = (CheckBox)row.GetChildAt(2)!;
        var item = Get(position);
        check.SetOnCheckedChangeListener(null);
        if (item == null)
        {
            icon.SetImageResource(Resource.Drawable.ic_up);
            name.Text = "..";
            info.Text = L.T("Wyżej");
            check.Visibility = ViewStates.Invisible;
            return row;
        }
        icon.SetImageResource(item.IsDirectory ? Resource.Drawable.ic_folder :
            ArchiveService.LooksLikeArchive(item.Name) ? Resource.Drawable.ic_archive : Resource.Drawable.ic_file);
        name.Text = item.Name + (item.IsEncrypted ? "  🔒" : "");
        info.Text = item.IsDirectory ? L.T("Folder") : Ui.Size(item.Size) + (item.Modified is { } m ? "  •  " + m.ToString("yyyy-MM-dd HH:mm") : "");
        check.Visibility = ViewStates.Visible;
        check.Checked = a.IsSelected(item);
        check.SetOnCheckedChangeListener(new CheckListener(on => a.ToggleSelected(item, on)));
        return row;
    }

    private LinearLayout CreateRow()
    {
        int Dp(float v) => Dialogs.Dp(a, v);
        var row = new LinearLayout(a) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Dp(14), Dp(10), Dp(6), Dp(10));
        var icon = new ImageView(a) { LayoutParameters = new LinearLayout.LayoutParams(Dp(40), Dp(40)) };
        var texts = new LinearLayout(a) { Orientation = Orientation.Vertical, LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) };
        texts.SetPadding(Dp(14), 0, Dp(6), 0);
        var name = new TextView(a) { TextSize = 16 };
        name.SetTextColor(Color.ParseColor((a is MainActivity ma && ma.IsDarkTheme) ? "#F3F6FB" : "#101828"));
        name.SetSingleLine(true);
        name.Ellipsize = Android.Text.TextUtils.TruncateAt.Middle;
        var info = new TextView(a) { TextSize = 13 };
        info.SetTextColor(Color.Gray);
        texts.AddView(name);
        texts.AddView(info);
        var check = new CheckBox(a) { Focusable = false, FocusableInTouchMode = false };
        row.AddView(icon);
        row.AddView(texts);
        row.AddView(check);
        return row;
    }

    private sealed class CheckListener(Action<bool> onChange) : Java.Lang.Object, CompoundButton.IOnCheckedChangeListener
    {
        public void OnCheckedChanged(CompoundButton? buttonView, bool isChecked) => onChange(isChecked);
    }
}

internal static class Ui
{
    public static string Size(long bytes)
    {
        if (bytes < 0) return "";
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{v:0.#} {u[i]}";
    }
}
