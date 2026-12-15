using System.Text;
using BubbleAuth.Core.Security;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Tests;

public class TotpGeneratorTests
{
    public static TheoryData<long, OtpAlgorithm, string> AppendixB
    {
        get
        {
            var data = new TheoryData<long, OtpAlgorithm, string>();
            (long Timestamp, string Sha1, string Sha256, string Sha512)[] vectors =
            [
                (59, "94287082", "46119246", "90693936"),
                (1111111109, "07081804", "68084774", "25091201"),
                (1111111111, "14050471", "67062674", "99943326"),
                (1234567890, "89005924", "91819424", "93441116"),
                (2000000000, "69279037", "90698825", "38618901"),
                (20000000000, "65353130", "77737706", "47863826")
            ];
            foreach (var v in vectors)
            {
                data.Add(v.Timestamp, OtpAlgorithm.Sha1, v.Sha1);
                data.Add(v.Timestamp, OtpAlgorithm.Sha256, v.Sha256);
                data.Add(v.Timestamp, OtpAlgorithm.Sha512, v.Sha512);
            }
            return data;
        }
    }

    [Theory, MemberData(nameof(AppendixB))]
    public void MatchesRfc6238(long timestamp, OtpAlgorithm algorithm, string expected)
    {
        const string seed = "1234567890123456789012345678901234567890123456789012345678901234";
        int length = algorithm switch { OtpAlgorithm.Sha1 => 20, OtpAlgorithm.Sha256 => 32, _ => 64 };
        Assert.Equal(expected, TotpGenerator.GenerateTotp(Encoding.ASCII.GetBytes(seed[..length]),
            DateTimeOffset.FromUnixTimeSeconds(timestamp), algorithm, 8, 30));
    }

    [Fact]
    public void MatchesRfc4226()
    {
        string[] expected = ["755224", "287082", "359152", "969429", "338314",
            "254676", "287922", "162583", "399871", "520489"];
        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], TotpGenerator.GenerateHotp("12345678901234567890"u8, i, OtpAlgorithm.Sha1, 6));
    }

    [Fact]
    public void AccountResultTracksTimeAndNextPeriod()
    {
        var account = new OtpAccount { SecretBase32 = Base32Codec.Encode("12345678901234567890"u8), Period = 60 };
        var code = TotpGenerator.GenerateCode(account, DateTimeOffset.FromUnixTimeMilliseconds(59500));
        Assert.Equal("755224", code.Code);
        Assert.Equal("755 224", code.FormattedCode);
        Assert.Equal("287082", code.NextCode);
        Assert.Equal("287 082", code.FormattedNextCode);
        Assert.Equal(1, code.RemainingSeconds);
        Assert.Equal(60, code.PeriodSeconds);
        Assert.Equal(59.5 / 60, code.ProgressRatio, 10);
        var next = TotpGenerator.GenerateCode(account, DateTimeOffset.FromUnixTimeSeconds(60));
        Assert.Equal(code.NextCode, next.Code);
        Assert.Equal(60, next.RemainingSeconds);
        Assert.Equal(0, next.ProgressRatio);
    }
}
