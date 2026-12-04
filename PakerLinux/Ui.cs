using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Paker.Core;

namespace Paker.Linux;

/// <summary>Wspólne elementy interfejsu: ikony, logo, okna komunikatów.</summary>
internal static class Ui
{
    public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#E8731C"));

    private static Bitmap? _logo, _icon;
    public static Bitmap Logo => _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://paker/Assets/logo.png")));
    public static Bitmap AppIconBitmap => _icon ??= new Bitmap(AssetLoader.Open(new Uri("avares://paker/Assets/paker.png")));
    public static WindowIcon AppIcon => new(AppIconBitmap);

    // Proste ikony (ścieżki 24×24, styl jak w wersji Windows – kontur)
    public static class Icons
    {
        public const string Open = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v1H7.5a2 2 0 0 0-1.9 1.4L3 19V7zm3.6 5.4A1 1 0 0 1 7.5 12H22l-2.6 7.3a1 1 0 0 1-.9.7H4.4l2.2-7.6z";
        public const string Pack = "M4 4h16v4H4V4zm1 5h14v10a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V9zm4 3v2h6v-2H9z";
        public const string Extract = "M11 3h2v10.2l3.6-3.6 1.4 1.4-6 6-6-6 1.4-1.4 3.6 3.6V3zM4 19h16v2H4v-2z";
        public const string ExtractHere = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7zm8 3v3.2l-1.6-1.6L8 13l4 4 4-4-1.4-1.4-1.6 1.6V10h-2z";
        public const string Test = "M4 5h12v2H4V5zm0 6h8v2H4v-2zm0 6h8v2H4v-2zm11.5-1.6 2 2 4-4 1.4 1.4-5.4 5.4-3.4-3.4 1.4-1.4z";
        public const string Add = "M11 4h2v7h7v2h-7v7h-2v-7H4v-2h7V4z";
        public const string Delete = "M9 3h6l1 2h4v2H4V5h4l1-2zM6 8h12l-1 12a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2L6 8zm4 3v8h1.5v-8H10zm2.5 0v8H14v-8h-1.5z";
        public const string Info = "M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20zm0 2a8 8 0 1 0 0 16 8 8 0 0 0 0-16zm-1 6h2v7h-2v-7zm0-3h2v2h-2V7z";
        public const string Up = "M12 4l7 7-1.4 1.4L13 7.8V20h-2V7.8l-4.6 4.6L5 11l7-7z";
        public const string Folder = "M3 6a2 2 0 0 1 2-2h4.6l2 2H19a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6z";
        public const string File = "M6 2h8l6 6v12a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2zm7 1.5V9h5.5L13 3.5z";
        public const string Lock = "M7 10V7a5 5 0 0 1 10 0v3h1a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1h1zm2 0h6V7a3 3 0 0 0-6 0v3z";
    }

    public static PathIcon Icon(string data, double size = 22, IBrush? brush = null) =>
        new() { Data = StreamGeometry.Parse(data), Width = size, Height = size, Foreground = brush ?? Accent };

    /// <summary>Przycisk paska narzędzi: ikona nad podpisem (jak w wersji Windows).</summary>
    public static Button ToolButton(string icon, string text, Action onClick, string? tip = null)
    {
        var b = new Button
        {
            Content = new StackPanel
            {
                Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { Icon(icon), new TextBlock { Text = text, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 } }
            },
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(8, 4), MinWidth = 64,
        };
        b.Classes.Add("tool");
        if (tip != null) ToolTip.SetTip(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static string Size(long bytes)
    {
        if (bytes < 0) return "";
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{v:0.##} {u[i]}";
    }

    public enum Answer { None, Yes, No, YesToAll, NoToAll, Rename, Cancel, Ok }

    /// <summary>Okno komunikatu z dowolnym zestawem przycisków.</summary>
    public static async Task<Answer> Message(Window? owner, string text, string title, params (string Label, Answer Value)[] buttons)
    {
        if (buttons.Length == 0) buttons = new[] { ("OK", Answer.Ok) };
        var w = new Window
        {
            Title = title, Icon = AppIcon, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            MaxWidth = 620, ShowInTaskbar = owner == null,
        };
        var result = Answer.None;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (label, value) in buttons)
        {
            var b = new Button { Content = label, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            b.Click += (_, _) => { result = value; w.Close(); };
            row.Children.Add(b);
        }
        if (row.Children.FirstOrDefault() is Button first) { first.IsDefault = true; first.Classes.Add("accent"); }
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 18,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 14,
                    Children =
                    {
                        new Image { Source = Logo, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top },
                        new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 500, VerticalAlignment = VerticalAlignment.Center },
                    }
                },
                row,
            }
        };
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) { result = Answer.Cancel; w.Close(); } };
        await Show(w, owner);
        return result == Answer.None ? Answer.Cancel : result;
    }

    public static Task Info(Window? owner, string text, string title = "Paker") => Message(owner, text, title);
    public static Task Error(Window? owner, string text) => Message(owner, text, "Paker");

    public static async Task<bool> YesNo(Window? owner, string text, string title = "Paker") =>
        await Message(owner, text, title, (L.T("Tak"), Answer.Yes), (L.T("Nie"), Answer.No)) == Answer.Yes;

    /// <summary>Pokazuje okno modalnie (gdy jest właściciel) albo jako samodzielne i czeka na zamknięcie.</summary>
    public static Task Show(Window w, Window? owner)
    {
        if (owner != null && owner.IsVisible) return w.ShowDialog(owner);
        var tcs = new TaskCompletionSource();
        w.Closed += (_, _) => tcs.TrySetResult();
        w.Show();
        return tcs.Task;
    }

    /// <summary>Okno z polem hasła. Zwraca null, gdy anulowano.</summary>
    public static async Task<string?> AskPassword(Window? owner, string archiveName, bool wrong)
    {
        var box = new TextBox { PasswordChar = '•', Width = 340 };
        var show = new CheckBox { Content = L.T("Pokaż hasło") };
        show.IsCheckedChanged += (_, _) => box.PasswordChar = show.IsChecked == true ? '\0' : '•';
        var w = new Window
        {
            Title = L.T("Hasło – ") + archiveName, Icon = AppIcon, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
        };
        string? result = null;
        var ok = new Button { Content = "OK", MinWidth = 90, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        var cancel = new Button { Content = L.T("Anuluj"), MinWidth = 90, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) => { result = box.Text ?? ""; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        var text = (wrong ? L.T("Hasło jest nieprawidłowe. Spróbuj ponownie.\n") : "") + L.F("Podaj hasło do archiwum „{0}”:", archiveName);
        w.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 10,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Icon(Icons.Lock, 28), new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, VerticalAlignment = VerticalAlignment.Center } } },
                box, show,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Children = { ok, cancel } },
            }
        };
        w.Opened += (_, _) => box.Focus();
        await Show(w, owner);
        return result;
    }

    /// <summary>Pytanie o nadpisanie pliku podczas wypakowywania.</summary>
    public static async Task<OverwriteChoice> AskOverwrite(Window? owner, string path)
    {
        var a = await Message(owner,
            L.F("W folderze docelowym istnieje już plik:\n{0}\n\n", path) + L.T("Czy zastąpić go plikiem z archiwum?"),
            L.T("Plik już istnieje – ") + System.IO.Path.GetFileName(path),
            (L.T("Tak"), Answer.Yes), (L.T("Tak dla wszystkich"), Answer.YesToAll), (L.T("Nie"), Answer.No),
            (L.T("Nie dla wszystkich"), Answer.NoToAll), (L.T("Zmień nazwę"), Answer.Rename), (L.T("Anuluj"), Answer.Cancel));
        return a switch
        {
            Answer.Yes => OverwriteChoice.Yes, Answer.YesToAll => OverwriteChoice.YesToAll, Answer.No => OverwriteChoice.No,
            Answer.NoToAll => OverwriteChoice.NoToAll, Answer.Rename => OverwriteChoice.Rename, _ => OverwriteChoice.Cancel,
        };
    }
}
