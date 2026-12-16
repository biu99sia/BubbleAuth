using System.ComponentModel;
using System.Runtime.InteropServices;
using BubbleAuth.App.Localization;

namespace BubbleAuth.App.Interop;

internal static class WindowCaptureProtection
{
    internal static void Apply(Window window, bool enabled)
    {
        var hwnd = MultiMonitorHelper.Handle(window);
        if (hwnd == 0) return;
        if (NativeMethods.SetWindowDisplayAffinity(hwnd, enabled ? 0x11u : 0u)) return;
        int err = Marshal.GetLastWin32Error();
        if (!enabled && NativeMethods.GetWindowDisplayAffinity(hwnd, out uint affinity) && affinity == 0u) return;
        if (enabled && err == 87)
        {
            if (NativeMethods.SetWindowDisplayAffinity(hwnd, 0x01u)) return;
            err = Marshal.GetLastWin32Error();
        }
        throw new Win32Exception(err, AppStrings.T("无法更改窗口捕获保护。", "Could not change window capture protection."));
    }

    internal static bool TryApply(Window window, bool enabled)
    {
        try { Apply(window, enabled); return true; }
        catch (Win32Exception) { return false; }
    }
}
