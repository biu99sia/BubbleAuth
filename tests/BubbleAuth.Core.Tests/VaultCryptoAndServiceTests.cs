using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BubbleAuth.Core.Models;
using BubbleAuth.Core.Security;

namespace BubbleAuth.Core.Tests;

public sealed class VaultCryptoAndServiceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly TestProtector protector = new();
    private string VaultFile => Path.Combine(directory, "vault.bauth");

    private sealed class TestProtector : IDpapiProtector, IDisposable
    {
        private readonly byte[] key = RandomNumberGenerator.GetBytes(32);

        public byte[] Protect(byte[] plaintext, byte[] entropy)
        {
            byte[] result = new byte[28 + plaintext.Length];
            RandomNumberGenerator.Fill(result.AsSpan(0, 12));
            using var aes = new AesGcm(key, 16);
            aes.Encrypt(result.AsSpan(0, 12), plaintext, result.AsSpan(28), result.AsSpan(12, 16), entropy);
            return result;
        }

        public byte[] Unprotect(byte[] ciphertext, byte[] entropy)
        {
            byte[] result = new byte[ciphertext.Length - 28];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(ciphertext.AsSpan(0, 12), ciphertext.AsSpan(28), ciphertext.AsSpan(12, 16), result, entropy);
            return result;
        }

        public void Dispose() => CryptographicOperations.ZeroMemory(key);
    }

    private static OtpAccount Account(string name = "alice") =>
        new() { Issuer = "Example", AccountName = name, SecretBase32 = "MZXW6" };

    private VaultService Create(VaultAuthMode mode = VaultAuthMode.CustomPassword)
    {
        var service = new VaultService(directory, protector);
        service.InitializeVault(mode, "first password");
        return service;
    }

    [Fact]
    public void LockWipesVaultOwnedSecretInOutstandingAccountViews()
    {
        using var service = Create();
        var input = Account();
        service.AddAccount(input);
        var view = Assert.Single(service.Accounts);
        Assert.Equal(input, view);
        service.Lock();
        Assert.All(view.SecretBase32, c => Assert.Equal('\0', c));
        Assert.Equal("MZXW6", input.SecretBase32);
        service.UnlockWithPassword("first password");
        Assert.Equal(input, Assert.Single(service.Accounts));
    }

    [Fact]
    public void KeyRotationPurgesOldBackupFile()
    {
        using var service = Create();
        service.AddAccount(Account());
        Assert.True(File.Exists(VaultFile + ".bak"));
        service.ChangeCustomPassword("first password", "second password");
        Assert.False(File.Exists(VaultFile + ".bak"));
        service.Lock();
        Assert.ThrowsAny<CryptographicException>(() => service.UnlockWithPassword("first password"));
        service.UnlockWithPassword("second password");

        service.AddAccount(Account("bob"));
        Assert.True(File.Exists(VaultFile + ".bak"));
        service.ChangeAuthMode(VaultAuthMode.CustomPasswordWithWindowsHello, "third password");
        Assert.False(File.Exists(VaultFile + ".bak"));
        service.Lock();
        Assert.ThrowsAny<CryptographicException>(() => service.UnlockWithPassword("second password"));
        service.UnlockWithPassword("third password");
        Assert.Equal(2, service.Accounts.Count);
    }

    [Fact]
    public void VerifyCurrentPasswordPreservesUnlockedAccountBuffers()
    {
        using var service = Create();
        service.AddAccount(Account());
        var view = Assert.Single(service.Accounts);
        service.VerifyCurrentPassword("first password");
        Assert.Same(view, Assert.Single(service.Accounts));
        Assert.Equal("MZXW6", view.SecretBase32);

        Assert.ThrowsAny<CryptographicException>(() => service.VerifyCurrentPassword("wrong password"));
        Assert.True(service.IsUnlocked);
        Assert.Same(view, Assert.Single(service.Accounts));
        Assert.Equal("MZXW6", view.SecretBase32);
    }

    [Fact]
    public void OtpAccountToStringRedactsSecret()
    {
        var account = Account();
        string description = account.ToString();
        Assert.Contains("[REDACTED]", description);
        Assert.DoesNotContain(account.SecretBase32, description);
    }

    [Fact]
    public void AtomicSaveKeepsExactPreviousFileAndReopens()
    {
        using var service = Create();
        byte[] previous = File.ReadAllBytes(VaultFile);
        var account = Account();
        Assert.True(service.AddAccount(account));
        Assert.Equal(previous, File.ReadAllBytes(VaultFile + ".bak"));
        Assert.False(File.Exists(VaultFile + ".tmp"));
        Assert.DoesNotContain(account.SecretBase32, File.ReadAllText(VaultFile));
        using var reader = new VaultService(directory);
        Assert.ThrowsAny<CryptographicException>(() => reader.UnlockWithPassword("wrong password"));
        Assert.False(reader.IsUnlocked);
        reader.UnlockWithPassword("first password");
        Assert.Equal(account, Assert.Single(reader.Accounts));
        Assert.Throws<InvalidOperationException>(() => reader.UnlockWithDpapi());
    }

    [Fact]
    public void FailedSaveDoesNotPublishPendingChanges()
    {
        using var service = Create(VaultAuthMode.WindowsAuth);
        Directory.CreateDirectory(VaultFile + ".tmp");
        Assert.ThrowsAny<UnauthorizedAccessException>(() => service.AddAccount(Account()));
        Assert.Empty(service.Accounts);
        Directory.Delete(VaultFile + ".tmp");
        Assert.True(service.AddAccount(Account()));
    }

    [Fact]
    public void StaleWriterMustReopenToPreserveNewerVault()
    {
        using var first = Create(VaultAuthMode.WindowsAuth);
        using var second = new VaultService(directory, protector);
        second.UnlockWithDpapi();
        first.AddAccount(Account());
        Assert.Throws<IOException>(() => second.AddAccount(Account("bob")));
        Assert.Empty(second.Accounts);
        second.UnlockWithDpapi();
        Assert.True(second.AddAccount(Account("bob")));
        Assert.Equal(2, second.Accounts.Count);
    }

    [Theory]
    [InlineData("VaultCiphertextBase64")]
    [InlineData("VaultTagBase64")]
    [InlineData("VaultNonceBase64")]
    [InlineData("Version")]
    [InlineData("AuthMode")]
    [InlineData("DpapiKeySlot.ProtectedDekBase64")]
    [InlineData("PasswordKeySlot.Iterations")]
    public void TamperingRejectsPasswordUnlock(string field)
    {
        using var service = Create(VaultAuthMode.CustomPasswordWithWindowsHello);
        service.Lock();
        var json = JsonNode.Parse(File.ReadAllBytes(VaultFile))!.AsObject();
        var parts = field.Split('.');
        JsonNode container = parts.Length == 2 ? json[parts[0]]! : json;
        string key = parts[^1];
        if (key == "Version") container[key] = 2;
        else if (key == "Iterations") container[key] = 1;
        else if (key == "AuthMode")
        {
            // Retain a structurally valid password-only envelope after the downgrade.
            json[key] = (int)VaultAuthMode.CustomPassword;
            json["DpapiKeySlot"] = null;
        }
        else
        {
            byte[] bytes = Convert.FromBase64String((string)container[key]!);
            bytes[0] ^= 1;
            container[key] = Convert.ToBase64String(bytes);
        }
        File.WriteAllText(VaultFile, json.ToJsonString());
        Assert.ThrowsAny<CryptographicException>(() => service.UnlockWithPassword("first password"));
        Assert.False(service.IsUnlocked);
    }

    [Fact]
    public void DpapiUnlockAuthenticatesEvenUnusedPasswordSlot()
    {
        using var service = Create(VaultAuthMode.CustomPasswordWithWindowsHello);
        service.Lock();
        var json = JsonNode.Parse(File.ReadAllBytes(VaultFile))!;
        json["PasswordKeySlot"]!["WrappedDekTagBase64"] = Convert.ToBase64String(new byte[16]);
        File.WriteAllText(VaultFile, json.ToJsonString());
        Assert.ThrowsAny<CryptographicException>(service.UnlockWithDpapi);
    }

    [Fact]
    public void BothSlotsUnlockAndCredentialChangesPersist()
    {
        using var service = Create(VaultAuthMode.WindowsAuth);
        service.AddAccount(Account());
        service.ChangeAuthMode(VaultAuthMode.CustomPasswordWithWindowsHello, "first password");
        service.Lock();
        service.UnlockWithPassword("first password");
        service.Lock();
        service.UnlockWithDpapi();
        Assert.ThrowsAny<CryptographicException>(() => service.ChangeCustomPassword("wrong", "new password"));
        service.ChangeCustomPassword("first password", "new password");
        service.Lock();
        Assert.ThrowsAny<CryptographicException>(() => service.UnlockWithPassword("first password"));
        service.UnlockWithPassword("new password");
        service.Lock();
        service.UnlockWithDpapi();
        Assert.Equal("alice", Assert.Single(service.Accounts).AccountName);
        service.ChangeAuthMode(VaultAuthMode.CustomPassword, "third password");
        service.Lock();
        Assert.Throws<InvalidOperationException>(service.UnlockWithDpapi);
        service.UnlockWithPassword("third password");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LockAndDisposeEraseActualDek(bool dispose)
    {
        using var service = Create(VaultAuthMode.WindowsAuth);
        var field = typeof(VaultService).GetField("dek", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var alias = (byte[])field.GetValue(service)!;
        Assert.Equal(32, alias.Length);
        Assert.Contains(alias, b => b != 0);
        if (dispose) service.Dispose(); else service.Lock();
        Assert.False(service.IsUnlocked);
        Assert.Null(field.GetValue(service));
        Assert.All(alias, b => Assert.Equal(0, b));
        Assert.ThrowsAny<InvalidOperationException>(() => service.ExportEncryptedBackup("password"));
    }

    [Fact]
    public void AccountMutationsPersistAndSkipCanonicalDuplicates()
    {
        using var service = Create(VaultAuthMode.WindowsAuth);
        var alice = Account();
        var bob = Account("bob");
        var duplicate = alice with { Id = Guid.NewGuid(), Issuer = "EXAMPLE", SecretBase32 = "mz-xw6===" };
        Assert.Equal((2, 1), service.AddAccounts([alice, duplicate, bob]));
        Assert.False(service.AddAccount(duplicate));
        Assert.Throws<ArgumentException>(() => service.UpdateAccount(bob with { AccountName = "alice" }));
        service.UpdateAccount(bob with { AccountName = "Bob Smith" });
        Assert.Throws<ArgumentException>(() => service.ReorderAccounts([bob.Id, bob.Id]));
        service.ReorderAccounts([bob.Id, alice.Id]);
        service.Lock();
        service.UnlockWithDpapi();
        Assert.Equal(new[] { "Bob Smith", "alice" }, service.Accounts.Select(a => a.AccountName));
        Assert.True(service.DeleteAccount(bob.Id));
        Assert.False(service.DeleteAccount(bob.Id));
        Assert.Equal(0, Assert.Single(service.Accounts).SortOrder);
    }

    [Fact]
    public void EncryptedBackupSupportsMergeAndReplacementAndRejectsTampering()
    {
        using var source = Create(VaultAuthMode.WindowsAuth);
        var alice = Account();
        source.AddAccount(alice);
        byte[] bytes = source.ExportEncryptedBackup("backup phrase");
        string backup = Path.Combine(directory, "export.bauth");
        File.WriteAllBytes(backup, bytes);
        Assert.DoesNotContain(alice.SecretBase32, Encoding.UTF8.GetString(bytes));
        using var target = new VaultService(Path.Combine(directory, "other"), protector);
        target.InitializeVault(VaultAuthMode.WindowsAuth, null);
        target.AddAccount(Account("bob"));
        Assert.ThrowsAny<CryptographicException>(() => target.ImportEncryptedBackup(bytes, "wrong", true));
        var encoded = JsonSerializer.Deserialize<EncryptedBackupEnvelope>(bytes)!;
        var modified = JsonSerializer.SerializeToUtf8Bytes(encoded with { CreatedUtc = encoded.CreatedUtc.AddDays(1) });
        Assert.ThrowsAny<CryptographicException>(() => target.ImportEncryptedBackup(modified, "backup phrase", true));
        Assert.Equal("bob", Assert.Single(target.Accounts).AccountName);
        Assert.Equal((1, 0), target.ImportEncryptedBackup(File.ReadAllBytes(backup), "backup phrase", false));
        Assert.Equal((0, 1), target.ImportEncryptedBackup(bytes, "backup phrase", false));
        Assert.Equal(2, target.Accounts.Count);
        Assert.Equal((1, 0), target.ImportEncryptedBackup(bytes, "backup phrase", true));
        target.Lock();
        target.UnlockWithDpapi();
        Assert.Equal(alice, Assert.Single(target.Accounts));
    }

    [Fact]
    public void PinsKeepFirstThreeDistinctVaultAccountIds()
    {
        using var service = Create(VaultAuthMode.WindowsAuth);
        service.AddAccounts(Enumerable.Range(0, 4).Select(i => Account(i.ToString())));
        var ids = service.Accounts.Select(a => a.Id).ToArray();
        var settings = new AppSettings { PinnedAccountIds = [ids[0], .. ids] };
        Assert.Equal(ids[..3], settings.PinnedAccountIds);
    }

    public void Dispose()
    {
        protector.Dispose();
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
