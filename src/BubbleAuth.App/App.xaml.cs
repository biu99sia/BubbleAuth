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
    private bool ownsMutex, cleaned;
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
    internal static string DataDirectory => Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA")
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BubbleAuth");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
        if (!Vault.VaultExists || Settings.PromptUnlockOnLaunch) Dispatcher.BeginInvoke(() => Unlock(true));
    }

    internal void Protect(Window w)
    {
        w.SourceInitialized += (_, _) => WindowCaptureProtection.Apply(w, Settings.CaptureProtectionEnabled);
    }

    internal void Surface()
    {
        if (Exiting) return;
        if (Dialog != null) { Dialog.Activate(); return; }
        Bubble.Show();
        Bubble.Activate();
        if (Vault.IsUnlocked) Bubble.OpenFlyout(); else Unlock(false);
    }

    private void ShowDialog(Window window)
    {
        Bubble.HideFlyout();
        Dialog = window;
        window.Owner = Bubble;
        try { window.ShowDialog(); }
        finally { Dialog = null; if (!Exiting) Refresh(); }
    }

    internal void Unlock(bool automatic)
    {
        if (Dialog != null) { Dialog.Activate(); return; }
        if (!Vault.IsUnlocked) ShowDialog(new UnlockWindow(automatic));
    }

    internal void Add(OtpAccount? edit = null)
    {
        if (Dialog != null) { Dialog.Activate(); return; }
        if (!Vault.IsUnlocked) Unlock(false);
        if (Vault.IsUnlocked) ShowDialog(new AddAccountWindow(edit));
    }

    internal void ShowSettings()
    {
        if (Dialog != null) { Dialog.Activate(); return; }
        if (!Vault.IsUnlocked) Unlock(false);
        if (Vault.IsUnlocked) ShowDialog(new SettingsWindow());
    }

    internal void Lock()
    {
        Vault.Lock();
        ClipboardService.ClearIfMatching();
        Bubble.HideFlyout();
        foreach (var w in Windows.Cast<Window>().Where(w => w != Bubble).Reverse().ToArray())
            if (Windows.Cast<Window>().Contains(w)) w.Close();
        Refresh();
    }

    internal void Refresh()
    {
        Bubble.Refresh();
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
        Exiting = true;
        if (Vault != null) Lock();
        Shutdown();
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
