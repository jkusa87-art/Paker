#if DEBUG && LAN_TRANSFER_TEST
using Android.App;
using Android.Content;
using Android.OS;
using Path = System.IO.Path;

namespace Paker.Droid;

// Only in the isolated debug CI APK, along with LanProbeActivity. Supplies a
// deterministic file via the normal ACTION_SEND content-provider path. No
// arguments, network operations, success flags or bypass of user decisions.
[Activity(Name = "io.github.jkusa87art.paker.LanVisualFixtureActivity", Exported = true, NoHistory = true)]
public sealed class LanVisualFixtureActivity : Activity
{
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        var path = Path.Combine(CacheDir!.AbsolutePath!, "paker-visual-sender.bin");
        File.WriteAllBytes(path, Enumerable.Range(0, 10017).Select(x => (byte)(x % 251)).ToArray());
        using var intent = new Intent(this, typeof(MainActivity));
        intent.SetAction(Intent.ActionSend);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraStream, Storage.ProviderUri(this, path));
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        StartActivity(intent);
        Finish();
    }
}
#endif
