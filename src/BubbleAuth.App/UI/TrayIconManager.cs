using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;

namespace BubbleAuth.App.UI;

internal sealed class TrayIconManager : IDisposable
{
    private readonly App app;
    private readonly Forms.NotifyIcon tray;
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.ToolStripItem toggle, resetItem, addItem, settingsItem, languageItem, exitItem;
    private readonly Forms.ToolStripMenuItem captureItem;
    private readonly Icon locked = Draw(true), unlocked = Draw(false);

    internal TrayIconManager(App app)
    {
        this.app = app;
        toggle = menu.Items.Add("", null, (_, _) => { if (app.Vault.IsUnlocked) app.Lock(); else app.Unlock(false); });
        resetItem = menu.Items.Add("", null, (_, _) => app.Bubble.ResetPosition());
        addItem = menu.Items.Add("", null, (_, _) => app.Add());
        settingsItem = menu.Items.Add("", null, (_, _) => app.ShowSettings());
        captureItem = new Forms.ToolStripMenuItem();
        captureItem.Click += (_, _) =>
        {
            try { app.SetCaptureProtection(!app.Settings.CaptureProtectionEnabled); }
            catch { MessageBox.Show(AppStrings.T("无法更新窗口捕获保护。", "Could not update window capture protection."), "BubbleAuth"); }
        };
        menu.Items.Add(captureItem);
        languageItem = menu.Items.Add("", null, (_, _) => app.SetLanguage(AppStrings.IsEnglish ? "zh" : "en"));
        exitItem = menu.Items.Add("", null, (_, _) => app.Quit());
        tray = new() { ContextMenuStrip = menu, Text = "BubbleAuth" };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) app.Surface(); };
        Refresh();
        tray.Visible = true;
    }
    internal void Refresh()
    {
        tray.Icon = app.Vault.IsUnlocked ? unlocked : locked;
        toggle.Text = app.Vault.IsUnlocked ? AppStrings.T("立即锁定", "Lock Now") : AppStrings.T("立即解锁", "Unlock");
        resetItem.Text = AppStrings.T("将气泡拉回主屏", "Reset Bubble Position");
        addItem.Text = AppStrings.T("添加账号", "Add Account");
        settingsItem.Text = AppStrings.T("设置", "Settings");
        captureItem.Text = AppStrings.T("防截屏 / 防投屏保护", "Screen-Capture Protection");
        captureItem.Checked = app.Settings.CaptureProtectionEnabled;
        languageItem.Text = AppStrings.IsEnglish ? "语言: 中文" : "Language: English";
        exitItem.Text = AppStrings.T("退出", "Exit");
    }
    private static Icon Draw(bool isLocked)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PointF[] shield = [new(16, 2), new(28, 7), new(26, 21), new(16, 30), new(6, 21), new(4, 7)];
        using var brush = new SolidBrush(isLocked ? Color.SlateGray : Color.MediumAquamarine);
        g.FillPolygon(brush, shield);
        using var pen = new Pen(Color.FromArgb(30, 38, 46), 2.8f);
        if (isLocked) { g.DrawArc(pen, 12, 10, 8, 10, 180, 180); g.DrawRectangle(pen, 11, 15, 10, 7); }
        else g.DrawLines(pen, [new PointF(10, 16), new PointF(14, 20), new PointF(22, 11)]);
        var handle = bmp.GetHicon();
        try { using var borrowed = Icon.FromHandle(handle); return (Icon)borrowed.Clone(); }
        finally { NativeMethods.DestroyIcon(handle); }
    }
    public void Dispose() { tray.Visible = false; tray.Dispose(); menu.Dispose(); locked.Dispose(); unlocked.Dispose(); }
}
