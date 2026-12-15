using System.Globalization;
using BubbleAuth.Core.Security;

namespace BubbleAuth.Core.Totp;

public static class OtpAuthUriParser
{
    public static OtpAccount Parse(string input)
    {
        var (label, query) = ReadUri(input, "otpauth", "totp");
        string issuer = "";
        string name = Uri.UnescapeDataString(label);
        int separator = name.IndexOf(':');
        if (separator >= 0)
        {
            issuer = name[..separator].Trim();
            name = name[(separator + 1)..].Trim();
        }
        if (string.IsNullOrWhiteSpace(name)) throw new FormatException("Account label is missing.");
        if (!query.TryGetValue("secret", out var secret) || string.IsNullOrWhiteSpace(secret))
            throw new FormatException("The provisioning URI requires a secret.");
        string algorithm = query.GetValueOrDefault("algorithm", "SHA1");
        return new OtpAccount
        {
            AccountName = name,
            Issuer = query.GetValueOrDefault("issuer", issuer),
            SecretBase32 = Base32Codec.Normalize(secret),
            Algorithm = algorithm.ToUpperInvariant() switch
            {
                "SHA1" => OtpAlgorithm.Sha1,
                "SHA256" => OtpAlgorithm.Sha256,
                "SHA512" => OtpAlgorithm.Sha512,
                _ => throw new FormatException("Unsupported OTP algorithm.")
            },
            Digits = query.GetValueOrDefault("digits", "6") switch
            {
                "6" => 6, "8" => 8, _ => throw new FormatException("OTP digits must be 6 or 8.")
            },
            Period = int.TryParse(query.GetValueOrDefault("period", "30"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int period) && period > 0 ? period :
                throw new FormatException("OTP period must be a positive integer.")
        };
    }

    public static string Format(OtpAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (string.IsNullOrWhiteSpace(account.AccountName) || account.Issuer.Contains(':') ||
            account.AccountName.Contains(':') || !Enum.IsDefined(account.Algorithm) ||
            account.Digits is not (6 or 8) || account.Period <= 0)
            throw new ArgumentException("Invalid provisioning account.", nameof(account));
        string issuer = Uri.EscapeDataString(account.Issuer);
        string label = (issuer.Length == 0 ? "" : issuer + ":") + Uri.EscapeDataString(account.AccountName);
        string secret = Base32Codec.Normalize(account.SecretBase32);
        return FormattableString.Invariant($"otpauth://totp/{label}?secret={secret}&issuer={issuer}&algorithm={account.Algorithm.ToString().ToUpperInvariant()}&digits={account.Digits}&period={account.Period}");
    }

    internal static (string Label, Dictionary<string, string> Query) ReadUri(string input,
        string scheme, string host)
    {
        ArgumentException.ThrowIfNullOrEmpty(input);
        string prefix = $"{scheme}://{host}";
        if (!Uri.TryCreate(input, UriKind.Absolute, out _) ||
            !input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            input.Length <= prefix.Length || input[prefix.Length] is not ('/' or '?') ||
            input.Contains('#'))
            throw new FormatException($"Expected a {prefix} URI.");
        int queryStart = input.IndexOf('?');
        if (queryStart < 0) throw new FormatException("URI query parameters are missing.");
        string path = input[prefix.Length..queryStart];
        if (path.StartsWith('/')) path = path[1..];
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string item in input[(queryStart + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = item.IndexOf('=');
            if (equals < 0) throw new FormatException("Expected a query parameter value.");
            string key = Uri.UnescapeDataString(item[..equals]);
            if (!query.TryAdd(key, Uri.UnescapeDataString(item[(equals + 1)..])))
                throw new FormatException("Duplicate URI query parameter.");
        }
        return (path, query);
    }
}
