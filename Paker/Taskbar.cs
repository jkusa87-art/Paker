using System.Runtime.InteropServices;

namespace Paker;

/// <summary>Zielony pasek postępu na ikonie programu na pasku zadań (jak w WinRAR / Eksploratorze).</summary>
internal static class Taskbar
{
    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, int flags);
    }

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    private class TaskbarInstance { }

    private static ITaskbarList3? _tb;
    private static bool _failed;

    private static ITaskbarList3? Get()
    {
        if (_tb != null || _failed) return _tb;
        try { _tb = (ITaskbarList3)new TaskbarInstance(); _tb.HrInit(); }
        catch { _failed = true; _tb = null; }
        return _tb;
    }

    public const int NoProgress = 0, Indeterminate = 1, Normal = 2, Error = 4, Paused = 8;

    public static void SetState(IntPtr hwnd, int state) { try { Get()?.SetProgressState(hwnd, state); } catch { } }
    public static void SetValue(IntPtr hwnd, int percent) { try { Get()?.SetProgressValue(hwnd, (ulong)Math.Clamp(percent, 0, 100), 100); } catch { } }
}
