using System.Text;
using System.Text.Json.Serialization;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Security;

public enum VaultAuthMode { WindowsAuth, CustomPassword, CustomPasswordWithWindowsHello }

public sealed record VaultEnvelope
{
    [JsonRequired] public int Version { get; init; } = 1;
    [JsonRequired] public VaultAuthMode AuthMode { get; init; }
    public PasswordKeySlot? PasswordKeySlot { get; init; }
    public DpapiKeySlot? DpapiKeySlot { get; init; }
    public required string VaultNonceBase64 { get; init; }
    public required string VaultTagBase64 { get; init; }
    public required string VaultCiphertextBase64 { get; init; }
}

public sealed record PasswordKeySlot
{
    public required string SaltBase64 { get; init; }
    [JsonRequired] public int Iterations { get; init; } = 600000;
    public required string WrappedDekNonceBase64 { get; init; }
    public required string WrappedDekTagBase64 { get; init; }
    public required string WrappedDekCiphertextBase64 { get; init; }
}

public sealed record DpapiKeySlot(string ProtectedDekBase64);

public sealed record OtpAccount
{
    // Inputs may be strings. Accounts published by the unlocked vault keep a revocable,
    // vault-owned buffer shared by their UI views and metadata-only record copies.
    private sealed class SecretText(ReadOnlyMemory<char> value, char[]? owned = null) : IEquatable<SecretText>
    {
        internal ReadOnlyMemory<char> Value { get; } = value;
        internal char[]? Owned { get; } = owned;
        public bool Equals(SecretText? other) => other != null && Value.Span.SequenceEqual(other.Value.Span);
        public override bool Equals(object? obj) => obj is SecretText other && Equals(other);
        public override int GetHashCode() => string.GetHashCode(Value.Span, StringComparison.Ordinal);
    }

    private SecretText secret = null!;
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Issuer { get; init; } = "";
    public string AccountName { get; init; } = "";
    public required string SecretBase32 { get => secret.Value.ToString(); init => secret = new(value.AsMemory()); }
    internal ReadOnlySpan<char> SecretCharacters => secret.Value.Span;
    internal char[]? OwnedSecret => secret.Owned;

    internal OtpAccount WithOwnedSecret()
    {
        if (OwnedSecret != null) return this;
        char[] buffer = SecretCharacters.ToArray();
        return this with { secret = new(buffer, buffer) };
    }
    public OtpAlgorithm Algorithm { get; init; } = OtpAlgorithm.Sha1;
    public int Digits { get; init; } = 6;
    public int Period { get; init; } = 30;
    public int SortOrder { get; init; }
    public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Id = ").Append(Id)
            .Append(", Issuer = ").Append(Issuer)
            .Append(", AccountName = ").Append(AccountName)
            .Append(", SecretBase32 = [REDACTED]")
            .Append(", Algorithm = ").Append(Algorithm)
            .Append(", Digits = ").Append(Digits)
            .Append(", Period = ").Append(Period)
            .Append(", SortOrder = ").Append(SortOrder)
            .Append(", CreatedUtc = ").Append(CreatedUtc);
        return true;
    }
}

public sealed record VaultPayload
{
    [JsonRequired] public List<OtpAccount> Accounts { get; init; } = [];
}

public sealed record EncryptedBackupEnvelope
{
    [JsonRequired] public int Version { get; init; } = 1;
    [JsonRequired] public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;
    public required string SaltBase64 { get; init; }
    [JsonRequired] public int Iterations { get; init; } = 600000;
    public required string NonceBase64 { get; init; }
    public required string TagBase64 { get; init; }
    public required string CiphertextBase64 { get; init; }
}
