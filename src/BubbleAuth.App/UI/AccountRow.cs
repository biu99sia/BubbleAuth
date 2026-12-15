using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using BubbleAuth.App.Localization;
using BubbleAuth.Core.Security;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.App.UI;

internal sealed class CountdownRing : FrameworkElement
{
    private double fraction;
    private Pen stroke = Normal;
    private static readonly Pen Normal = PenFor("#75DEC2"), Amber = PenFor("#F3B662"), Coral = PenFor("#FF827A"), Track = PenFor("#47545F");
    private static Pen PenFor(string color)
    {
        var pen = new Pen((Brush)new BrushConverter().ConvertFromString(color)!, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }
    internal void Update(DateTimeOffset now, int period)
    {
        double elapsed = (now.ToUnixTimeMilliseconds() % (period * 1000L)) / 1000d;
        double remaining = period - elapsed;
        stroke = remaining <= 4 ? Coral : remaining <= 7 ? Amber : Normal;
        fraction = Math.Clamp(remaining / period, 0.00001, 0.99999);
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var r = Math.Max(0, Math.Min(center.X, center.Y) - 1.3);
        dc.DrawEllipse(null, Track, center, r, r);
        if (r == 0) return;
        double angle = fraction * 2 * Math.PI;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new(center.X, center.Y - r), false, false);
            ctx.ArcTo(new(center.X + r * Math.Sin(angle), center.Y - r * Math.Cos(angle)), new(r, r), 0,
                fraction > .5, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, stroke, geo);
    }
}

internal sealed class AccountRow : Grid
{
    internal OtpAccount Account { get; }
    private readonly TextBlock code = new() { FontFamily = new("Consolas"), FontSize = 14, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center };
    private readonly TextBlock check = new() { Text = "✓", Foreground = Brushes.MediumAquamarine, FontWeight = FontWeights.Bold,
        HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Hidden };
    private readonly CountdownRing ring = new() { Width = 14, Height = 14 };
    private long counter = -1, flashUntil;
    internal Button? Star { get; }

    internal AccountRow(OtpAccount account, bool expanded, bool shortName = false)
    {
        Account = account;
        Height = expanded ? 49 : 24;
        Background = Brushes.Transparent;
        string name = account.Issuer.Length > 0 ? account.Issuer : account.AccountName;
        ToolTip = null;
        string[] colors = ["#416F6B", "#635677", "#4B6282", "#796149"];
        var badge = new Border { Width = expanded ? 22 : 16, Height = expanded ? 22 : 16, CornerRadius = new(12),
            Background = (Brush)new BrushConverter().ConvertFromString(colors[(uint)StringComparer.Ordinal.GetHashCode(name) % colors.Length])!,
            Child = new TextBlock { Text = name.Length == 0 ? "•" : StringInfo.GetNextTextElement(name), FontSize = expanded ? 12 : 10,
                HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeights.SemiBold } };
        Add(badge, GridLength.Auto);
        if (expanded || shortName)
        {
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(4, 0, 2, 0) };
            label.Children.Add(new TextBlock { Text = name, FontSize = expanded ? 12 : 9, TextTrimming = TextTrimming.CharacterEllipsis });
            if (expanded) label.Children.Add(new TextBlock { Text = account.AccountName, FontSize = 10, Opacity = .7, TextTrimming = TextTrimming.CharacterEllipsis });
            Add(label, new(1, GridUnitType.Star));
        }
        var digits = new Grid();
        digits.Children.Add(code);
        digits.Children.Add(check);
        Add(digits, expanded || shortName ? new(account.Digits == 8 ? 74 : 62) : new(1, GridUnitType.Star));
        Add(ring, new(18));
        if (expanded)
        {
            bool pinned = App.Instance.Settings.PinnedAccountIds.Contains(account.Id);
            Star = new Button { Content = pinned ? "★" : "☆", Width = 22, Height = 24, VerticalAlignment = VerticalAlignment.Center, Padding = new(0), Margin = new(1),
                Foreground = pinned ? (Brush)new BrushConverter().ConvertFromString("#75DEC2")! : Brushes.WhiteSmoke, ToolTip = AppStrings.T("外显到气泡 / 取消外显", "Pin / Unpin to bubble") };
            Add(Star, new(24));
        }
        Update(DateTimeOffset.UtcNow);
    }

    private void Add(UIElement element, GridLength width)
    {
        SetColumn(element, ColumnDefinitions.Count);
        ColumnDefinitions.Add(new() { Width = width });
        Children.Add(element);
    }
    internal void Update(DateTimeOffset now)
    {
        var next = now.ToUnixTimeSeconds() / Account.Period;
        if (next != counter) { code.Text = TotpGenerator.GenerateCode(Account, now).FormattedCode; counter = next; }
        ring.Update(now, Account.Period);
        bool flashing = Environment.TickCount64 < flashUntil;
        code.Opacity = flashing ? .13 : 1;
        check.Visibility = flashing ? Visibility.Visible : Visibility.Hidden;
    }
    internal void Copy(bool next = false)
    {
        try { App.Instance.Copy(Account, next); flashUntil = Environment.TickCount64 + 650; Update(DateTimeOffset.UtcNow); }
        catch (System.Runtime.InteropServices.ExternalException) { MessageBox.Show(AppStrings.T("剪贴板正忙，请重试。", "Clipboard is busy. Please try again."), "BubbleAuth"); }
    }
}
