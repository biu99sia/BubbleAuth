using System.Drawing;
using System.Windows.Media.Imaging;
using BubbleAuth.App.Localization;
using BubbleAuth.Core.Totp;
using ZXing;
using ZXing.Windows.Compatibility;

namespace BubbleAuth.App.Services;

internal static class QrCodeScannerService
{
    internal static MigrationResult Parse(string text) => text.StartsWith("otpauth-migration://", StringComparison.OrdinalIgnoreCase)
        ? GoogleMigrationParser.Parse(text) : new([OtpAuthUriParser.Parse(text)], []);

    internal static MigrationResult Decode(Bitmap bitmap)
    {
        var reader = new BarcodeReader { AutoRotate = true, Options = { TryHarder = true, PossibleFormats = [BarcodeFormat.QR_CODE] } };
        var result = reader.Decode(bitmap) ?? throw new System.FormatException(AppStrings.T("没有识别到二维码。", "No QR code detected."));
        return Parse(result.Text);
    }
    internal static MigrationResult Decode(string path)
    {
        using var bitmap = new Bitmap(path);
        return Decode(bitmap);
    }
    internal static MigrationResult Decode(BitmapSource source)
    {
        using var stream = new MemoryStream();
        var encoder = new BmpBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        encoder.Save(stream);
        stream.Position = 0;
        using var bitmap = new Bitmap(stream);
        return Decode(bitmap);
    }
}
