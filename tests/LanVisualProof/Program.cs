using System.Diagnostics;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using Microsoft.Win32;
using Paker.Core;

// Runs the shipped Windows forms against one another on a disposable runner.
// Form.Scale is a synthetic geometry stress test, not a physical DPI change.
internal static class Program
{
    private static readonly Assembly App = Assembly.Load("Paker");
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string RegistryPath = @"Software\Paker";
    private static readonly Type Theme = App.GetType("Paker.Theme", true)!;
    private static readonly PropertyInfo Current = Theme.GetProperty("Current")!;

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        // The shipping GUI runs a WinForms message loop. Install its context
        // explicitly in this STA harness so awaited form continuations cannot
        // race the test on a pool thread before the final UI cleanup.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        L.Init("en");
        if (args.Length != 1) throw new ArgumentException("Supply screenshot output directory");
        string evidence = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(evidence);
        string root = Path.Combine(Path.GetTempPath(), "paker-ui-ci-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var settings = Registry.CurrentUser.CreateSubKey(RegistryPath);
        object? previous = settings.GetValue("Theme");
        Exception? failure = null;
        using var context = new ApplicationContext();
        using var starter = new System.Windows.Forms.Timer { Interval = 20 };
        starter.Tick += async (_, _) =>
        {
            starter.Stop();
            try
            {
                foreach (var dark in new[] { false, true })
                {
                    Current.SetValue(null, Enum.ToObject(Current.PropertyType, dark ? 2 : 1));
                    Theme.GetMethod("InitProcess")!.Invoke(null, null);
                    foreach (var dpi in new[] { 96, 120, 144, 168, 192 })
                        await TransferAndRender(root, evidence, dark, dpi);
                }
            }
            catch (Exception ex) { failure = ex; }
            finally { context.ExitThread(); }
        };
        starter.Start();
        try { Application.Run(context); }
        finally
        {
            if (previous == null) settings.DeleteValue("Theme", false);
            else settings.SetValue("Theme", previous);
            Directory.Delete(root, true);
        }
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        Console.WriteLine("PASS real loopback dialogs, two app themes, five synthetic scales");
    }

    private static Form Dialog(string className, string fileOrFolder)
        => (Form)Activator.CreateInstance(App.GetType("Paker." + className, true)!, Instance,
            null, new object[] { fileOrFolder }, null)!;
    private static T Field<T>(Form form, string name) where T : class
        => (T)form.GetType().GetField(name, Instance)!.GetValue(form)!;
    private static bool Busy(Form form)
        => (bool)form.GetType().GetField("_busy", Instance)!.GetValue(form)!;
    private static void Check(bool ok, string detail)
    { if (!ok) throw new InvalidOperationException(detail); }
    private static async Task PumpUntil(Func<bool> ready, string detail)
    {
        var time = Stopwatch.StartNew();
        while (!ready())
        {
            if (time.Elapsed > TimeSpan.FromSeconds(30)) throw new TimeoutException(detail);
            await Task.Delay(20);
        }
        await Task.Delay(100);
    }

    private static async Task TransferAndRender(string root, string evidence, bool dark, int dpi)
    {
        string id = (dark ? "dark" : "light") + "-scale" + dpi;
        string pair = Path.Combine(root, id), destination = Path.Combine(pair, "received");
        Directory.CreateDirectory(destination);
        string file = Path.Combine(pair, "synthetic-test-transfer-2026.bin");
        var bytes = Enumerable.Range(0, 10017).Select(x => (byte)(x % 251)).ToArray();
        File.WriteAllBytes(file, bytes);
        using var send = Dialog("SendForm", file);
        using var receive = Dialog("ReceiveForm", destination);
        try
        {
            send.Show();
            receive.Show();
            await PumpUntil(() => Field<LanSender>(send, "_sender") != null, "LAN sender did not start");
            var sender = Field<LanSender>(send, "_sender");
            Check(sender.State == LanSendState.Waiting && !Field<PictureBox>(send, "_thumb").Visible &&
                !Field<PictureBox>(receive, "_thumb").Visible, "Success visible before transfer");

            // Use the real UI controls/manual PIN, including the actual offer dialog.
            // Only approve a native messagebox owned by this exact receiver window.
            bool approved = false;
            using var confirm = new System.Windows.Forms.Timer { Interval = 80 };
            confirm.Tick += (_, _) =>
            {
                if (approved) return;
                var dialog = FindWindow("#32770", receive.Text);
                if (dialog == IntPtr.Zero || GetWindow(dialog, 4) != receive.Handle) return;
                var yes = GetDlgItem(dialog, 6);
                if (yes != IntPtr.Zero && PostMessage(yes, 0x00F5, IntPtr.Zero, IntPtr.Zero)) approved = true;
            };
            confirm.Start();
            Field<TextBox>(receive, "_manual").Text = "127.0.0.1:" + sender.Port;
            Field<TextBox>(receive, "_code").Text = sender.Code;
            await PumpUntil(() => Field<PictureBox>(send, "_thumb").Visible && Field<PictureBox>(receive, "_thumb").Visible,
                "Verified success UI did not appear on both forms");
            confirm.Stop();
            Check(approved && sender.IntegrityVerified && sender.State == LanSendState.Done, "Missing real confirmed transfer");
            Check(File.ReadAllBytes(Path.Combine(destination, Path.GetFileName(file))).SequenceEqual(bytes), "Final destination bytes differ");
            Check(!Field<PictureBox>(send, "_qr").Visible && !Field<Label>(send, "_code").Visible && !Field<Label>(send, "_hint").Visible,
                "Sender QR/PIN/announcement still visible after success");
            // Both Visible flags can change during synchronous layout/redraw before
            // the rest of the same view update. Require the final texts to settle.
            var sendStatus = Field<Label>(send, "_status");
            var receiveStatus = Field<Label>(receive, "_status");
            try
            {
                await PumpUntil(() => sendStatus.Text.Contains("100%") && receiveStatus.Text.Contains("100%") &&
                    Field<Button>(receive, "_show").Visible && !Busy(receive) &&
                    Field<TextBox>(receive, "_code").Text.Length == 0 && !Field<ProgressBar>(receive, "_bar").Visible &&
                    Field<Button>(receive, "_get").Enabled && Field<Button>(receive, "_again").Visible &&
                    !Field<TextBox>(receive, "_manual").Visible, "Final receiver cleanup, success percentage or Open folder missing");
            }
            catch (TimeoutException)
            {
                Console.WriteLine("Synthetic sender status: " + sendStatus.Text);
                Console.WriteLine("Synthetic receiver status: " + receiveStatus.Text);
                Console.WriteLine("Receiver busy=" + Busy(receive) + ", pin length=" + Field<TextBox>(receive, "_code").Text.Length +
                    ", progress visible=" + Field<ProgressBar>(receive, "_bar").Visible);
                throw;
            }
            Check(Field<Label>(send, "_info").Text.Contains(Path.GetFileName(file)) && Field<Label>(receive, "_status").Text.Contains(Path.GetFileName(file)), "Filename missing");
            Check(Field<Button>(receive, "_show").Visible, "Open folder button missing");

            await ValidateAndRender(send, evidence, id + "-sender", dark, dpi,
                Field<PictureBox>(send, "_thumb"), Field<Label>(send, "_info"), Field<Label>(send, "_status"), Field<Button>(send, "_close"));
            await ValidateAndRender(receive, evidence, id + "-receiver", dark, dpi,
                Field<PictureBox>(receive, "_thumb"), Field<Label>(receive, "_status"), Field<Button>(receive, "_again"), Field<Button>(receive, "_show"), Field<Button>(receive, "_close"));
            Field<Button>(receive, "_again").PerformClick();
            await PumpUntil(() => Field<TextBox>(receive, "_manual").Visible && !Field<PictureBox>(receive, "_thumb").Visible &&
                !Field<Button>(receive, "_show").Visible && !Field<Button>(receive, "_again").Visible, "Receive another must restore entry view");
            Console.WriteLine("PASS " + id + " sender and receiver (actual DeviceDpi=" + send.DeviceDpi + ")");
        }
        finally { receive.Close(); send.Close(); await Task.Delay(50); }
    }

    private static async Task ValidateAndRender(Form form, string evidence, string id, bool dark, int dpi, PictureBox mark, params Control[] others)
    {
        // Explicit factor from the actual runner DPI: do not claim monitor DPI was changed.
        float factor = dpi / (float)form.DeviceDpi;
        if (Math.Abs(factor - 1f) > .001f) form.Scale(new SizeF(factor, factor));
        form.PerformLayout();
        // Use the ordinary WinForms dispatcher to complete asynchronous layout,
        // handle creation and WM_PAINT. Activate each existing form rather than
        // capturing an obscured window. A native screen crop is diagnostic where
        // the runner has enough pixels to display the entire form.
        form.Location = Screen.PrimaryScreen!.WorkingArea.Location;
        form.BringToFront();
        form.Activate();
        form.Invalidate(true);
        form.Refresh();
        await Task.Delay(350);
        // Both models have acknowledged the completed synthetic transfer. Record
        // the actual form even if subsequent geometry/pixel assertions fail, to
        // distinguish a real clipped control from a test/layout issue.
        form.Refresh();
        Rectangle markOnScreen = mark.RectangleToScreen(mark.ClientRectangle);
        bool nativeCapture = GetForegroundWindow() == form.Handle && Screen.PrimaryScreen!.Bounds.Contains(form.Bounds);
        if (nativeCapture)
        {
            using var screen = new Bitmap(form.Width, form.Height);
            using var g = Graphics.FromImage(screen);
            g.CopyFromScreen(form.Location, Point.Empty, form.Size);
            screen.Save(Path.Combine(evidence, id + "-screen.png"), ImageFormat.Png);
        }
        Console.WriteLine($"{id} native screen capture={nativeCapture}, form={form.Bounds}, screen={Screen.PrimaryScreen!.Bounds}");
        using (var image = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
            image.Save(Path.Combine(evidence, id + ".png"), ImageFormat.Png);
        }
        var controls = new[] { (Control)mark }.Concat(others).ToArray();
        var boxes = new List<Rectangle>();
        foreach (var c in controls)
        {
            Console.WriteLine($"{id} {c.GetType().Name}: visible={c.Visible}, bounds={c.Bounds}, parent={c.Parent?.ClientRectangle}, text length={c.Text.Length}, preferred={c.PreferredSize}");
            Check(c.Visible && c.Width > 0 && c.Height > 0, id + ": control is not visible or has zero dimensions: " + c.GetType().Name);
            var rect = form.RectangleToClient(c.Parent!.RectangleToScreen(c.Bounds));
            Check(form.ClientRectangle.Contains(rect), id + ": control clipped outside client area: " + c.GetType().Name + " " + rect);
            Check(!boxes.Any(b => b.IntersectsWith(rect)), id + ": success controls overlap");
            boxes.Add(rect);
        }
        Check(mark.Width >= 100 * dpi / 96 && mark.Height >= 100 * dpi / 96,
            id + ": success icon unexpectedly small");

        // Read pixels from the real PictureBox after theme and layout.
        using var icon = new Bitmap(mark.Width, mark.Height);
        if (nativeCapture)
        {
            using var graphics = Graphics.FromImage(icon);
            graphics.CopyFromScreen(markOnScreen.Location, Point.Empty, icon.Size);
        }
        else mark.DrawToBitmap(icon, new Rectangle(Point.Empty, icon.Size));
        Check(mark.Image != null, id + ": success image not assigned");
        int orange = 0;
        for (int y = 0; y < icon.Height; y++) for (int x = 0; x < icon.Width; x++)
        {
            var p = icon.GetPixel(x, y);
            if (p.R >= 150 && p.R - p.G >= 45 && p.G - p.B >= 25) orange++;
        }
        Console.WriteLine($"{id} painted orange fraction={(double)orange / (icon.Width * icon.Height):F3}, image={mark.Image!.Size}");
        icon.Save(Path.Combine(evidence, id + "-mark.png"), ImageFormat.Png);
        Check(orange > icon.Width * icon.Height * .28 && orange < icon.Width * icon.Height * .8,
            id + ": painted icon is missing, clipped, or not orange");
        var corner = icon.GetPixel(0, 0);
        Check(dark ? corner.GetBrightness() < .35f : corner.GetBrightness() > .70f, id + ": unexpected themed icon background");

    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr dialog, int id);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint msg, IntPtr wParam, IntPtr lParam);
}
