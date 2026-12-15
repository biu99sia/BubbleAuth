using System.ComponentModel;
using BubbleAuth.App.Localization;

namespace BubbleAuth.App.Interop;

internal static class WindowCaptureProtection
{
    internal static void Apply(Window window, bool enabled)
    {
        var hwnd = MultiMonitorHelper.Handle(window);
        if (hwnd != 0 && !NativeMethods.SetWindowDisplayAffinity(hwnd, enabled ? 0x11u : 0u))
            throw new Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error(),
                AppStrings.T("无法更改窗口捕获保护。", "Could not change window capture protection."));
    }
}
