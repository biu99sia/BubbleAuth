using System.Windows.Threading;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;
using BubbleAuth.App.Security;
using BubbleAuth.App.Services;
using BubbleAuth.App.UI;
using BubbleAuth.Core.Models;
using BubbleAuth.Core.Security;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.App;

public partial class App : Application
{
    internal static App Instance => (App)Current;
    private Mutex? mutex;
    private bool ownsMutex, cleaned, unlocking;
    private int lockGeneration;
    private EventWaitHandle? wake;
    private RegisteredWaitHandle? wait;
    private TrayIconManager? tray;
    private IdleMonitorService? idle;
    private AppSettingsStore store = null!;
    internal AppSettings Settings { get; private set; } = null!;
    internal VaultService Vault { get; private set; } = null!;
    internal SecureClipboardService ClipboardService { get; } = new();
    internal BubbleWindow Bubble { get; private set; } = null!;
    internal Window? Dialog { get; private set; }
    internal bool Exiting { get; private set; }
    internal int PasswordFailures { get; set; }
    internal long CooldownUntil { get; set; }
    internal event Action? LanguageChanged;
    internal event Action? CaptureProtectionChanged;
    internal static string DataDirectory => Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA")
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BubbleAuth");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true;
            if (Exiting) return;
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(Path.Combine(DataDirectory, "last-error.log"),
                    $"[{DateTimeOffset.UtcNow:O}] {ErrorReport.Format(ex.Exception)}");
            }
            catch { }
            try
            {
                MessageBox.Show(AppStrings.T("程序发生意外错误，即将退出。", "An unexpected error occurred. BubbleAuth will close.")
                    + $" (0x{ex.Exception.HResult:X8})", "BubbleAuth");
            }
            finally { Quit(); }
        };
        wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\BubbleAuth_WakeEvent");
        mutex = new Mutex(false, @"Local\BubbleAuth_SingleInstance_Mutex");
        try { ownsMutex = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { ownsMutex = true; }
        if (!ownsMutex) { wake.Set(); Shutdown(); return; }

        AppStrings.Set("auto");
        store = new(DataDirectory);
        try { Settings = store.Load(); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            MessageBox.Show(AppStrings.T("设置文件无法读取。将使用默认设置。", "Settings file could not be read. Using default settings."), "BubbleAuth");
            Settings = new();
        }
        AppStrings.Set(Settings.Language);
        Vault = new(DataDirectory, new WindowsDpapiProtector());
        idle = new(Dispatcher, Settings);
        idle.LockRequested += Lock;
        Bubble = new();
        MainWindow = Bubble;
        Bubble.Show();
        tray = new(this);
        wait = ThreadPool.RegisterWaitForSingleObject(wake, (_, _) =>
        {
            if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(() => Surface());
        }, null, Timeout.Infinite, false);
        if (!Vault.VaultExists || Settings.PromptUnlockOnLaunch) Dispatcher.BeginInvoke(Unlock);
    }

    internal void Protect(Window w)
    {
        w.SourceInitialized += (_, _) => WindowCaptureProtection.TryApply(w, Settings.CaptureProtectionEnabled);
    }

    internal void SetCaptureProtection(bool enabled)
    {
        if (Exiting) return;
        bool previous = Settings.CaptureProtectionEnabled;
        try
        {
            foreach (Window w in Windows) WindowCaptureProtection.Apply(w, enabled);
            Settings.CaptureProtectionEnabled = enabled;
            store.Save(Settings);
        }
        catch
        {
            Settings.CaptureProtectionEnabled = previous;
            foreach (Window w in Windows) WindowCaptureProtection.TryApply(w, previous);
            throw;
        }
        finally
        {
            tray?.Refresh();
            CaptureProtectionChanged?.Invoke();
        }
    }

    private static void BringToFront(Window w)
    {
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Topmost = true;
        w.Activate();
    }

    internal void Surface()
    {
        if (Exiting) return;
        if (Dialog != null) { BringToFront(Dialog); return; }
        if (unlocking) return;
        Bubble.Show();
        BringToFront(Bubble);
        if (Vault.IsUnlocked) Bubble.OpenFlyout(); else Unlock();
    }

    private void ShowDialog(Window window)
    {
        Bubble.HideFlyout();
        Dialog = window;
        window.Owner = Bubble;
        try { window.ShowDialog(); }
        finally { Dialog = null; if (!Exiting) Refresh(); }
    }

    private static async void ObserveOnDispatcher(Task task) => await task;

    internal void Unlock() => ObserveOnDispatcher(UnlockCoreAsync());

    private async Task UnlockCoreAsync()
    {
        if (Exiting) return;
        if (Dialog != null) { BringToFront(Dialog); return; }
        if (unlocking || Vault.IsUnlocked) return;

        bool directWindowsOnly = false;
        if (Vault.VaultExists)
        {
            try { directWindowsOnly = Vault.AuthMode == VaultAuthMode.WindowsAuth; }
            catch { directWindowsOnly = false; }
        }

        if (!directWindowsOnly)
        {
            ShowDialog(new UnlockWindow());
            return;
        }

        Bubble.HideFlyout();
        Bubble.Show();
        BringToFront(Bubble);
        nint ownerHwnd = MultiMonitorHelper.EnsureHandle(Bubble);
        int generation = lockGeneration;
        unlocking = true;
        try
        {
            bool ok = await WindowsAuthService.VerifyUserAsync(ownerHwnd,
                AppStrings.T("请验证身份以访问 BubbleAuth 保险库", "Verify your identity to access BubbleAuth"));
            if (Exiting || generation != lockGeneration || Vault.IsUnlocked || !ok) return;
            Vault.UnlockWithDpapi();
            PasswordFailures = 0;
            CooldownUntil = 0;
        }
        catch (Exception ex)
        {
            if (!Exiting)
                MessageBox.Show(Bubble, AppStrings.T("无法完成验证。", "Verification failed. ") + ex.Message, "BubbleAuth");
        }
        finally
        {
            unlocking = false;
            if (!Exiting) Refresh();
        }
    }

    internal void Add(OtpAccount? edit = null) => ObserveOnDispatcher(OpenAfterUnlockAsync(() => new AddAccountWindow(edit)));

    internal void ShowSettings() => ObserveOnDispatcher(OpenAfterUnlockAsync(() => new SettingsWindow()));

    private async Task OpenAfterUnlockAsync(Func<Window> createDialog)
    {
        if (Exiting) return;
        if (Dialog != null) { BringToFront(Dialog); return; }
        if (unlocking) return;
        if (!Vault.IsUnlocked) await UnlockCoreAsync();
        if (!Exiting && Dialog == null && !unlocking && Vault.IsUnlocked)
            ShowDialog(createDialog());
    }

    internal void Lock()
    {
        lockGeneration++;
        Vault.Lock();
        ClipboardService.ClearIfMatching();
        Bubble?.HideFlyout();
        foreach (var w in Windows.Cast<Window>().Where(w => w != Bubble).Reverse().ToArray())
            if (Windows.Cast<Window>().Contains(w)) w.Close();
        Refresh();
    }

    internal void Refresh()
    {
        Bubble?.Refresh();
        tray?.Refresh();
    }

    internal void SaveSettings()
    {
        store.Save(Settings);
        idle?.Refresh();
    }

    internal void SetLanguage(string language)
    {
        Settings.Language = language;
        AppStrings.Set(Settings.Language);
        SaveSettings();
        Refresh();
        LanguageChanged?.Invoke();
    }

    internal bool TogglePin(Guid id)
    {
        var ids = Settings.PinnedAccountIds.ToList();
        if (!ids.Remove(id))
        {
            if (ids.Count >= 3) return false;
            ids.Add(id);
        }
        Settings.PinnedAccountIds = ids;
        SaveSettings();
        Refresh();
        return true;
    }

    internal void Copy(OtpAccount account, bool next = false)
    {
        if (!Vault.IsUnlocked) return;
        var code = TotpGenerator.GenerateCode(account, DateTimeOffset.UtcNow);
        ClipboardService.Copy(next ? code.NextCode : code.Code, Settings.ClipboardClearSeconds);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        Cleanup();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    internal void Quit()
    {
        if (Exiting) return;
        Exiting = true;
        try { if (Vault != null) Lock(); }
        catch { /* A failing window must not prevent vault disposal or shutdown. */ }
        try { Cleanup(); }
        finally { Shutdown(); }
    }

    private void Cleanup()
    {
        if (cleaned) return;
        Exiting = cleaned = true;
        Vault?.Dispose();
        ClipboardService.Dispose();
        tray?.Dispose();
        idle?.Dispose();
        wait?.Unregister(null);
        wake?.Dispose();
        if (ownsMutex) mutex?.ReleaseMutex();
        mutex?.Dispose();
    }
}
