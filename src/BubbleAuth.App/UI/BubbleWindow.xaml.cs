using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;
using BubbleAuth.Core.Layout;

namespace BubbleAuth.App.UI;

public partial class BubbleWindow : Window
{
    private App Host => App.Instance;
    private readonly DispatcherTimer animation = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer expand = new(), collapse = new();
    private FlyoutWindow? flyout;
    private readonly List<AccountRow> rows = [];
    private CountdownRing? pureRing;
    private PixelPoint? start;
    private PixelRect origin;
    private bool dragged;
    private AccountRow? pressedRow;

    public BubbleWindow()
    {
        InitializeComponent();
        Host.Protect(this);
        SourceInitialized += (_, _) => MultiMonitorHelper.ToolWindow(this);
        LocationChanged += (_, _) => { if (flyout?.IsLoaded == true) MultiMonitorHelper.PlaceFlyout(this, flyout); };
        SizeChanged += (_, _) => { if (IsLoaded && IsVisible && start == null) PositionAfterLayout(); };
        Loaded += (_, _) =>
        {
            Restore();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (IsVisible && start == null) PositionAfterLayout(); });
            animation.Start();
        };
        Closed += (_, _) => { animation.Stop(); expand.Stop(); collapse.Stop(); };
        animation.Tick += (_, _) =>
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var row in rows) row.Update(now);
            pureRing?.Update(now, 30);
        };
        expand.Tick += (_, _) => { expand.Stop(); if (IsMouseOver && start == null && ContextMenu?.IsOpen != true) OpenFlyout(); };
        collapse.Tick += (_, _) => { collapse.Stop(); if (!IsMouseOver && flyout?.IsMouseOver != true && flyout?.MenuOpen != true && flyout?.IsSearchFocused != true) HideFlyout(); };
        MouseEnter += (_, _) => { CancelCollapse(); expand.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Host.Settings.HoverExpandDelayMs)); expand.Start(); };
        MouseLeave += (_, _) => { expand.Stop(); ScheduleCollapse(); };
        PreviewMouseLeftButtonDown += MouseDownOnBubble;
        MouseMove += DragBubble;
        PreviewMouseLeftButtonUp += ReleaseBubble;
        LostMouseCapture += (_, _) => { start = null; pressedRow = null; };
        Closing += (_, e) => { if (!Host.Exiting && !Dispatcher.HasShutdownStarted) { e.Cancel = true; } };
        Refresh();
    }

    internal void Refresh()
    {
        rows.Clear();
        ContentGrid.Children.Clear();
        pureRing = null;
        bool open = Host.Vault.IsUnlocked;
        var pins = open ? Host.Settings.PinnedAccountIds.Select(id => Host.Vault.Accounts.FirstOrDefault(a => a.Id == id)).OfType<BubbleAuth.Core.Security.OtpAccount>().ToList() : [];
        int count = pins.Count;
        Shell.Width = count switch { 0 => open ? 40 : 38, 1 => 138, _ => 150 };
        Shell.Height = count switch { 0 => Shell.Width, 1 => 34, 2 => 58, _ => 82 };
        Shell.CornerRadius = new(count == 0 ? 20 : 17);
        Opacity = Host.Settings.BubbleOpacity;
        if (count == 0)
        {
            ContentGrid.Children.Add(new TextBlock { FontFamily = new("Segoe MDL2 Assets"), Text = open ? "\uEA18" : "\uE72E",
                FontSize = 16, Foreground = open ? Brushes.MediumAquamarine : Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center });
            if (open) { pureRing = new() { Margin = new(3) }; ContentGrid.Children.Add(pureRing); }
        }
        else
        {
            var stack = new StackPanel { Margin = new(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (var account in pins)
            {
                var row = new AccountRow(account, false, count > 1);
                rows.Add(row);
                stack.Children.Add(row);
            }
            ContentGrid.Children.Add(stack);
        }
        ContextMenu = new();
        Menu(AppStrings.T("立即锁定", "Lock Now"), Host.Lock, open);
        Menu(AppStrings.T("添加账号", "Add Account"), () => Host.Add());
        Menu(AppStrings.T("设置", "Settings"), Host.ShowSettings);
        Menu(AppStrings.T("重置位置到主屏", "Reset Position to Primary"), ResetPosition);
        Menu(AppStrings.T("退出", "Exit"), Host.Quit);
        if (IsLoaded && start == null) { UpdateLayout(); PositionAfterLayout(); }
        flyout?.Refresh();
    }

    private void Menu(string title, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = title, IsEnabled = enabled };
        item.Click += (_, _) => action();
        ContextMenu.Items.Add(item);
    }
    private void MouseDownOnBubble(object sender, MouseButtonEventArgs e)
    {
        start = MultiMonitorHelper.Cursor();
        origin = MultiMonitorHelper.Bounds(this);
        dragged = false;
        pressedRow = rows.FirstOrDefault(r => r.IsMouseOver);
        expand.Stop();
        CaptureMouse();
        e.Handled = true;
    }
    private void DragBubble(object sender, MouseEventArgs e)
    {
        if (start is not { } down || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = MultiMonitorHelper.Cursor();
        int dx = pos.X - down.X, dy = pos.Y - down.Y;
        if (!dragged && dx * (long)dx + dy * (long)dy <= 16) return;
        if (!dragged) HideFlyout();
        dragged = true;
        MultiMonitorHelper.Move(this, origin.X + dx, origin.Y + dy);
    }
    private void ReleaseBubble(object sender, MouseButtonEventArgs e)
    {
        if (start == null) return;
        var end = MultiMonitorHelper.Cursor();
        long dx = end.X - start.Value.X, dy = end.Y - start.Value.Y;
        var row = pressedRow;
        if (dx * dx + dy * dy > 16) { dragged = true; MultiMonitorHelper.Move(this, origin.X + (int)dx, origin.Y + (int)dy); }
        ReleaseMouseCapture();
        if (dragged) { ClampCurrent(); SavePosition(); }
        else if (!Host.Vault.IsUnlocked) Host.Unlock(false);
        else if (row != null) row.Copy();
        else OpenFlyout();
        e.Handled = true;
    }
    private void PositionAfterLayout()
    {
        if (Host.Settings.LastPhysicalX == null && Host.Settings.LastPhysicalY == null) Restore();
        else ClampCurrent();
    }
    private void ClampCurrent()
    {
        var b = MultiMonitorHelper.Bounds(this);
        MultiMonitorHelper.Clamp(this, b.X, b.Y);
    }
    private void Restore() => MultiMonitorHelper.Clamp(this, Host.Settings.LastPhysicalX, Host.Settings.LastPhysicalY);
    internal void ResetPosition()
    {
        Host.Settings.LastPhysicalX = null;
        Host.Settings.LastPhysicalY = null;
        Restore();
        Host.SaveSettings();
    }
    private void SavePosition()
    {
        var b = MultiMonitorHelper.Bounds(this);
        Host.Settings.LastPhysicalX = b.X; Host.Settings.LastPhysicalY = b.Y;
        Host.SaveSettings();
    }
    internal void OpenFlyout()
    {
        if (!Host.Vault.IsUnlocked || Host.Dialog != null || start != null || Host.Exiting) return;
        CancelCollapse();
        if (flyout != null) return;
        flyout = new FlyoutWindow { Owner = this };
        flyout.Closed += (_, _) => flyout = null;
        flyout.Show();
    }
    internal void HideFlyout() { expand.Stop(); collapse.Stop(); flyout?.Close(); }
    internal void CancelCollapse() => collapse.Stop();
    internal void ScheduleCollapse()
    {
        collapse.Stop();
        collapse.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Host.Settings.HoverCollapseGraceMs));
        collapse.Start();
    }
}
