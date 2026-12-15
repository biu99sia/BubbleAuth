using System.Text;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Tests;

public class GoogleMigrationParserTests
{
    private static void Varint(List<byte> bytes, ulong value)
    {
        while (value >= 128) { bytes.Add((byte)(value | 128)); value >>= 7; }
        bytes.Add((byte)value);
    }

    private static void Bytes(List<byte> target, int field, byte[] value)
    {
        Varint(target, (uint)(field << 3 | 2));
        Varint(target, (uint)value.Length);
        target.AddRange(value);
    }

    private static byte[] Entry(string name, byte type = 2, byte algorithm = 2, byte digits = 2)
    {
        var bytes = new List<byte>();
        Bytes(bytes, 1, [0xff, 0xff, 0xfb]);
        Bytes(bytes, 2, Encoding.UTF8.GetBytes("Acme:" + name));
        Bytes(bytes, 3, "Acme"u8.ToArray());
        bytes.AddRange(new byte[] { 32, algorithm, 40, digits, 48, type, 56, 0xac, 0x02 });
        return bytes.ToArray();
    }

    private static string UriFor(byte[] data) =>
        "otpauth-migration://offline?data=" + Uri.EscapeDataString(Convert.ToBase64String(data));

    [Fact]
    public void ParsesSingleEntryWithMultiByteLengths()
    {
        string name = new('a', 150);
        var payload = new List<byte>();
        Bytes(payload, 1, Entry(name));
        var result = GoogleMigrationParser.Parse(UriFor(payload.ToArray()));
        var entry = Assert.Single(result.Accounts);
        Assert.Empty(result.Warnings);
        Assert.Equal((name, "Acme", OtpAlgorithm.Sha256, 8), (entry.AccountName, entry.Issuer, entry.Algorithm, entry.Digits));
        Assert.Equal(new byte[] { 255, 255, 251 }, Base32Codec.Decode(entry.SecretBase32));
    }

    [Fact]
    public void SkipsUnknownFieldsAndWarnsOnHotp()
    {
        var payload = new List<byte> { 0x78, 0x81, 0x01, 0x79, 0, 0, 0, 0, 0, 0, 0, 0, 0x7d, 0, 0, 0, 0 };
        Bytes(payload, 27, [1, 2, 3]);
        Bytes(payload, 1, Entry("first", algorithm: 1, digits: 1));
        Bytes(payload, 1, Entry("counter", type: 1));
        Bytes(payload, 1, Entry("last", algorithm: 3));
        var result = GoogleMigrationParser.Parse(UriFor(payload.ToArray()));
        Assert.Equal(new[] { "first", "last" }, result.Accounts.Select(a => a.AccountName));
        Assert.Equal((OtpAlgorithm.Sha1, 6), (result.Accounts[0].Algorithm, result.Accounts[0].Digits));
        Assert.Equal(OtpAlgorithm.Sha512, result.Accounts[1].Algorithm);
        Assert.Contains("HOTP", Assert.Single(result.Warnings));
    }

    [Theory]
    [InlineData("")]
    [InlineData("80")]
    [InlineData("0A070A")]
    [InlineData("0A023002")]
    [InlineData("00")]
    [InlineData("7B")]
    [InlineData("78FFFFFFFFFFFFFFFFFF02")]
    public void RejectsMalformedPayload(string hex) =>
        Assert.Throws<FormatException>(() => GoogleMigrationParser.Parse(UriFor(Convert.FromHexString(hex))));

    [Theory]
    [InlineData("otpauth-migration://offline?data=!")]
    [InlineData("otpauth-migration://offline?data=")]
    [InlineData("otpauth-migration://offline?unused=1")]
    [InlineData("otpauth://offline?data=AAAA")]
    public void RejectsInvalidUri(string uri) => Assert.Throws<FormatException>(() => GoogleMigrationParser.Parse(uri));
}
