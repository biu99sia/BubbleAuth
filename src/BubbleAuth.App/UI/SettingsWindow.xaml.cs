using System.Windows.Controls;
using Microsoft.Win32;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;
using BubbleAuth.App.Security;
using BubbleAuth.App.Services;
using BubbleAuth.Core.Security;

namespace BubbleAuth.App.UI;

public partial class SettingsWindow : Window
{
    private App Host => App.Instance;
    private readonly List<int> minutes = [0, 5, 15, 30];
    private static readonly VaultAuthMode[] Modes = [VaultAuthMode.CustomPasswordWithWindowsHello, VaultAuthMode.WindowsAuth, VaultAuthMode.CustomPassword];
    private bool ready;
    internal SettingsWindow()
    {
        InitializeComponent();
        Host.Protect(this);
        var s = Host.Settings;
        OpacitySlider.Value = s.BubbleOpacity;
        Delay.Text = s.HoverExpandDelayMs.ToString(); Grace.Text = s.HoverCollapseGraceMs.ToString();
        Capture.IsChecked = s.CaptureProtectionEnabled; SessionLock.IsChecked = s.LockOnSessionSwitch;
        Prompt.IsChecked = s.PromptUnlockOnLaunch; AutoStart.IsChecked = AutoStartService.IsEnabled();
        if (!minutes.Contains(s.IdleAutoLockMinutes)) minutes.Add(s.IdleAutoLockMinutes);
        ClearSeconds.Text = s.ClipboardClearSeconds.ToString();
        Mode.SelectedIndex = Array.IndexOf(Modes, Host.Vault.AuthMode);
        Mode.SelectionChanged += (_, _) => ModeFields();
        ModeFields();
        Host.LanguageChanged += OnHostLanguageChanged;
        ApplyLanguage();
        ready = true;
        Closed += (_, _) => { ready = false; Host.LanguageChanged -= OnHostLanguageChanged; ClearPasswords(); BackupPassword.Clear(); BackupConfirm.Clear(); Pins.Children.Clear(); };
    }

    private void OnHostLanguageChanged()
    {
        if (IsInitialized) ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        bool wasReady = ready;
        ready = false;
        try
        {
            Title = TitleText.Text = AppStrings.T("设置", "Settings");
            BubbleTab.Header = AppStrings.T("气泡与外显", "Bubble & Pins");
            SecurityTab.Header = AppStrings.T("安全与锁定", "Security & Lock");
            BackupTab.Header = AppStrings.T("备份与恢复", "Backup & Restore");
            LanguageLabel.Text = AppStrings.T("界面语言 / Language", "Language / 界面语言");
            FollowSystemItem.Content = AppStrings.T("跟随系统（默认英文）", "Follow System (Default English)");
            LanguageBox.SelectedIndex = Host.Settings.Language switch { "en" => 1, "zh" => 2, _ => 0 };

            PinsLabel.Text = AppStrings.T("外显账号 · 最多 3 个，留空显示圆形气泡", "Pinned accounts · Up to 3 (leave empty for circular bubble)");
            OpacityLabel.Text = AppStrings.T("气泡不透明度", "Bubble opacity");
            DelayLabel.Text = AppStrings.T("悬停展开延迟（毫秒）", "Hover expand delay (ms)");
            GraceLabel.Text = AppStrings.T("移出收起延迟（毫秒）", "Hover collapse grace (ms)");
            DelaySaveBtn.Content = AppStrings.T("保存延迟", "Save Delays");
            ResetBtn.Content = AppStrings.T("重置气泡到主屏", "Reset Bubble to Primary");

            Capture.Content = AppStrings.T("防截屏 / 防投屏保护", "Screen capture & screen-share protection");
            CaptureHint.Text = AppStrings.T("请启用此选项，让支持的 Windows 捕获工具排除本应用窗口。", "Keep enabled so supported Windows capture tools exclude BubbleAuth windows.");
            SessionLock.Content = AppStrings.T("Windows 锁屏或会话断开时立即上锁", "Lock immediately on Windows lock screen or disconnect");
            Prompt.Content = AppStrings.T("启动时提示解锁", "Prompt unlock on launch");
            AutoStart.Content = AppStrings.T("登录 Windows 后自动启动", "Start automatically with Windows");
            IdleLabel.Text = AppStrings.T("空闲自动上锁 · 根据系统最后一次键鼠输入计时", "Idle auto-lock · Based on last keyboard/mouse input");
            Idle.Items.Clear();
            foreach (int m in minutes)
                Idle.Items.Add(new ComboBoxItem { Content = m == 0 ? AppStrings.T("关闭", "Off") : AppStrings.T($"{m} 分钟", $"{m} min") });
            Idle.SelectedIndex = Math.Max(0, minutes.IndexOf(Host.Settings.IdleAutoLockMinutes));

            ClearLabel.Text = AppStrings.T("剪贴板自动清除（秒）", "Clipboard auto-clear (seconds)");
            ClearSaveBtn.Content = AppStrings.T("保存", "Save");
            ModeLabel.Text = AppStrings.T("认证模式", "Authentication mode");
            ModeHybridItem.Content = AppStrings.T("混合模式：自定义密码 + Windows Hello", "Hybrid: Custom Password + Windows Hello");
            ModeWindowsItem.Content = AppStrings.T("仅 Windows 系统认证", "Windows Auth Only");
            ModeCustomItem.Content = AppStrings.T("仅自定义密码", "Custom Password Only");
            CurrentPwdLabel.Text = AppStrings.T("当前自定义密码", "Current custom password");
            NewPwdLabel.Text = AppStrings.T("新自定义密码", "New custom password");
            ConfirmPwdLabel.Text = AppStrings.T("确认新密码", "Confirm new password");
            ModeSwitchBtn.Content = AppStrings.T("切换认证模式", "Switch Auth Mode");
            ChangePassword.Content = AppStrings.T("修改自定义密码", "Change Password");

            BackupPwdLabel.Text = AppStrings.T("备份密码", "Backup password");
            BackupConfirmLabel.Text = AppStrings.T("确认备份密码（导出时需要）", "Confirm backup password (for export)");
            ExportBtn.Content = AppStrings.T("导出加密 .bauth 备份…", "Export Encrypted .bauth Backup...");
            RestoreLabel.Text = AppStrings.T("恢复方式", "Restore mode");
            Merge.Content = AppStrings.T("合并 · 跳过重复账号", "Merge · Skip duplicates");
            Replace.Content = AppStrings.T("覆盖 · 替换当前全部账号", "Replace · Overwrite all existing accounts");
            ImportBtn.Content = AppStrings.T("导入加密 .bauth 备份…", "Import Encrypted .bauth Backup...");
            PinList();
        }
        finally { ready = wasReady; }
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        Host.SetLanguage(LanguageBox.SelectedIndex switch { 1 => "en", 2 => "zh", _ => "auto" });
    }

    private void PinList()
    {
        Pins.Children.Clear();
        var pins = Host.Settings.PinnedAccountIds.ToList();
        foreach (var account in Host.Vault.Accounts.OrderBy(a => pins.Contains(a.Id) ? pins.IndexOf(a.Id) : 4))
        {
            int index = pins.IndexOf(account.Id);
            var row = new DockPanel();
            void Arrow(string title, int step)
            {
                var b = new Button { Content = title, Padding = new(6, 1, 6, 1), IsEnabled = index >= 0 && index + step >= 0 && index + step < pins.Count };
                DockPanel.SetDock(b, Dock.Right); row.Children.Add(b);
                b.Click += (_, _) =>
                {
                    (pins[index], pins[index + step]) = (pins[index + step], pins[index]);
                    Host.Settings.PinnedAccountIds = pins; Host.SaveSettings(); Host.Refresh(); PinList();
                };
            }
            Arrow("↓", 1); Arrow("↑", -1);
            var box = new CheckBox { Content = $"{account.Issuer}  {account.AccountName}", IsChecked = index >= 0 };
            box.Click += (_, _) => { Status.Text = Host.TogglePin(account.Id) ? "" : AppStrings.T("最多外显 3 个账号。", "You can pin up to 3 accounts."); PinList(); };
            row.Children.Add(box); Pins.Children.Add(row);
        }
    }
    private void ModeFields()
    {
        bool oldPassword = Host.Vault.AuthMode != VaultAuthMode.WindowsAuth;
        CurrentPanel.Visibility = oldPassword ? Visibility.Visible : Visibility.Collapsed;
        ChangePassword.Visibility = oldPassword && Modes[Mode.SelectedIndex] == Host.Vault.AuthMode ? Visibility.Visible : Visibility.Collapsed;
        NewPanel.Visibility = Modes[Mode.SelectedIndex] == VaultAuthMode.WindowsAuth ? Visibility.Collapsed : Visibility.Visible;
    }
    private void ClearPasswords() { CurrentPassword.Clear(); NewPassword.Clear(); ConfirmPassword.Clear(); }
    private void OpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        Host.Settings.BubbleOpacity = OpacitySlider.Value; Host.Bubble.Opacity = Host.Settings.BubbleOpacity; Host.SaveSettings();
    }
    private void DelayClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Delay.Text, out int delay) || !int.TryParse(Grace.Text, out int grace) || delay is < 0 or > 5000 || grace is < 50 or > 5000)
        { Status.Text = AppStrings.T("展开延迟需为 0～5000 ms，收起宽限需为 50～5000 ms。", "Expand delay must be 0–5000 ms and collapse grace 50–5000 ms."); return; }
        Host.Settings.HoverExpandDelayMs = delay; Host.Settings.HoverCollapseGraceMs = grace;
        Host.SaveSettings(); Status.Text = AppStrings.T("延迟已保存。", "Delays saved.");
    }
    private void ResetClick(object sender, RoutedEventArgs e) => Host.Bubble.ResetPosition();
    private void CaptureClick(object sender, RoutedEventArgs e)
    {
        bool enabled = Capture.IsChecked == true;
        try
        {
            foreach (Window w in Host.Windows) WindowCaptureProtection.Apply(w, enabled);
            Host.Settings.CaptureProtectionEnabled = enabled;
            Host.SaveSettings();
            Status.Text = AppStrings.T("窗口捕获保护已更新。", "Window capture protection updated.");
        }
        catch (Exception ex)
        {
            Capture.IsChecked = Host.Settings.CaptureProtectionEnabled;
            foreach (Window w in Host.Windows)
                try { WindowCaptureProtection.Apply(w, Host.Settings.CaptureProtectionEnabled); } catch (System.ComponentModel.Win32Exception) { }
            Status.Text = ex.Message;
        }
    }
    private void SecurityChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || Idle.SelectedIndex < 0 || Idle.SelectedIndex >= minutes.Count) return;
        Host.Settings.LockOnSessionSwitch = SessionLock.IsChecked == true;
        Host.Settings.PromptUnlockOnLaunch = Prompt.IsChecked == true;
        Host.Settings.IdleAutoLockMinutes = minutes[Idle.SelectedIndex]; Host.SaveSettings();
    }
    private void AutoStartClick(object sender, RoutedEventArgs e)
    {
        try { AutoStartService.SetEnabled(AutoStart.IsChecked == true); Host.Settings.AutoStartEnabled = AutoStartService.IsEnabled(); Host.SaveSettings(); }
        catch (Exception ex) { AutoStart.IsChecked = AutoStartService.IsEnabled(); Status.Text = ex.Message; }
    }
    private void ClipboardClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(ClearSeconds.Text, out int value) || value is < 1 or > 3600)
        { Status.Text = AppStrings.T("请输入 1～3600 之间的秒数。", "Enter a value between 1 and 3600 seconds."); return; }
        Host.Settings.ClipboardClearSeconds = value; Host.SaveSettings(); Status.Text = AppStrings.T("剪贴板设置已保存。", "Clipboard setting saved.");
    }
    private bool NewPasswordValid() => NewPassword.Password.Length > 0 && NewPassword.Password == ConfirmPassword.Password;
    private async void ModeClick(object sender, RoutedEventArgs e)
    {
        var oldMode = Host.Vault.AuthMode;
        var newMode = Modes[Mode.SelectedIndex];
        if (oldMode == newMode) { Status.Text = AppStrings.T("当前已使用此模式。", "Already using this authentication mode."); return; }
        if (newMode != VaultAuthMode.WindowsAuth && !NewPasswordValid()) { Status.Text = AppStrings.T("请输入并确认新密码。", "Enter and confirm the new password."); return; }
        IsEnabled = false;
        try
        {
            if (oldMode == VaultAuthMode.CustomPassword || oldMode == VaultAuthMode.CustomPasswordWithWindowsHello && CurrentPassword.Password.Length > 0)
                Host.Vault.VerifyCurrentPassword(CurrentPassword.Password);
            if (oldMode == VaultAuthMode.WindowsAuth || newMode != VaultAuthMode.CustomPassword || oldMode == VaultAuthMode.CustomPasswordWithWindowsHello && CurrentPassword.Password.Length == 0)
            {
                bool verified = await WindowsAuthService.VerifyUserAsync(MultiMonitorHelper.Handle(this),
                    AppStrings.T("请验证身份以更改认证模式", "Verify your identity to change authentication mode"));
                if (!ready) return;
                if (!verified) { Status.Text = AppStrings.T("Windows 身份验证未完成。", "Windows verification was cancelled or failed."); return; }
            }
            Host.Vault.ChangeAuthMode(newMode, newMode == VaultAuthMode.WindowsAuth ? null : NewPassword.Password);
            ClearPasswords(); ModeFields(); Status.Text = AppStrings.T("认证模式已更新。", "Authentication mode updated.");
        }
        catch (Exception ex) { if (ready) Status.Text = AppStrings.T("无法切换模式。", "Could not switch mode. ") + ex.Message; }
        finally { if (ready) IsEnabled = true; }
    }
    private void PasswordClick(object sender, RoutedEventArgs e)
    {
        if (!NewPasswordValid()) { Status.Text = AppStrings.T("请输入并确认新密码。", "Enter and confirm the new password."); return; }
        try { Host.Vault.ChangeCustomPassword(CurrentPassword.Password, NewPassword.Password); ClearPasswords(); Status.Text = AppStrings.T("密码已更改。", "Password updated."); }
        catch (Exception ex) { Status.Text = AppStrings.T("无法更改密码。", "Could not update password. ") + ex.Message; }
    }
    private void ExportClick(object sender, RoutedEventArgs e)
    {
        if (BackupPassword.Password.Length == 0 || BackupPassword.Password != BackupConfirm.Password)
        { Status.Text = AppStrings.T("请输入并确认备份密码。", "Enter and confirm the backup password."); return; }
        var dlg = new SaveFileDialog { Filter = AppStrings.T("BubbleAuth 加密备份|*.bauth", "BubbleAuth Encrypted Backup|*.bauth"), DefaultExt = ".bauth", FileName = "BubbleAuth-backup.bauth" };
        if (dlg.ShowDialog(this) != true || !ready) return;
        string liveVault = Path.Combine(App.DataDirectory, "vault.bauth");
        if (Path.GetFullPath(dlg.FileName).Equals(liveVault, StringComparison.OrdinalIgnoreCase))
        { Status.Text = AppStrings.T("请选择其他位置，避免覆盖正在使用的保险库。", "Choose another location so you do not overwrite the active vault."); return; }
        string temp = dlg.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, Host.Vault.ExportEncryptedBackup(BackupPassword.Password));
            File.Move(temp, dlg.FileName, true);
            BackupPassword.Clear(); BackupConfirm.Clear(); Status.Text = AppStrings.T("加密备份已导出。", "Encrypted backup exported.");
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { File.Delete(temp); }
    }
    private void ImportClick(object sender, RoutedEventArgs e)
    {
        if (BackupPassword.Password.Length == 0) { Status.Text = AppStrings.T("请输入备份密码。", "Enter the backup password."); return; }
        var dlg = new OpenFileDialog { Filter = AppStrings.T("BubbleAuth 加密备份|*.bauth", "BubbleAuth Encrypted Backup|*.bauth") };
        if (dlg.ShowDialog(this) != true || !ready) return;
        bool replace = Replace.IsChecked == true;
        if (replace && MessageBox.Show(this, AppStrings.T("覆盖当前保险库中的全部账号？", "Replace all existing accounts in the current vault?"),
            AppStrings.T("恢复备份", "Restore Backup"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (!ready) return;
        try
        {
            var result = Host.Vault.ImportEncryptedBackup(File.ReadAllBytes(dlg.FileName), BackupPassword.Password, replace);
            var ids = Host.Vault.Accounts.Select(a => a.Id).ToHashSet();
            Host.Settings.PinnedAccountIds = Host.Settings.PinnedAccountIds.Where(ids.Contains).ToArray();
            Host.SaveSettings(); Host.Refresh(); PinList(); BackupPassword.Clear(); BackupConfirm.Clear();
            Status.Text = AppStrings.T($"已导入 {result.Added} 个账号，跳过 {result.Skipped} 个重复账号。",
                $"Imported {result.Added} account(s), skipped {result.Skipped} duplicate(s).");
        }
        catch (Exception ex) { Status.Text = AppStrings.T("无法导入备份。", "Could not import backup. ") + ex.Message; }
    }
}
