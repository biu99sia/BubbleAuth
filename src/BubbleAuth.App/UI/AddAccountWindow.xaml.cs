using Microsoft.Win32;
using System.Security.Cryptography;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BubbleAuth.App.Localization;
using BubbleAuth.App.Services;
using BubbleAuth.Core.Security;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.App.UI;

public partial class AddAccountWindow : Window
{
    private App Host => App.Instance;
    private OtpAccount? editing;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool ready;
    internal AddAccountWindow(OtpAccount? edit)
    {
        InitializeComponent();
        Host.Protect(this);
        CommandManager.AddPreviewExecutedHandler(Input, (_, e) =>
        {
            if (e.Command == ApplicationCommands.Copy || e.Command == ApplicationCommands.Cut)
                e.Handled = true;
        });
        DataObject.AddCopyingHandler(Input, (_, e) => e.CancelCommand());
        editing = edit;
        if (edit != null)
        {
            Sources.Visibility = Visibility.Collapsed;
            Input.Text = edit.SecretBase32; Issuer.Text = edit.Issuer; AccountName.Text = edit.AccountName;
        }
        Host.LanguageChanged += ApplyLanguage;
        ApplyLanguage();
        ready = true;
        ParseInput();
        timer.Tick += (_, _) => UpdatePreview();
        timer.Start();
        PreviewKeyDown += (_, e) =>
        {
            if (editing == null && e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && Clipboard.ContainsImage())
            { e.Handled = true; PasteClick(this, e); }
        };
        Closed += (_, _) => { ready = false; Host.LanguageChanged -= ApplyLanguage; timer.Stop(); Input.Clear(); Checklist.Children.Clear(); Preview.Text = ""; editing = null; };
    }

    private void ApplyLanguage()
    {
        if (!IsInitialized) return;
        if (editing != null)
        {
            Heading.Text = Title = AppStrings.T("编辑账号", "Edit Account");
            Submit.Content = AppStrings.T("保存修改", "Save Changes");
        }
        else
        {
            Heading.Text = Title = AppStrings.T("添加账号", "Add Account");
            Submit.Content = AppStrings.T("添加所选账号", "Add Selected");
        }
        SnipBtn.Content = AppStrings.T("屏幕框选扫二维码", "Snip QR from Screen");
        PasteBtn.Content = AppStrings.T("粘贴图片", "Paste Image");
        BrowseBtn.Content = AppStrings.T("选择图片…", "Browse Image...");
        InputLabel.Text = AppStrings.T("Base32 密钥或 otpauth / 迁移链接", "Base32 secret or otpauth / migration URI");
        IssuerLabel.Text = AppStrings.T("服务商", "Issuer");
        AccountLabel.Text = AppStrings.T("账号", "Account");
        foreach (var box in Checklist.Children.OfType<CheckBox>())
            if (box.Tag is OtpAccount a)
                box.Content = $"{a.Issuer}  {a.AccountName}" + (box.IsEnabled ? "" : AppStrings.T("  ·  重复账号", "  ·  Duplicate"));
    }
    private void InputChanged(object sender, TextChangedEventArgs e) { if (ready) ParseInput(); }
    private void ParseInput()
    {
        try
        {
            var text = Input.Text.Trim();
            bool uri = text.StartsWith("otpauth", StringComparison.OrdinalIgnoreCase);
            Labels.Visibility = uri ? Visibility.Collapsed : Visibility.Visible;
            if (text.Length == 0) { ShowResult(new([], [])); return; }
            if (uri) { ShowResult(QrCodeScannerService.Parse(text)); return; }
            var bytes = Base32Codec.Decode(text);
            string secret;
            try { secret = Base32Codec.Encode(bytes, false); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            var account = (editing ?? new OtpAccount { SecretBase32 = secret }) with { Issuer = Issuer.Text.Trim(), AccountName = AccountName.Text.Trim(), SecretBase32 = secret };
            ShowResult(new([account], []));
        }
        catch (Exception ex) { Invalid(ex); }
    }
    private void Invalid(Exception ex)
    {
        ShowResult(new([], []));
        Status.Text = AppStrings.T("无法读取账号。", "Could not read account. ") + ex.Message;
    }
    private void ShowResult(MigrationResult result)
    {
        Checklist.Children.Clear();
        var existing = Host.Vault.Accounts.Where(a => a.Id != editing?.Id).ToList();
        foreach (var a in result.Accounts)
        {
            bool duplicate = existing.Any(b => b.SecretBase32 == a.SecretBase32 &&
                string.Equals(b.Issuer.Trim(), a.Issuer.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(b.AccountName.Trim(), a.AccountName.Trim(), StringComparison.OrdinalIgnoreCase));
            var box = new CheckBox { Tag = a, IsChecked = !duplicate, IsEnabled = !duplicate,
                Content = $"{a.Issuer}  {a.AccountName}" + (duplicate ? AppStrings.T("  ·  重复账号", "  ·  Duplicate") : "") };
            box.Checked += (_, _) => UpdatePreview();
            box.Unchecked += (_, _) => UpdatePreview();
            Checklist.Children.Add(box);
            existing.Add(a);
        }
        Status.Text = string.Join(Environment.NewLine, result.Warnings);
        UpdatePreview();
    }
    private OtpAccount[] Selected() => Checklist.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (OtpAccount)c.Tag).ToArray();
    private void UpdatePreview()
    {
        var selected = Selected();
        Submit.IsEnabled = editing == null ? selected.Length > 0 : selected.Length == 1;
        Preview.Text = selected.Length == 0 ? "" : TotpGenerator.GenerateCode(selected[0], DateTimeOffset.UtcNow).FormattedCode;
    }
    private void ImageResult(Func<MigrationResult> decode)
    {
        try
        {
            var result = decode();
            Input.Clear();
            Labels.Visibility = Visibility.Collapsed;
            ShowResult(result);
        }
        catch (Exception ex) { Invalid(ex); }
    }
    private void PasteClick(object sender, RoutedEventArgs e) =>
        ImageResult(() => QrCodeScannerService.Decode(Clipboard.GetImage() ?? throw new FormatException(AppStrings.T("剪贴板中没有图片。", "No image found in clipboard."))));
    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = AppStrings.T("二维码图片|*.png;*.jpg;*.jpeg;*.bmp", "QR Code Images|*.png;*.jpg;*.jpeg;*.bmp") };
        if (dlg.ShowDialog(this) == true && ready) ImageResult(() => QrCodeScannerService.Decode(dlg.FileName));
    }
    private async void SnipClick(object sender, RoutedEventArgs e)
    {
        Host.Bubble.HideFlyout();
        // Hiding a modal WPF window ends ShowDialog. Keep the modal owner alive but fully transparent while capturing.
        Opacity = 0;
        IsHitTestVisible = false;
        try
        {
            await Task.Delay(160);
            if (!ready) return;
            var snip = new ScreenSnipWindow { Owner = this };
            snip.ShowDialog();
            using var bitmap = snip.Crop;
            if (bitmap != null && ready) ImageResult(() => QrCodeScannerService.Decode(bitmap));
        }
        catch (Exception ex) { if (ready) Invalid(ex); }
        finally { if (ready) { Opacity = 1; IsHitTestVisible = true; Activate(); } }
    }
    private void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = Selected();
            if (editing != null) Host.Vault.UpdateAccount(selected.Single() with { Id = editing.Id, CreatedUtc = editing.CreatedUtc });
            else Host.Vault.AddAccounts(selected);
            Close();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
