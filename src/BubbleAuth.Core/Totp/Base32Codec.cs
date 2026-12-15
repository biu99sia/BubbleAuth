using System.Security.Cryptography;

namespace BubbleAuth.Core.Totp;

public static class Base32Codec
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Encode(ReadOnlySpan<byte> bytes, bool includePadding = true)
    {
        int symbols = checked((int)((bytes.Length * 8L + 4) / 5));
        var output = new char[includePadding ? checked((symbols + 7) / 8 * 8) : symbols];
        int written = 0, bits = 0, buffer = 0;
        foreach (byte value in bytes)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                output[written++] = Alphabet[(buffer >> bits) & 31];
            }
        }
        if (bits > 0)
            output[written++] = Alphabet[(buffer << (5 - bits)) & 31];
        output.AsSpan(written).Fill('=');
        return new string(output);
    }

    public static byte[] Decode(string encoded)
    {
        ArgumentException.ThrowIfNullOrEmpty(encoded);
        return Decode(encoded.AsSpan());
    }

    internal static byte[] Decode(ReadOnlySpan<char> encoded)
    {
        int symbols = 0, padding = 0;
        foreach (char c in encoded)
        {
            if (char.IsWhiteSpace(c) || c == '-') continue;
            if (c == '=') { padding++; continue; }
            if (Value(c) < 0 || padding != 0)
                throw new FormatException("Invalid Base32 character or misplaced padding.");
            symbols++;
        }
        if (symbols == 0 || symbols % 8 is 1 or 3 or 6 ||
            (padding > 0 && padding != (8 - symbols % 8) % 8))
            throw new FormatException("Invalid Base32 length or padding.");

        var bytes = new byte[(int)(symbols * 5L / 8)];
        int bits = 0, buffer = 0, written = 0;
        foreach (char c in encoded)
        {
            int value = Value(c);
            if (value < 0) continue;
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes[written++] = (byte)(buffer >> bits);
            }
        }
        if ((buffer & ((1 << bits) - 1)) != 0)
        {
            CryptographicOperations.ZeroMemory(bytes);
            throw new FormatException("Base32 trailing bits must be zero.");
        }
        return bytes;
    }

    internal static string Normalize(string value)
    {
        byte[] bytes = Decode(value);
        try { return Encode(bytes, includePadding: false); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private static int Value(char c) => c switch
    {
        >= 'A' and <= 'Z' => c - 'A',
        >= 'a' and <= 'z' => c - 'a',
        >= '2' and <= '7' => c - '2' + 26,
        _ => -1
    };
}
