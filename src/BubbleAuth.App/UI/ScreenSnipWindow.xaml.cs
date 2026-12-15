using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;
using BubbleAuth.Core.Layout;

namespace BubbleAuth.App.UI;

public partial class ScreenSnipWindow : Window
{
    private readonly Rectangle desktopBounds;
    private Bitmap? snapshot;
    private PixelPoint? anchor;
    internal Bitmap? Crop { get; private set; }

    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    internal ScreenSnipWindow()
    {
        InitializeComponent();
        Title = AppStrings.T("框选二维码", "Snip QR Code");
        BannerText.Text = AppStrings.T("拖动框选二维码 · Esc 取消", "Drag to select QR code · Esc to cancel");
        App.Instance.Protect(this);
        var monitors = MultiMonitorHelper.Monitors();
        desktopBounds = Rectangle.FromLTRB(monitors.Min(m => m.Bounds.X), monitors.Min(m => m.Bounds.Y),
            monitors.Max(m => m.Bounds.X + m.Bounds.Width), monitors.Max(m => m.Bounds.Y + m.Bounds.Height));
        snapshot = new(desktopBounds.Width, desktopBounds.Height, PixelFormat.Format32bppRgb);
        try
        {
            using var g = Graphics.FromImage(snapshot);
            g.CopyFromScreen(desktopBounds.Location, System.Drawing.Point.Empty, desktopBounds.Size);
            var bitmap = snapshot.GetHbitmap();
            try { Desktop.Source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
            finally { DeleteObject(bitmap); }
        }
        catch { snapshot.Dispose(); throw; }
        SourceInitialized += (_, _) => CoverDesktop();
        Loaded += (_, _) => { CoverDesktop(); Activate(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        MouseLeftButtonDown += (_, _) => { anchor = MultiMonitorHelper.Cursor(); CaptureMouse(); UpdateSelection(); };
        MouseMove += (_, _) => UpdateSelection();
        MouseLeftButtonUp += (_, _) =>
        {
            if (anchor == null || snapshot == null) return;
            var rect = Selected();
            if (rect.Width >= 2 && rect.Height >= 2)
            {
                rect.Offset(-desktopBounds.X, -desktopBounds.Y);
                Crop = snapshot.Clone(rect, PixelFormat.Format32bppRgb);
            }
            Close();
        };
        Closed += (_, _) => { ReleaseMouseCapture(); Desktop.Source = null; snapshot?.Dispose(); snapshot = null; };
    }
    private void CoverDesktop() => NativeMethods.SetWindowPos(MultiMonitorHelper.Handle(this), 0, desktopBounds.X,
        desktopBounds.Y, desktopBounds.Width, desktopBounds.Height, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    private Rectangle Selected()
    {
        var a = anchor!.Value;
        var b = MultiMonitorHelper.Cursor();
        return Rectangle.Intersect(desktopBounds, Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)));
    }
    private void UpdateSelection()
    {
        if (anchor == null) return;
        var r = Selected();
        var a = PointFromScreen(new(r.Left, r.Top));
        var b = PointFromScreen(new(r.Right, r.Bottom));
        Canvas.SetLeft(Selection, a.X); Canvas.SetTop(Selection, a.Y);
        Selection.Width = b.X - a.X; Selection.Height = b.Y - a.Y;
        Selection.Visibility = Visibility.Visible;
    }
}
