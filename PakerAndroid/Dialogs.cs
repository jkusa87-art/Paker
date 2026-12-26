using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using Paker.Core;

namespace Paker.Droid;

/// <summary>Okna dialogowe zwracające wynik przez async/await.</summary>
internal static class Dialogs
{
    public static int Dp(Context ctx, float dp) => (int)(dp * ctx.Resources!.DisplayMetrics!.Density + 0.5f);

    public static Task Info(Activity a, string title, string message)
    {
        var tcs = new TaskCompletionSource();
        new AlertDialog.Builder(a)
            .SetTitle(title)!
            .SetMessage(message)!
            .SetPositiveButton("OK", (_, _) => { })!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult()))!
            .Show();
        return tcs.Task;
    }

    public static Task<bool> Confirm(Activity a, string title, string message, string? yes = null, string? no = null)
    {
        var tcs = new TaskCompletionSource<bool>();
        new AlertDialog.Builder(a)
            .SetTitle(title)!
            .SetMessage(message)!
            .SetPositiveButton(yes ?? L.T("Tak"), (_, _) => tcs.TrySetResult(true))!
            .SetNegativeButton(no ?? L.T("Anuluj"), (_, _) => tcs.TrySetResult(false))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(false)))!
            .Show();
        return tcs.Task;
    }

    /// <summary>Wybór jednej z opcji (lista). Zwraca indeks albo -1.</summary>
    public static Task<int> Choose(Activity a, string title, string[] options)
    {
        var tcs = new TaskCompletionSource<int>();
        new AlertDialog.Builder(a)
            .SetTitle(title)!
            .SetItems(options, (_, e) => tcs.TrySetResult(e.Which))!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => tcs.TrySetResult(-1))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(-1)))!
            .Show();
        return tcs.Task;
    }

    public static Task<string?> Password(Activity a, string archiveName, bool wrong)
    {
        var tcs = new TaskCompletionSource<string?>();
        var box = new LinearLayout(a) { Orientation = Orientation.Vertical };
        int p = Dp(a, 20);
        box.SetPadding(p, Dp(a, 8), p, 0);
        var edit = new EditText(a) { Hint = L.T("Hasło") };
        edit.InputType = InputTypes.ClassText | InputTypes.TextVariationPassword;
        var show = new CheckBox(a) { Text = L.T("Pokaż hasło") };
        show.CheckedChange += (_, e) =>
            edit.InputType = InputTypes.ClassText | (e.IsChecked ? InputTypes.TextVariationVisiblePassword : InputTypes.TextVariationPassword);
        box.AddView(edit);
        box.AddView(show);
        var dlg = new AlertDialog.Builder(a)
            .SetTitle(wrong ? L.T("Nieprawidłowe hasło") : L.T("Archiwum z hasłem"))!
            .SetMessage((wrong ? L.T("Hasło się nie zgadza. Spróbuj ponownie.\n\n") : "") + L.F("Podaj hasło do „{0}”:", archiveName))!
            .SetView(box)!
            .SetPositiveButton("OK", (_, _) => tcs.TrySetResult(string.IsNullOrEmpty(edit.Text) ? null : edit.Text))!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => tcs.TrySetResult(null))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(null)))!
            .Create()!;
        dlg.Window?.SetSoftInputMode(SoftInput.StateVisible);
        PakerKlawiatura.Attach(a, edit, dlg.Window);
        dlg.Show();
        edit.RequestFocus();
        return tcs.Task;
    }

    /// <summary>Kod z okna „Wyślij przez Paker” na komputerze (3 cyfry). null = anulowano.</summary>
    public static Task<string?> Code(Activity a, string pcName, string? error)
    {
        var tcs = new TaskCompletionSource<string?>();
        var box = new LinearLayout(a) { Orientation = Orientation.Vertical };
        int p = Dp(a, 20);
        box.SetPadding(p, Dp(a, 8), p, 0);
        var edit = new EditText(a) { Hint = "000", Gravity = GravityFlags.Center, TextSize = 34 };
        edit.InputType = InputTypes.ClassNumber;
        edit.SetFilters(new IInputFilter[] { new InputFilterLengthFilter(3) });
        edit.SetTypeface(Typeface.Monospace, TypefaceStyle.Bold);
        edit.LetterSpacing = 0.4f;
        box.AddView(edit);
        var msg = L.F("Wpisz 3-cyfrowy kod widoczny na urządzeniu „{0}”.", pcName);
        var dlg = new AlertDialog.Builder(a)
            .SetTitle(error ?? L.T("Kod z drugiego urządzenia"))!
            .SetMessage(msg)!
            .SetView(box)!
            .SetPositiveButton(L.T("Pobierz"), (_, _) => tcs.TrySetResult(edit.Text ?? ""))!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => tcs.TrySetResult(null))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(null)))!
            .Create()!;
        dlg.Window?.SetSoftInputMode(SoftInput.StateVisible);
        PakerKlawiatura.Attach(a, edit, dlg.Window);
        dlg.Show();
        // po wpisaniu trzeciej cyfry od razu pobieramy
        edit.AfterTextChanged += (_, _) =>
        {
            if (edit.Text?.Length == 3 && edit.Text.All(char.IsAsciiDigit) && tcs.TrySetResult(edit.Text)) dlg.Dismiss();
        };
        edit.RequestFocus();
        return tcs.Task;
    }

    /// <summary>Pole tekstowe w oknie. null = anulowano.</summary>
    public static Task<string?> Text(Activity a, string title, string message, string initial, string hint)
    {
        var tcs = new TaskCompletionSource<string?>();
        var box = new LinearLayout(a) { Orientation = Orientation.Vertical };
        int p = Dp(a, 20);
        box.SetPadding(p, Dp(a, 8), p, 0);
        var edit = new EditText(a) { Text = initial, Hint = hint };
        edit.InputType = InputTypes.ClassText | InputTypes.TextVariationUri;
        edit.SetSingleLine(true);
        box.AddView(edit);
        var dlg = new AlertDialog.Builder(a)
            .SetTitle(title)!
            .SetMessage(message)!
            .SetView(box)!
            .SetPositiveButton("OK", (_, _) => tcs.TrySetResult(edit.Text ?? ""))!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => tcs.TrySetResult(null))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(null)))!
            .Create()!;
        dlg.Window?.SetSoftInputMode(SoftInput.StateVisible);
        PakerKlawiatura.Attach(a, edit, dlg.Window);
        dlg.Show();
        edit.RequestFocus();
        edit.SetSelection(edit.Text?.Length ?? 0);
        return tcs.Task;
    }

    public sealed record PackOptions(string Name, OutputFormat Format, int Level, string? Password);

    /// <summary>Okno „Spakuj”: nazwa, format, poziom, hasło.</summary>
    public static Task<PackOptions?> Pack(Activity a, string suggestedName, int count)
    {
        var tcs = new TaskCompletionSource<PackOptions?>();
        var formats = new[] { OutputFormat.Zip, OutputFormat.SevenZip, OutputFormat.TarGz };
        var levels = new[] { (L.T("Szybka"), 3), (L.T("Normalna"), 5), (L.T("Maksymalna"), 9), (L.T("Bez kompresji"), 0) };

        var box = new LinearLayout(a) { Orientation = Orientation.Vertical };
        int p = Dp(a, 20);
        box.SetPadding(p, Dp(a, 4), p, 0);
        TextView Label(string t) { var l = new TextView(a) { Text = t }; l.SetPadding(0, Dp(a, 12), 0, 0); l.SetTextColor(Color.Gray); return l; }

        box.AddView(Label(L.F("Pakujesz: {0} {1}", count, (count == 1 ? L.T("element") : L.T("elementy/elementów")))));
        box.AddView(Label(L.T("Nazwa archiwum")));
        var name = new EditText(a) { Text = suggestedName };
        name.SetSingleLine(true);
        box.AddView(name);
        PakerKlawiatura.Attach(a, name);

        box.AddView(Label(L.T("Format")));
        var fmt = new Spinner(a);
        fmt.Adapter = new ArrayAdapter<string>(a, Android.Resource.Layout.SimpleSpinnerDropDownItem,
            new[] { L.T("ZIP (otworzy każdy telefon i komputer)"), L.T("7z (mniejszy plik)"), "TAR.GZ" });
        box.AddView(fmt);

        box.AddView(Label(L.T("Kompresja")));
        var lvl = new Spinner(a);
        lvl.Adapter = new ArrayAdapter<string>(a, Android.Resource.Layout.SimpleSpinnerDropDownItem, levels.Select(l => l.Item1).ToArray());
        box.AddView(lvl);

        var passLabel = Label(L.T("Hasło (opcjonalnie, tylko ZIP – szyfrowanie AES-256)"));
        box.AddView(passLabel);
        var pass = new EditText(a) { Hint = L.T("bez hasła") };
        pass.InputType = InputTypes.ClassText | InputTypes.TextVariationPassword;
        box.AddView(pass);
        PakerKlawiatura.Attach(a, pass);
        var show = new CheckBox(a) { Text = L.T("Pokaż hasło") };
        show.CheckedChange += (_, e) => pass.InputType = InputTypes.ClassText | (e.IsChecked ? InputTypes.TextVariationVisiblePassword : InputTypes.TextVariationPassword);
        box.AddView(show);
        fmt.ItemSelected += (_, e) =>
        {
            bool zip = e.Position == 0;
            pass.Enabled = show.Enabled = zip;
            passLabel.Text = zip ? L.T("Hasło (opcjonalnie, szyfrowanie AES-256)") : L.T("Hasło – dostępne tylko dla ZIP");
        };

        var scroll = new ScrollView(a);
        scroll.AddView(box);
        new AlertDialog.Builder(a)
            .SetTitle(L.T("Spakuj"))!
            .SetView(scroll)!
            .SetPositiveButton(L.T("Pakuj"), (_, _) =>
            {
                var n = Storage.SafeName(string.IsNullOrWhiteSpace(name.Text) ? L.T("Archiwum") : name.Text!.Trim());
                var f = formats[Math.Max(0, fmt.SelectedItemPosition)];
                var pw = f == OutputFormat.Zip && !string.IsNullOrEmpty(pass.Text) ? pass.Text : null;
                tcs.TrySetResult(new PackOptions(n, f, levels[Math.Max(0, lvl.SelectedItemPosition)].Item2, pw));
            })!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => tcs.TrySetResult(null))!
            .SetOnDismissListener(new DismissListener(() => tcs.TrySetResult(null)))!
            .Show();
        return tcs.Task;
    }

    private sealed class DismissListener(Action a) : Java.Lang.Object, IDialogInterfaceOnDismissListener
    {
        public void OnDismiss(IDialogInterface? dialog) => a();
    }
}

/// <summary>Okno postępu z przyciskiem Anuluj.</summary>
/// <summary>Jak zmieniają się mięśnie Pakera w trakcie operacji.</summary>
internal enum LiftMode { Steady, Grow, Shrink }

internal sealed class Busy : IDisposable
{
    private readonly Activity _a;
    private readonly AlertDialog _dlg;
    private readonly ProgressBar _bar;
    private readonly TextView _text;
    private long _lastUpdate;
    public CancellationTokenSource Cts { get; } = new();

    public Busy(Activity a, string title, bool indeterminate = false, LiftMode lift = LiftMode.Steady)
    {
        _a = a;
        var box = new LinearLayout(a) { Orientation = Orientation.Vertical };
        int p = Dialogs.Dp(a, 20);
        box.SetPadding(p, Dialogs.Dp(a, 8), p, 0);
        _bar = new ProgressBar(a, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Indeterminate = indeterminate, Max = 100 };
        _text = new TextView(a) { Text = "" };
        _text.SetSingleLine(true);
        _text.Ellipsize = TextUtils.TruncateAt.Middle;
        _text.SetTextColor(Color.Gray);
        // animowany Paker podnoszący sztangę – mięśnie zależą od postępu
        _lift = lift;
        _level = 0;
        _lifter = new ImageView(a);
        _lifter.SetScaleType(ImageView.ScaleType.Matrix!);
        _liftPx = Dialogs.Dp(a, 112);
        box.AddView(_lifter, new LinearLayout.LayoutParams(_liftPx, _liftPx) { Gravity = GravityFlags.CenterHorizontal });
        box.AddView(_bar);
        box.AddView(_text);
        _dlg = new AlertDialog.Builder(a)
            .SetTitle(title)!
            .SetView(box)!
            .SetCancelable(false)!
            .SetNegativeButton(L.T("Anuluj"), (_, _) => Cts.Cancel())!
            .Create()!;
        _dlg.Show();
        _frames = LoadFrames(a);
        if (_frames.Length > 0) { ShowFrame(); _handler.PostDelayed(Tick, 150); }
    }

    // ── animacja ──
    private const int Levels = 1; // nowa animacja ma jeden poziom (6 klatek)
    private static Bitmap[]? _cache;
    private readonly ImageView _lifter;
    private readonly int _liftPx;
    private readonly LiftMode _lift;
    private readonly Bitmap[] _frames = Array.Empty<Bitmap>();
    private readonly Android.OS.Handler _handler = new(Android.OS.Looper.MainLooper!);
    private int _frame, _level;
    private bool _stopped;

    /// <summary>Każda klatka to pionowy pasek 6 poziomów mięśni (od chudego do napakowanego).</summary>
    private static Bitmap[] LoadFrames(Activity a)
    {
        if (_cache != null) return _cache;
        try
        {
            var list = new List<Bitmap>();
            var opts = new BitmapFactory.Options { InScaled = false };
            for (int i = 0; ; i++)
            {
                int id = a.Resources!.GetIdentifier($"lift_{i:00}", "drawable", a.PackageName);
                if (id == 0) break;
                var b = BitmapFactory.DecodeResource(a.Resources, id, opts);
                if (b == null) break;
                list.Add(b);
            }
            return _cache = list.ToArray();
        }
        catch { return Array.Empty<Bitmap>(); }
    }

    private void ShowFrame()
    {
        var b = _frames[_frame];
        if (_lifter.Drawable is not Android.Graphics.Drawables.BitmapDrawable bd || bd.Bitmap != b) _lifter.SetImageBitmap(b);
        float scale = (float)_liftPx / b.Width;
        var m = new Matrix();
        m.SetScale(scale, scale);
        m.PostTranslate(0, -_level * b.Width * scale);
        _lifter.ImageMatrix = m;
    }

    private void Tick()
    {
        if (_stopped) return;
        _frame = (_frame + 1) % _frames.Length;
        ShowFrame();
        // krótkie przytrzymanie na zamkniętym i na otwartym pudełku
        _handler.PostDelayed(Tick, _frame == 5 ? 450 : _frame == 0 ? 300 : 150);
    }

    private void SetMuscles(int percent)
    {
        if (_frames.Length == 0 || _lift == LiftMode.Steady || percent < 0) return;
        var x = Math.Clamp(percent, 0, 100) / 100.0;
        if (_lift == LiftMode.Shrink) x = 1 - x;
        var lvl = (int)Math.Round(x * (Levels - 1));
        if (lvl != _level) { _level = lvl; ShowFrame(); }
    }

    public IProgress<ProgressInfo> Progress => new Reporter(this);

    private sealed class Reporter(Busy b) : IProgress<ProgressInfo>
    {
        public void Report(ProgressInfo v) => b.Set(v.Percent, $"{v.CurrentFile}  •  {v.FilesDone}/{v.FilesTotal}");
    }

    /// <summary>Wywoływane z dowolnego wątku.</summary>
    public void Set(int percent, string text)
    {
        var now = Environment.TickCount64;
        if (now - _lastUpdate < 120 && percent < 100) return;
        _lastUpdate = now;
        _a.RunOnUiThread(() =>
        {
            if (percent >= 0) { _bar.Indeterminate = false; _bar.Progress = percent; SetMuscles(percent); }
            _text.Text = text;
        });
    }

    public void Dispose()
    {
        _stopped = true;
        try { _a.RunOnUiThread(() => { try { _handler.RemoveCallbacksAndMessages(null); _dlg.Dismiss(); } catch { } }); } catch { }
        Cts.Dispose();
    }
}
