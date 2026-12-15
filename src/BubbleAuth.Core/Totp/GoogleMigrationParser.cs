using System.Security.Cryptography;
using System.Text;
using BubbleAuth.Core.Security;

namespace BubbleAuth.Core.Totp;

public sealed record MigrationResult(IReadOnlyList<OtpAccount> Accounts, IReadOnlyList<string> Warnings);

public static class GoogleMigrationParser
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static MigrationResult Parse(string input)
    {
        var (path, query) = OtpAuthUriParser.ReadUri(input, "otpauth-migration", "offline");
        if (path.Length != 0 || !query.TryGetValue("data", out var data) || string.IsNullOrWhiteSpace(data))
            throw new FormatException("Expected a migration URI with a data payload.");
        byte[] payload = Convert.FromBase64String(data);
        try
        {
            var accounts = new List<OtpAccount>();
            var warnings = new List<string>();
            var reader = new Reader(payload);
            while (reader.ReadTag(out int field, out int wire))
            {
                if (field == 1) ReadEntry(reader.Bytes(wire), accounts, warnings);
                else reader.Skip(wire);
            }
            if (accounts.Count + warnings.Count == 0) throw new FormatException("Migration contains no accounts.");
            return new(accounts.AsReadOnly(), warnings.AsReadOnly());
        }
        catch (DecoderFallbackException ex) { throw new FormatException("Invalid UTF-8 account label.", ex); }
        finally { CryptographicOperations.ZeroMemory(payload); }
    }

    private static void ReadEntry(ReadOnlySpan<byte> data, List<OtpAccount> accounts, List<string> warnings)
    {
        var reader = new Reader(data);
        ReadOnlySpan<byte> secret = default;
        string name = "", issuer = "";
        ulong algorithm = 0, digits = 0, type = 0;
        while (reader.ReadTag(out int field, out int wire))
        {
            switch (field)
            {
                case 1: secret = reader.Bytes(wire); break;
                case 2: name = Utf8.GetString(reader.Bytes(wire)); break;
                case 3: issuer = Utf8.GetString(reader.Bytes(wire)); break;
                case 4: algorithm = reader.Number(wire); break;
                case 5: digits = reader.Number(wire); break;
                case 6: type = reader.Number(wire); break;
                case 7: reader.Number(wire); break;
                default: reader.Skip(wire); break;
            }
        }
        if (type == 1)
        {
            warnings.Add($"Skipped HOTP account '{name}'.");
            return;
        }
        if (type != 2 || secret.IsEmpty) throw new FormatException("Expected a TOTP entry with a secret.");
        int colon = name.IndexOf(':');
        if (colon > 0 && (issuer.Length == 0 || name[..colon].Trim() == issuer))
        {
            issuer = name[..colon].Trim();
            name = name[(colon + 1)..].Trim();
        }
        accounts.Add(new OtpAccount
        {
            Issuer = issuer, AccountName = name, SecretBase32 = Base32Codec.Encode(secret, false),
            Algorithm = algorithm switch
            {
                0 or 1 => OtpAlgorithm.Sha1, 2 => OtpAlgorithm.Sha256, 3 => OtpAlgorithm.Sha512,
                _ => throw new FormatException("Unsupported migration algorithm.")
            },
            Digits = digits switch
            {
                0 or 1 => 6, 2 => 8, _ => throw new FormatException("Unsupported migration digit count.")
            }
        });
    }

    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> remaining = data;

        public bool ReadTag(out int field, out int wire)
        {
            field = wire = 0;
            if (remaining.IsEmpty) return false;
            ulong tag = Varint();
            if (tag > uint.MaxValue || tag < 8) throw new FormatException("Invalid protobuf tag.");
            field = (int)(tag >> 3);
            wire = (int)(tag & 7);
            return true;
        }

        public ulong Number(int wire) => wire == 0 ? Varint() : throw new FormatException("Expected a protobuf integer.");

        public ReadOnlySpan<byte> Bytes(int wire)
        {
            if (wire != 2) throw new FormatException("Expected a length-delimited protobuf field.");
            ulong length = Varint();
            if (length > (ulong)remaining.Length) throw new FormatException("Truncated protobuf field.");
            return Take((int)length);
        }

        public void Skip(int wire)
        {
            switch (wire)
            {
                case 0: Varint(); break;
                case 1: Take(8); break;
                case 2: Bytes(wire); break;
                case 5: Take(4); break;
                default: throw new FormatException("Unsupported protobuf wire type.");
            }
        }

        private ulong Varint()
        {
            ulong value = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                byte b = Take(1)[0];
                if (shift == 63 && b > 1) throw new FormatException("Protobuf integer overflow.");
                value |= (ulong)(b & 127) << shift;
                if (b < 128) return value;
            }
            throw new FormatException("Invalid protobuf integer.");
        }

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > remaining.Length) throw new FormatException("Truncated protobuf message.");
            var slice = remaining[..count];
            remaining = remaining[count..];
            return slice;
        }
    }
}
