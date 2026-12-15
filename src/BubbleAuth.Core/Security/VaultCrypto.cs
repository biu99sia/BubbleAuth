using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace BubbleAuth.Core.Security;

public static class VaultCrypto
{
    internal const int KeySize = 32;
    private const int Iterations = 600_000;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private sealed record SealedData(string Nonce, string Tag, string Ciphertext);

    // Each AAD is a domain-separated JSON array of explicitly ordered strings.
    private static byte[] Aad(params string?[] values) => JsonSerializer.SerializeToUtf8Bytes(values);
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static byte[] SlotAad(VaultEnvelope envelope, string domain) =>
        Aad(domain, Number(envelope.Version), Number((int)envelope.AuthMode),
            envelope.PasswordKeySlot?.SaltBase64,
            envelope.PasswordKeySlot is {} s ? Number(s.Iterations) : null);

    private static byte[] PayloadAad(VaultEnvelope e) =>
        Aad("BubbleAuth/vault", Number(e.Version), Number((int)e.AuthMode),
            e.PasswordKeySlot?.SaltBase64, e.PasswordKeySlot is {} s ? Number(s.Iterations) : null,
            e.PasswordKeySlot?.WrappedDekNonceBase64, e.PasswordKeySlot?.WrappedDekTagBase64,
            e.PasswordKeySlot?.WrappedDekCiphertextBase64, e.DpapiKeySlot?.ProtectedDekBase64);

    private static byte[] BackupAad(EncryptedBackupEnvelope e) =>
        Aad("BubbleAuth/backup", Number(e.Version), e.CreatedUtc.ToString("O", CultureInfo.InvariantCulture),
            e.SaltBase64, Number(e.Iterations));

    private static byte[] Derive(string password, string salt, int iterations)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        byte[] saltBytes = Convert.FromBase64String(salt);
        if (iterations != Iterations || saltBytes.Length != KeySize)
            throw new CryptographicException("Invalid password derivation parameters.");
        byte[] key = new byte[KeySize];
        try
        {
            Rfc2898DeriveBytes.Pbkdf2(password.AsSpan(), saltBytes, key, iterations, HashAlgorithmName.SHA256);
            return key;
        }
        catch { CryptographicOperations.ZeroMemory(key); throw; }
    }

    private static SealedData Seal(byte[] key, byte[] plaintext, byte[] aad)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] tag = new byte[TagSize];
        byte[] encrypted = new byte[plaintext.Length];
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, encrypted, tag, aad);
        return new(Convert.ToBase64String(nonce), Convert.ToBase64String(tag), Convert.ToBase64String(encrypted));
    }

    private static byte[] Open(byte[] key, string nonce, string tag, string ciphertext, byte[] aad)
    {
        byte[] encrypted = Convert.FromBase64String(ciphertext);
        byte[] result = new byte[encrypted.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(Convert.FromBase64String(nonce), encrypted, Convert.FromBase64String(tag), result, aad);
            return result;
        }
        catch { CryptographicOperations.ZeroMemory(result); throw; }
    }

    internal static VaultEnvelope CreateSlots(VaultAuthMode mode, string? password, byte[] dek,
        IDpapiProtector? protector)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        VaultEnvelope envelope = new()
        {
            AuthMode = mode, VaultNonceBase64 = "", VaultTagBase64 = "", VaultCiphertextBase64 = ""
        };
        if (mode != VaultAuthMode.WindowsAuth)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);
            var slot = new PasswordKeySlot
            {
                SaltBase64 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeySize)),
                WrappedDekNonceBase64 = "", WrappedDekTagBase64 = "", WrappedDekCiphertextBase64 = ""
            };
            envelope = envelope with { PasswordKeySlot = slot };
            byte[] kek = Derive(password, slot.SaltBase64, slot.Iterations);
            try
            {
                var wrapped = Seal(kek, dek, SlotAad(envelope, "BubbleAuth/password"));
                envelope = envelope with { PasswordKeySlot = slot with
                {
                    WrappedDekNonceBase64 = wrapped.Nonce, WrappedDekTagBase64 = wrapped.Tag,
                    WrappedDekCiphertextBase64 = wrapped.Ciphertext
                }};
            }
            finally { CryptographicOperations.ZeroMemory(kek); }
        }
        if (mode != VaultAuthMode.CustomPassword)
        {
            if (protector is null) throw new InvalidOperationException("A DPAPI protector is required.");
            byte[] protectedKey = protector.Protect(dek, SlotAad(envelope, "BubbleAuth/dpapi"));
            envelope = envelope with { DpapiKeySlot = new(Convert.ToBase64String(protectedKey)) };
        }
        return envelope;
    }

    internal static void Validate(VaultEnvelope e)
    {
        if (e.Version != 1 || !Enum.IsDefined(e.AuthMode) ||
            (e.PasswordKeySlot != null) != (e.AuthMode != VaultAuthMode.WindowsAuth) ||
            (e.DpapiKeySlot != null) != (e.AuthMode != VaultAuthMode.CustomPassword))
            throw new CryptographicException("Invalid vault version, authentication mode or key slots.");
    }

    internal static byte[] PasswordDek(VaultEnvelope e, string password)
    {
        Validate(e);
        var slot = e.PasswordKeySlot ?? throw new InvalidOperationException("Vault has no password slot.");
        byte[] kek = Derive(password, slot.SaltBase64, slot.Iterations);
        try
        {
            return Open(kek, slot.WrappedDekNonceBase64, slot.WrappedDekTagBase64,
                slot.WrappedDekCiphertextBase64, SlotAad(e, "BubbleAuth/password"));
        }
        finally { CryptographicOperations.ZeroMemory(kek); }
    }

    internal static byte[] DpapiDek(VaultEnvelope e, IDpapiProtector? protector)
    {
        Validate(e);
        var slot = e.DpapiKeySlot ?? throw new InvalidOperationException("Vault has no DPAPI slot.");
        if (protector is null) throw new InvalidOperationException("A DPAPI protector is required.");
        return protector.Unprotect(Convert.FromBase64String(slot.ProtectedDekBase64), SlotAad(e, "BubbleAuth/dpapi"));
    }

    internal static VaultEnvelope EncryptPayload(VaultEnvelope e, byte[] dek, VaultPayload payload)
    {
        byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(payload);
        try
        {
            var data = Seal(dek, plaintext, PayloadAad(e));
            return e with { VaultNonceBase64 = data.Nonce, VaultTagBase64 = data.Tag,
                VaultCiphertextBase64 = data.Ciphertext };
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    internal static VaultPayload DecryptPayload(VaultEnvelope e, byte[] dek)
    {
        if (dek.Length != KeySize) throw new CryptographicException("Invalid vault key size.");
        return ReadPayload(Open(dek, e.VaultNonceBase64, e.VaultTagBase64, e.VaultCiphertextBase64, PayloadAad(e)));
    }

    private static VaultPayload ReadPayload(byte[] plaintext)
    {
        try
        {
            return JsonSerializer.Deserialize<VaultPayload>(plaintext) is { Accounts: not null } payload
                ? payload : throw new FormatException("Missing vault accounts.");
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    public static byte[] ExportEncryptedBackup(VaultPayload payload, string password)
    {
        var e = new EncryptedBackupEnvelope
        {
            SaltBase64 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeySize)),
            NonceBase64 = "", TagBase64 = "", CiphertextBase64 = ""
        };
        byte[] key = Derive(password, e.SaltBase64, e.Iterations);
        try
        {
            byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(payload);
            try
            {
                var data = Seal(key, plaintext, BackupAad(e));
                return JsonSerializer.SerializeToUtf8Bytes(e with
                {
                    NonceBase64 = data.Nonce, TagBase64 = data.Tag, CiphertextBase64 = data.Ciphertext
                });
            }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public static VaultPayload ImportEncryptedBackup(byte[] bytes, string password)
    {
        var e = JsonSerializer.Deserialize<EncryptedBackupEnvelope>(bytes);
        if (e is null || e.Version != 1) throw new CryptographicException("Unsupported backup version.");
        byte[] key = Derive(password, e.SaltBase64, e.Iterations);
        try { return ReadPayload(Open(key, e.NonceBase64, e.TagBase64, e.CiphertextBase64, BackupAad(e))); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
}
