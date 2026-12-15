using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using BubbleAuth.Core.Security;

namespace BubbleAuth.Core.Totp;

public enum OtpAlgorithm { Sha1, Sha256, Sha512 }

public sealed record TotpCodeResult(string Code, string FormattedCode, string NextCode,
    string FormattedNextCode, int RemainingSeconds, int PeriodSeconds, double ProgressRatio);

public static class TotpGenerator
{
    public static TotpCodeResult GenerateCode(OtpAccount account, DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(account);
        long counter = Counter(utcNow, account.Period);
        byte[] bytes = Base32Codec.Decode(account.SecretCharacters);
        try
        {
            string code = GenerateHotp(bytes, counter, account.Algorithm, account.Digits);
            string next = GenerateHotp(bytes, counter + 1, account.Algorithm, account.Digits);
            long elapsedTicks = (utcNow - DateTimeOffset.UnixEpoch).Ticks %
                (account.Period * TimeSpan.TicksPerSecond);
            int remaining = account.Period - (int)(elapsedTicks / TimeSpan.TicksPerSecond);
            return new(code, Format(code), next, Format(next), remaining, account.Period,
                elapsedTicks / (double)(account.Period * TimeSpan.TicksPerSecond));
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private static string Format(string code) => code.Insert(code.Length / 2, " ");

    private static long Counter(DateTimeOffset now, int period)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(period);
        long seconds = now.ToUnixTimeSeconds();
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        return seconds / period;
    }

    public static string GenerateTotp(ReadOnlySpan<byte> secret, DateTimeOffset utcNow,
        OtpAlgorithm algorithm, int digits, int periodSeconds = 30) =>
        GenerateHotp(secret, Counter(utcNow, periodSeconds), algorithm, digits);

    public static string GenerateHotp(ReadOnlySpan<byte> secret, long counter, OtpAlgorithm algorithm, int digits)
    {
        if (secret.IsEmpty) throw new ArgumentException("A secret is required.", nameof(secret));
        ArgumentOutOfRangeException.ThrowIfNegative(counter);
        if (digits is not (6 or 8)) throw new ArgumentOutOfRangeException(nameof(digits));
        Span<byte> message = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(message, counter);
        Span<byte> digest = stackalloc byte[64];
        try
        {
            int length = algorithm switch
            {
                OtpAlgorithm.Sha1 => HMACSHA1.HashData(secret, message, digest),
                OtpAlgorithm.Sha256 => HMACSHA256.HashData(secret, message, digest),
                OtpAlgorithm.Sha512 => HMACSHA512.HashData(secret, message, digest),
                _ => throw new ArgumentOutOfRangeException(nameof(algorithm))
            };
            int offset = digest[length - 1] & 15;
            int number = BinaryPrimitives.ReadInt32BigEndian(digest[offset..]) & int.MaxValue;
            return (number % (digits == 6 ? 1000000 : 100000000))
                .ToString(digits == 6 ? "D6" : "D8", CultureInfo.InvariantCulture);
        }
        finally { CryptographicOperations.ZeroMemory(digest); }
    }
}
