using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BubbleAuth.App.Interop;
using BubbleAuth.App.Localization;

namespace BubbleAuth.App.UI;

public partial class FlyoutWindow : Window
{
    private App Host => App.Instance;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private long hintUntil;
    private bool menuOpen, confirming;
    internal bool MenuOpen => menuOpen || confirming;
    internal bool IsSearchFocused => Search.IsKeyboardFocusWithin;
    public FlyoutWindow()
    {
        InitializeComponent();
        Host.Protect(this);
        SourceInitialized += (_, _) => MultiMonitorHelper.ToolWindow(this);
        Opacity = 0;
        Loaded += (_, _) => { Position(); Opacity = 1; timer.Start(); };
        SizeChanged += (_, _) => { if (IsLoaded) Position(); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(() => { if (IsVisible) Position(); });
        MouseEnter += (_, _) => Host.Bubble.CancelCollapse();
        MouseLeave += (_, _) => Host.Bubble.ScheduleCollapse();
        Search.GotKeyboardFocus += (_, _) => Host.Bubble.CancelCollapse();
        Search.LostKeyboardFocus += (_, _) => Host.Bubble.ScheduleCollapse();
        timer.Tick += (_, _) =>
        {
            foreach (var row in List.Children.OfType<AccountRow>()) row.Update(DateTimeOffset.UtcNow);
            if (hintUntil != 0 && Environment.TickCount64 >= hintUntil) { Status.Text = ""; hintUntil = 0; }
        };
        Closed += (_, _) => { timer.Stop(); List.Children.Clear(); };
        Refresh();
    }
    private void Position() => MultiMonitorHelper.PlaceFlyout(Host.Bubble, this);
    private void FilterChanged(object sender, TextChangedEventArgs e) { if (IsInitialized) Refresh(); }

    internal void Refresh()
    {
        Title = AppStrings.T("账号", "Accounts");
        string searchLabel = AppStrings.T("搜索账号", "Search accounts");
        Placeholder.Text = searchLabel;
        System.Windows.Automation.AutomationProperties.SetName(Search, searchLabel);
        AddBtn.ToolTip = AppStrings.T("添加账号", "Add Account");
        LockBtn.ToolTip = AppStrings.T("立即锁定", "Lock Now");
        SettingsBtn.ToolTip = AppStrings.T("设置", "Settings");
        if (!Host.Vault.IsUnlocked) return;
        hintUntil = 0;
        List.Children.Clear();
        var accounts = Host.Vault.Accounts;
        Placeholder.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var account in accounts.Where(a => (a.Issuer + " " + a.AccountName).Contains(Search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
        {
            var row = new AccountRow(account, true);
            row.MouseLeftButtonUp += (_, e) => { if (!row.Star!.IsMouseOver) { row.Copy(); e.Handled = true; } };
            row.Star!.Click += (_, _) => Pin();
            void Pin()
            {
                if (!Host.TogglePin(account.Id))
                {
                    Status.Text = AppStrings.T("最多外显 3 个账号，请先取消一个。", "You can pin up to 3 accounts. Unpin one first.");
                    hintUntil = Environment.TickCount64 + 2500;
                }
            }
            var menu = new ContextMenu();
            void Item(string title, Action action)
            {
                var item = new MenuItem { Header = title };
                item.Click += (_, _) => action();
                menu.Items.Add(item);
            }
            Item(AppStrings.T("复制验证码", "Copy Code"), () => row.Copy());
            Item(AppStrings.T("复制下一组验证码", "Copy Next Code"), () => row.Copy(true));
            Item(Host.Settings.PinnedAccountIds.Contains(account.Id) ? AppStrings.T("取消外显", "Unpin from Bubble") : AppStrings.T("外显到气泡", "Pin to Bubble"), Pin);
            Item(AppStrings.T("编辑", "Edit"), () => Host.Add(account));
            Item(AppStrings.T("删除", "Delete"), () =>
            {
                confirming = true;
                MessageBoxResult answer;
                try { answer = MessageBox.Show(this, AppStrings.T("删除此账号？请确认已保留恢复方式。", "Delete this account? Make sure you still have a recovery backup."), AppStrings.T("删除账号", "Delete Account"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No); }
                finally { confirming = false; Host.Bubble.ScheduleCollapse(); }
                if (answer != MessageBoxResult.Yes || !Host.Vault.IsUnlocked) return;
                Host.Vault.DeleteAccount(account.Id);
                Host.Settings.PinnedAccountIds = Host.Settings.PinnedAccountIds.Where(id => id != account.Id).ToArray();
                Host.SaveSettings();
                Host.Refresh();
            });
            menu.Opened += (_, _) => { menuOpen = true; Host.Bubble.CancelCollapse(); };
            menu.Closed += (_, _) => { menuOpen = false; Host.Bubble.ScheduleCollapse(); };
            row.ContextMenu = menu;
            List.Children.Add(row);
        }
        Status.Text = List.Children.Count != 0 ? "" : accounts.Count == 0 ? AppStrings.T("尚无账号。点击 ＋ 添加。", "No accounts yet. Click + to add.") : AppStrings.T("没有匹配的账号", "No matching accounts");
    }
    private void AddClick(object sender, RoutedEventArgs e) => Host.Add();
    private void LockClick(object sender, RoutedEventArgs e) => Host.Lock();
    private void SettingsClick(object sender, RoutedEventArgs e) => Host.ShowSettings();
}
