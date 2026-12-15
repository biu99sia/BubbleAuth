using BubbleAuth.Core.Security;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Tests;

public class OtpAuthUriParserTests
{
    [Fact]
    public void DecodesLabelAndSuppliesDefaults()
    {
        var item = OtpAuthUriParser.Parse("otpauth://totp/Acme%20Lab%3Aalice%2Bqa%40example.com?secret=mzxw6");
        Assert.Equal("Acme Lab", item.Issuer);
        Assert.Equal("alice+qa@example.com", item.AccountName);
        Assert.Equal("MZXW6", item.SecretBase32);
        Assert.Equal((OtpAlgorithm.Sha1, 6, 30), (item.Algorithm, item.Digits, item.Period));
    }

    [Fact]
    public void RoundTripsEscapedIssuerAndPath()
    {
        var input = new OtpAccount { Issuer = "A&B / 測", AccountName = "bill+lab@a/b",
            SecretBase32 = "MY", Algorithm = OtpAlgorithm.Sha512, Digits = 8, Period = 60 };
        var result = OtpAuthUriParser.Parse(OtpAuthUriParser.Format(input));
        Assert.Equal(input, result with { Id = input.Id, CreatedUtc = input.CreatedUtc });
        Assert.Equal("Other", OtpAuthUriParser.Parse("otpauth://totp/user?secret=MY&issuer=Other").Issuer);
    }

    [Theory]
    [InlineData("https://totp/A?secret=MY")]
    [InlineData("otpauth://hotp/A?secret=MY")]
    [InlineData("otpauth://totp/A")]
    [InlineData("otpauth://totp/A?issuer=B")]
    [InlineData("otpauth://totp/A?secret=")]
    [InlineData("otpauth://totp/A?secret=Q!")]
    [InlineData("otpauth://totp/?secret=MY")]
    [InlineData("otpauth://totp/A?secret=MY&algorithm=MD5")]
    [InlineData("otpauth://totp/A?secret=MY&digits=7")]
    [InlineData("otpauth://totp/A?secret=MY&period=0")]
    [InlineData("otpauth://totp/A?secret=MY&secret=ME")]
    public void RejectsInvalidProvisioningUris(string input) =>
        Assert.Throws<FormatException>(() => OtpAuthUriParser.Parse(input));
}
