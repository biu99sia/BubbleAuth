using System.Security.Cryptography;
using System.Windows.Threading;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;
using BubbleAuth.App.Security;
using BubbleAuth.Core.Security;

namespace BubbleAuth.App.UI;

public partial class UnlockWindow : Window
{
    private App Host => App.Instance;
    private readonly bool setup;
    private readonly DispatcherTimer cooldown = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool busy, closed, cooldownShown;
    private VaultAuthMode savedMode;
    private VaultAuthMode Mode => !setup ? savedMode : WindowsOnly.IsChecked == true ? VaultAuthMode.WindowsAuth :
        Custom.IsChecked == true ? VaultAuthMode.CustomPassword : VaultAuthMode.CustomPasswordWithWindowsHello;

    internal UnlockWindow()
    {
        InitializeComponent();
        Host.Protect(this);
        setup = !Host.Vault.VaultExists;
        Choices.Visibility = ConfirmPanel.Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        Hybrid.Checked += (_, _) => LayoutMode();
        Custom.Checked += (_, _) => LayoutMode();
        WindowsOnly.Checked += (_, _) => LayoutMode();
        cooldown.Tick += (_, _) => UpdateCooldown();
        Host.LanguageChanged += ApplyLanguage;
        ApplyLanguage();
        Closed += (_, _) => { closed = true; Host.LanguageChanged -= ApplyLanguage; cooldown.Stop(); Password.Clear(); Confirm.Clear(); };
        Loaded += async (_, _) =>
        {
            try
            {
                if (!setup) savedMode = Host.Vault.AuthMode;
                LayoutMode();
                cooldown.Start();
                if (!setup && Mode != VaultAuthMode.CustomPassword) await Authenticate(true);
            }
            catch (Exception ex) { Status.Text = ex.Message; Submit.IsEnabled = Verify.IsEnabled = false; }
        };
    }

    private void ApplyLanguage()
    {
        if (closed) return;
        LangToggle.Content = AppStrings.IsEnglish ? "中文" : "EN";
        Title = Heading.Text = setup ? AppStrings.T("创建本地保险库", "Create Local Vault") : AppStrings.T("解锁保险库", "Unlock Vault");
        Submit.Content = setup ? AppStrings.T("创建保险库", "Create Vault") : AppStrings.T("使用密码解锁", "Unlock with Password");
        Hybrid.Content = AppStrings.T("混合模式：自定义密码 + Windows Hello 快捷解锁", "Hybrid: Custom Password + Windows Hello");
        WindowsOnly.Content = AppStrings.T("仅 Windows 系统认证（指纹 / PIN / 开机密码）", "Windows Auth Only (Fingerprint / PIN / Password)");
        Custom.Content = AppStrings.T("仅自定义密码", "Custom Password Only");
        Verify.Content = AppStrings.T("Windows Hello / 指纹 / 开机密码", "Windows Hello / Fingerprint / Password");
        PasswordLabel.Text = AppStrings.T("自定义密码", "Custom Password");
        ConfirmLabel.Text = AppStrings.T("确认自定义密码", "Confirm Password");
        UpdateCooldown();
    }

    private void LanguageClick(object sender, RoutedEventArgs e) => Host.SetLanguage(AppStrings.IsEnglish ? "zh" : "en");

    private void LayoutMode()
    {
        bool password = Mode != VaultAuthMode.WindowsAuth;
        PasswordPanel.Visibility = password ? Visibility.Visible : Visibility.Collapsed;
        Submit.Visibility = password || setup ? Visibility.Visible : Visibility.Collapsed;
        Verify.Visibility = !setup && Mode != VaultAuthMode.CustomPassword ? Visibility.Visible : Visibility.Collapsed;
        if (password) Password.Focus();
        UpdateCooldown();
    }
    private void UpdateCooldown()
    {
        long seconds = (Host.CooldownUntil - Environment.TickCount64 + 999) / 1000;
        if (!setup && seconds > 0)
        {
            Submit.IsEnabled = false;
            cooldownShown = true;
            Status.Text = AppStrings.T($"请在 {seconds} 秒后重试密码。", $"Try password again in {seconds}s.");
        }
        else
        {
            Submit.IsEnabled = !busy;
            if (cooldownShown) { cooldownShown = false; Status.Text = ""; }
        }
    }
    private async void WindowsClick(object sender, RoutedEventArgs e) => await Authenticate(true);
    private async void SubmitClick(object sender, RoutedEventArgs e) => await Authenticate(false);

    private async Task Authenticate(bool windows)
    {
        if (busy || closed || (!setup && !windows && Environment.TickCount64 < Host.CooldownUntil)) return;
        busy = true;
        IsEnabled = false;
        try
        {
            var mode = Mode;
            if (setup && mode != VaultAuthMode.WindowsAuth && (Password.Password.Length == 0 || Password.Password != Confirm.Password))
            { cooldownShown = false; Status.Text = AppStrings.T("请输入密码，并确保两次输入一致。", "Enter a password and make sure both fields match."); return; }
            if (windows || setup && mode != VaultAuthMode.CustomPassword)
            {
                bool ok = await WindowsAuthService.VerifyUserAsync(MultiMonitorHelper.Handle(this),
                    AppStrings.T("请验证身份以访问 BubbleAuth 保险库", "Verify your identity to access BubbleAuth"));
                if (closed) return;
                if (!ok) { cooldownShown = false; Status.Text = AppStrings.T("Windows 身份验证未完成。", "Windows verification was cancelled or failed."); return; }
            }
            if (setup) Host.Vault.InitializeVault(mode, mode == VaultAuthMode.WindowsAuth ? null : Password.Password);
            else if (windows) Host.Vault.UnlockWithDpapi();
            else Host.Vault.UnlockWithPassword(Password.Password);
            Host.PasswordFailures = 0;
            Host.CooldownUntil = 0;
            Close();
        }
        catch (CryptographicException) when (!setup && !windows)
        {
            Password.Clear();
            cooldownShown = false;
            Status.Text = AppStrings.T("密码错误或保险库验证失败。", "Incorrect password or vault authentication failed.");
            if (++Host.PasswordFailures >= 5) { Host.PasswordFailures = 0; Host.CooldownUntil = Environment.TickCount64 + 15000; }
        }
        catch (Exception ex) { if (!closed) { cooldownShown = false; Status.Text = AppStrings.T("无法完成验证。", "Verification failed. ") + ex.Message; } }
        finally
        {
            busy = false;
            if (!closed)
            {
                IsEnabled = true;
                UpdateCooldown();
                if (!Host.Vault.IsUnlocked && Mode != VaultAuthMode.WindowsAuth)
                {
                    Activate();
                    Password.Focus();
                }
            }
        }
    }
}
