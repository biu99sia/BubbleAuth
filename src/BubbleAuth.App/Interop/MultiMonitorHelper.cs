using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using BubbleAuth.Core.Layout;
using static BubbleAuth.App.Interop.NativeMethods;
using Rect = BubbleAuth.App.Interop.NativeMethods.Rect;

namespace BubbleAuth.App.Interop;

internal static class MultiMonitorHelper
{
    internal sealed record Monitor(nint Handle, PixelRect Bounds, PixelRect Work, bool Primary, double Scale);
    internal static nint Handle(Window window) => new WindowInteropHelper(window).Handle;
    internal static nint EnsureHandle(Window window) => new WindowInteropHelper(window).EnsureHandle();
    private static PixelRect Pixels(Rect rect) => new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

    internal static List<Monitor> Monitors(bool allowEmpty = false)
    {
        List<Monitor> result = [];
        bool Visit(nint h, nint dc, ref Rect bounds, nint data)
        {
            MonitorInfo info = new() { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(h, ref info)) return true; // Display disappeared during enumeration.
            double scale = GetDpiForMonitor(h, 0, out uint dpi, out _) == 0 ? dpi / 96d : 1;
            result.Add(new(h, Pixels(info.Monitor), Pixels(info.Work), (info.Flags & 1) != 0, scale));
            return true;
        }
        EnumDisplayMonitors(0, 0, Visit, 0);
        if (result.Count == 0 && !allowEmpty) throw new Win32Exception();
        return result;
    }

    internal static PixelPoint Cursor()
    {
        if (!GetCursorPos(out var pos)) throw new Win32Exception();
        return new(pos.X, pos.Y);
    }

    internal static PixelRect Bounds(Window window)
    {
        if (!GetWindowRect(Handle(window), out var rect)) throw new Win32Exception();
        return Pixels(rect);
    }

    internal static void Move(Window window, int x, int y)
    {
        if (!SetWindowPos(Handle(window), 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE))
            throw new Win32Exception();
    }

    internal static void Clamp(Window window, int? x, int? y)
    {
        var monitors = Monitors(allowEmpty: true);
        if (monitors.Count == 0) return;
        var primaryMonitor = monitors.FirstOrDefault(m => m.Primary) ?? monitors[0];
        var primary = primaryMonitor.Work;
        var size = Bounds(window);
        if (size.Width <= 0 || size.Height <= 0) return;
        double scale = primaryMonitor.Scale;
        var defaultPos = x == null || y == null
            ? BubblePlacementCalculator.CalculateDefaultBubblePosition(
                new(size.Width, size.Height), primary, (int)Math.Round(24 * scale), (int)Math.Round(20 * scale))
            : default;
        var target = size with { X = x ?? defaultPos.X, Y = y ?? defaultPos.Y };
        var placement = BubblePlacementCalculator.ClampBubbleToMonitors(target, monitors.Select(m => m.Work).ToArray(), primary);
        Move(window, placement.X, placement.Y);
    }

    internal static void PlaceFlyout(Window bubble, Window flyout)
    {
        var monitors = Monitors(allowEmpty: true);
        if (monitors.Count == 0) return;
        var active = MonitorFromWindow(Handle(bubble), 2);
        var monitor = monitors.FirstOrDefault(m => m.Handle == active) ?? monitors.FirstOrDefault(m => m.Primary) ?? monitors[0];
        var rect = Bounds(bubble);
        var size = Bounds(flyout);
        var point = BubblePlacementCalculator.CalculateFlyoutPosition(rect, new(size.Width, size.Height), monitor.Work, 4);
        Move(flyout, point.X, point.Y);
    }

    internal static void ToolWindow(Window w)
    {
        var hwnd = Handle(w);
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
    }

}
