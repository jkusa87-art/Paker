using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using Paker.Core;
using Camera = Android.Hardware.Camera;

namespace Paker.Droid;

// The device's own camera preview, no external scanner, photo file or network.
// Camera API is available on the supported Android versions; its preview is
// bounded and released on every pause/destroy. Permission is requested here only.
#pragma warning disable CS0618
[Activity(Name = "io.github.jkusa87art.paker.LanQrScanActivity", Exported = false, Theme = "@style/PakerTheme")]
public sealed class LanQrScanActivity : Activity, ISurfaceHolderCallback, Camera.IPreviewCallback
{
    internal const string PayloadKey = "paker.qr.payload";
    internal const string ErrorKey = "paker.qr.error";
    private const int CameraRequest = 11;
    private SurfaceView _surface = null!;
    private FrameLayout _preview = null!;
    private TextView _status = null!;
    private Button _torch = null!;
    private Camera? _camera;
    private int _width, _height, _rotation, _generation, _decoding;
    private bool _resumed, _surfaceReady, _finishing, _permissionRequested, _torchOn;
    private long _nextFrame;
#if DEBUG && LAN_TRANSFER_TEST
    private bool _frameLogged;
    // Activated only by run-as on a disposable CI debug build configured with
    // a synthetic camera image. Samples stay private and are never uploaded.
    private string? _probeFile;
    private long _probeAt;
    private int _probeWritten;
#endif

    protected override void OnCreate(Bundle? state)
    {
        var prefs = GetSharedPreferences("paker", FileCreationMode.Private)!;
        var theme = prefs.GetString("theme", "auto");
        if (theme == "dark" || (theme == "auto" &&
            (Resources!.Configuration!.UiMode & Android.Content.Res.UiMode.NightMask) == Android.Content.Res.UiMode.NightYes))
            SetTheme(Resource.Style.PakerThemeDark);
        base.OnCreate(state);
        L.Init(prefs.GetString("lang", "auto"));
        Title = L.T("Kod QR");
        SetResult(Result.Canceled);
        _permissionRequested = state?.GetBoolean("requested", false) ?? false;
        int Dp(int d) => Dialogs.Dp(this, d);
        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };
        page.SetPadding(Dp(12), Dp(8), Dp(12), Dp(8));
        _status = new TextView(this) { Text = L.T("Skieruj aparat na kod QR. Odczyt nastąpi automatycznie."), TextSize = 16, Gravity = GravityFlags.Center };
        _status.SetPadding(0, Dp(8), 0, Dp(8));
        _preview = new FrameLayout(this);
        _preview.SetBackgroundColor(Color.Black);
        _surface = new SurfaceView(this);
        _surface.Holder!.AddCallback(this);
        _preview.AddView(_surface, new FrameLayout.LayoutParams(-1, -1, GravityFlags.Center));
        _preview.LayoutChange += (_, _) => FitPreview();
        _torch = new Button(this) { Text = L.T("Latarka"), Enabled = false };
        _torch.Click += (_, _) => ToggleTorch();
        var cancel = new Button(this) { Text = L.T("Anuluj") };
        cancel.Click += (_, _) => Finish();
        var controls = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        controls.AddView(_torch, new LinearLayout.LayoutParams(0, -2, 1));
        controls.AddView(cancel, new LinearLayout.LayoutParams(0, -2, 1));
        page.AddView(_status);
        page.AddView(_preview, new LinearLayout.LayoutParams(-1, 0, 1));
        page.AddView(controls);
        SetContentView(page);
        SystemUi.ApplyInsets(this, page);
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        outState.PutBoolean("requested", _permissionRequested);
        base.OnSaveInstanceState(outState);
    }

    protected override void OnResume()
    {
        base.OnResume();
        _resumed = true;
        if (CheckSelfPermission(Android.Manifest.Permission.Camera) != Permission.Granted)
        {
            if (!_permissionRequested)
            {
                _permissionRequested = true;
                RequestPermissions(new[] { Android.Manifest.Permission.Camera }, CameraRequest);
            }
            return;
        }
        StartCamera();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != CameraRequest) return;
        if (grantResults.Length == 1 && grantResults[0] == Permission.Granted) StartCamera();
        else Fail("permission");
    }

    protected override void OnPause()
    {
        _resumed = false;
        StopCamera();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        StopCamera();
        _surface?.Holder?.RemoveCallback(this);
        base.OnDestroy();
    }

    public void SurfaceCreated(ISurfaceHolder holder) { _surfaceReady = true; StartCamera(); }
    public void SurfaceChanged(ISurfaceHolder holder, Format format, int width, int height) { StartCamera(); }
    public void SurfaceDestroyed(ISurfaceHolder holder) { _surfaceReady = false; StopCamera(); }

    private void FitPreview()
    {
        if (_width <= 0 || _height <= 0 || _preview.Width <= 0 || _preview.Height <= 0) return;
        int w = _rotation % 180 == 0 ? _width : _height;
        int h = _rotation % 180 == 0 ? _height : _width;
        double scale = Math.Min((double)_preview.Width / w, (double)_preview.Height / h);
        int targetW = Math.Max(1, (int)(w * scale)), targetH = Math.Max(1, (int)(h * scale));
        if (_surface.LayoutParameters?.Width != targetW || _surface.LayoutParameters?.Height != targetH)
            _surface.LayoutParameters = new FrameLayout.LayoutParams(targetW, targetH, GravityFlags.Center);
    }

    private void StartCamera()
    {
        if (!_resumed || !_surfaceReady || _finishing || _camera != null ||
            CheckSelfPermission(Android.Manifest.Permission.Camera) != Permission.Granted) return;
        try
        {
            int rear = -1;
            using var info = new Camera.CameraInfo();
            for (int i = 0; i < Camera.NumberOfCameras; i++)
            {
                Camera.GetCameraInfo(i, info);
                if ((int)info.Facing == 0) { rear = i; break; }
            }
            if (rear < 0) { Fail("camera"); return; }
            _camera = Camera.Open(rear);
            if (_camera == null) { Fail("camera"); return; }
            using var parameters = _camera.GetParameters()!;
            var size = parameters.SupportedPreviewSizes?
                .Where(s => s.Width > 0 && s.Height > 0 && (long)s.Width * s.Height <= 2_000_000)
                .OrderBy(s => Math.Abs((long)s.Width * s.Height - 1280L * 720)).FirstOrDefault();
            if (size == null) { Fail("camera"); return; }
            parameters.SetPreviewSize(size.Width, size.Height);
            parameters.PreviewFormat = ImageFormatType.Nv21;
            var modes = parameters.SupportedFocusModes;
            if (modes?.Contains("continuous-picture") == true) parameters.FocusMode = "continuous-picture";
            else if (modes?.Contains("continuous-video") == true) parameters.FocusMode = "continuous-video";
            else if (modes?.Contains("auto") == true) parameters.FocusMode = "auto";
            _camera.SetParameters(parameters);
            using var actual = _camera.GetParameters()!;
            if (actual.PreviewFormat != ImageFormatType.Nv21) { Fail("camera"); return; }
            _width = actual.PreviewSize!.Width; _height = actual.PreviewSize.Height;
            if (_width <= 0 || _height <= 0 || (long)_width * _height > 2_000_000) { Fail("camera"); return; }
            int display = WindowManager!.DefaultDisplay!.Rotation switch
            {
                SurfaceOrientation.Rotation90 => 90,
                SurfaceOrientation.Rotation180 => 180,
                SurfaceOrientation.Rotation270 => 270,
                _ => 0
            };
            _rotation = (info.Orientation - display + 360) % 360;
            _camera.SetDisplayOrientation(_rotation);
            _camera.SetPreviewDisplay(_surface.Holder);
            _camera.SetPreviewCallback(this);
            _camera.StartPreview();
            if (actual.FocusMode == "auto") { try { _camera.AutoFocus((Android.Hardware.Camera.IAutoFocusCallback?)null); } catch { } }
            _surface.Click += Refocus;
            _torchOn = false;
            _torch.Enabled = actual.SupportedFlashModes?.Contains("torch") == true;
            FitPreview();
#if DEBUG && LAN_TRANSFER_TEST
            Android.Util.Log.Info("PAKER_LAN_TEST", $"CAMERA_PREVIEW_STARTED {_width}x{_height}");
            var privateDir = FilesDir!.AbsolutePath;
            if (System.IO.File.Exists(System.IO.Path.Combine(privateDir, "ci-camera-probe.enabled")))
            {
                _probeFile = System.IO.Path.Combine(privateDir, "ci-camera-frame.bin");
                _probeAt = SystemClock.ElapsedRealtime() + 3000;
                _probeWritten = 0;
            }
#endif
        }
        catch { Fail("camera"); }
    }

    private void Refocus(object? sender, EventArgs e)
    {
        try { if (_camera?.GetParameters()?.FocusMode == "auto") _camera.AutoFocus((Android.Hardware.Camera.IAutoFocusCallback?)null); } catch { }
    }

    private void ToggleTorch()
    {
        try
        {
            if (_camera == null) return;
            using var parameters = _camera.GetParameters()!;
            if (parameters.SupportedFlashModes?.Contains("torch") != true) return;
            parameters.FlashMode = _torchOn ? "off" : "torch";
            _camera.SetParameters(parameters);
            _torchOn = !_torchOn;
            _torch.Alpha = _torchOn ? 1f : .75f;
        }
        catch { _torch.Enabled = false; }
    }

    public void OnPreviewFrame(byte[]? data, Camera? camera)
    {
        if (!_resumed || _finishing || camera == null || camera.Handle != _camera?.Handle || data == null) return;
        long now = SystemClock.ElapsedRealtime();
        int w = _width, h = _height;
        if (now < _nextFrame || w <= 0 || h <= 0 || (long)w * h > 2_000_000 ||
            data.Length < w * h || Interlocked.CompareExchange(ref _decoding, 1, 0) != 0) return;
        _nextFrame = now + 250;
#if DEBUG && LAN_TRANSFER_TEST
        if (!_frameLogged) { _frameLogged = true; Android.Util.Log.Info("PAKER_LAN_TEST", "CAMERA_FRAME_RECEIVED"); }
#endif
        int generation = _generation;
        var luma = new byte[w * h];
        Buffer.BlockCopy(data, 0, luma, 0, luma.Length);
#if DEBUG && LAN_TRANSFER_TEST
        // Explicit run-as probe on a disposable CI emulator. Copy the full
        // buffer before the Camera callback returns: camera buffer ownership
        // and any row padding must be observed, not inferred from luma alone.
        string? probePath = null;
        byte[]? probeRaw = null;
        if (_probeFile != null && now >= _probeAt &&
            Interlocked.CompareExchange(ref _probeWritten, 1, 0) == 0)
        {
            if (data.Length <= 4_000_000)
            {
                probePath = _probeFile;
                probeRaw = new byte[data.Length];
                Buffer.BlockCopy(data, 0, probeRaw, 0, data.Length);
            }
            else Android.Util.Log.Warn("PAKER_LAN_TEST", "CAMERA_PRIVATE_DIAGNOSTIC_SIZE_LIMIT");
        }
#endif
        _ = Task.Run(() =>
        {
            string? found = null;
            try
            {
                found = LanQrImage.DecodeLuma(luma, w, h);
#if DEBUG && LAN_TRANSFER_TEST
                if (probePath != null && probeRaw != null)
                {
                    try
                    {
                        using var file = new BinaryWriter(System.IO.File.Create(probePath));
                        file.Write(w); file.Write(h); file.Write(probeRaw);
                        Android.Util.Log.Info("PAKER_LAN_TEST", "CAMERA_PRIVATE_DIAGNOSTIC_READY");
                    }
                    catch { Android.Util.Log.Warn("PAKER_LAN_TEST", "CAMERA_PRIVATE_DIAGNOSTIC_UNAVAILABLE"); }
                }
#endif
            }
            catch { }
            finally { Interlocked.Exchange(ref _decoding, 0); }
            if (found == null) return;
            RunOnUiThread(() =>
            {
                if (!_resumed || _finishing || generation != _generation) return;
                if (!LanQr.TryParse(found, out _))
                {
                    _status.Text = L.T("Nieprawidłowy lub wygasły kod QR Pakera.");
                    return;
                }
                _finishing = true;
                StopCamera();
                SetResult(Result.Ok, new Intent().PutExtra(PayloadKey, found));
                Finish();
            });
        });
    }

    private void Fail(string reason)
    {
        if (_finishing) return;
        _finishing = true;
        StopCamera();
        SetResult(Result.Ok, new Intent().PutExtra(ErrorKey, reason));
        Finish();
    }

    private void StopCamera()
    {
        _generation++;
        var camera = _camera;
        _camera = null;
        if (camera == null) return;
        _surface.Click -= Refocus;
        _torch.Enabled = false;
        try { camera.SetPreviewCallback(null); } catch { }
        try { camera.StopPreview(); } catch { }
        try { camera.Release(); } catch { }
        camera.Dispose();
#if DEBUG && LAN_TRANSFER_TEST
        Android.Util.Log.Info("PAKER_LAN_TEST", "CAMERA_PREVIEW_STOPPED");
#endif
    }
}
#pragma warning restore CS0618
