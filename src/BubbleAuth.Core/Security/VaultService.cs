using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BubbleAuth.Core.Totp;

namespace BubbleAuth.Core.Security;

public sealed class VaultService : IDisposable
{
    private readonly object gate = new();
    private readonly string filePath;
    private readonly string writerMutexName;
    private readonly IDpapiProtector? protector;
    private byte[]? dek;
    private VaultEnvelope? envelope;
    private List<OtpAccount> accounts = [];
    private bool disposed;

    public VaultService(string directory, IDpapiProtector? protector = null)
    {
        filePath = Path.GetFullPath(Path.Combine(directory, "vault.bauth"));
        string identity = OperatingSystem.IsWindows() ? filePath.ToUpperInvariant() : filePath;
        writerMutexName = "BubbleAuth-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        this.protector = protector;
    }

    public bool IsUnlocked { get { lock (gate) return dek != null; } }
    public bool VaultExists => File.Exists(filePath);
    public VaultAuthMode AuthMode { get { lock (gate) return (envelope ?? ReadEnvelope()).AuthMode; } }
    public IReadOnlyList<OtpAccount> Accounts
    {
        get { lock (gate) { RequireKey(); return accounts.ToArray(); } }
    }

    public void InitializeVault(VaultAuthMode mode, string? customPassword)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (VaultExists) throw new IOException("Vault already exists.");
            ReplaceKey(mode, customPassword, [], null);
        }
    }

    public void UnlockWithPassword(string password) => Unlock(e => VaultCrypto.PasswordDek(e, password));
    public void UnlockWithDpapi() => Unlock(e => VaultCrypto.DpapiDek(e, protector));

    private void Unlock(Func<VaultEnvelope, byte[]> unwrap)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var current = ReadEnvelope();
            byte[]? key = unwrap(current);
            try
            {
                var recovered = VaultCrypto.DecryptPayload(current, key);
                Lock();
                accounts = recovered.Accounts.Select(a => a.WithOwnedSecret()).ToList();
                envelope = current;
                dek = key;
                key = null;
            }
            finally { if (key != null) CryptographicOperations.ZeroMemory(key); }
        }
    }

    public void ChangeAuthMode(VaultAuthMode newMode, string? newCustomPassword)
    {
        lock (gate) { RequireKey(); ReplaceKey(newMode, newCustomPassword, accounts, envelope); }
    }

    public void VerifyCurrentPassword(string password)
    {
        lock (gate)
        {
            byte[] current = RequireKey();
            byte[] candidate = VaultCrypto.PasswordDek(envelope!, password);
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(current, candidate))
                    throw new CryptographicException("Password key does not match the open vault.");
            }
            finally { CryptographicOperations.ZeroMemory(candidate); }
        }
    }

    public void ChangeCustomPassword(string currentPassword, string newPassword)
    {
        lock (gate)
        {
            VerifyCurrentPassword(currentPassword);
            ReplaceKey(envelope!.AuthMode, newPassword, accounts, envelope);
        }
    }

    private void ReplaceKey(VaultAuthMode mode, string? password, List<OtpAccount> items, VaultEnvelope? expected)
    {
        byte[]? key = RandomNumberGenerator.GetBytes(VaultCrypto.KeySize);
        try
        {
            var slots = VaultCrypto.CreateSlots(mode, password, key, protector);
            var encrypted = VaultCrypto.EncryptPayload(slots, key, new VaultPayload { Accounts = items });
            Save(encrypted, expected, purgeBackup: true);
            if (dek != null) CryptographicOperations.ZeroMemory(dek);
            dek = key;
            key = null;
            envelope = encrypted;
            accounts = items;
        }
        finally { if (key != null) CryptographicOperations.ZeroMemory(key); }
    }

    public bool AddAccount(OtpAccount account) => AddAccounts([account]).Added == 1;

    public (int Added, int Skipped) AddAccounts(IEnumerable<OtpAccount> newAccounts)
    {
        // Materialize caller-owned iterators before entering the transaction.
        var candidates = newAccounts.ToArray();
        lock (gate) { RequireKey(); return Merge(candidates, false); }
    }

    private (int Added, int Skipped) Merge(IEnumerable<OtpAccount> incoming, bool replace)
    {
        List<OtpAccount> result = replace ? [] : [.. accounts];
        int added = 0, skipped = 0;
        foreach (var item in incoming)
        {
            var clean = Normalize(item);
            if (result.Any(existing => IsDuplicate(existing, clean))) { skipped++; continue; }
            if (result.Any(existing => existing.Id == clean.Id))
                clean = clean with { Id = Guid.NewGuid() };
            result.Add(clean with { SortOrder = result.Count });
            added++;
        }
        if (added > 0 || replace) Commit(result);
        return (added, skipped);
    }

    private static OtpAccount Normalize(OtpAccount item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Issuer is null || item.AccountName is null || item.Digits is not (6 or 8) ||
            item.Period <= 0 || !Enum.IsDefined(item.Algorithm))
            throw new ArgumentException("Invalid account fields.", nameof(item));
        return item with { SecretBase32 = Base32Codec.Normalize(item.SecretBase32) };
    }

    private static bool IsDuplicate(OtpAccount left, OtpAccount right) =>
        string.Equals(left.Issuer.Trim(), right.Issuer.Trim(), StringComparison.OrdinalIgnoreCase) &&
        string.Equals(left.AccountName.Trim(), right.AccountName.Trim(), StringComparison.OrdinalIgnoreCase) &&
        left.SecretCharacters.SequenceEqual(right.SecretCharacters);

    public void UpdateAccount(OtpAccount account)
    {
        lock (gate)
        {
            RequireKey();
            var clean = Normalize(account);
            int index = accounts.FindIndex(a => a.Id == clean.Id);
            if (index < 0) throw new KeyNotFoundException("Account was not found.");
            if (accounts.Any(a => a.Id != clean.Id && IsDuplicate(a, clean)))
                throw new ArgumentException("Account already exists.", nameof(account));
            var result = new List<OtpAccount>(accounts) { [index] = clean with { SortOrder = index } };
            Commit(result);
        }
    }

    public bool DeleteAccount(Guid id)
    {
        lock (gate)
        {
            RequireKey();
            if (!accounts.Any(a => a.Id == id)) return false;
            Commit(accounts.Where(a => a.Id != id).Select((a, i) => a with { SortOrder = i }).ToList());
            return true;
        }
    }

    public void ReorderAccounts(IEnumerable<Guid> orderedIds)
    {
        var ids = orderedIds.ToArray();
        lock (gate)
        {
            RequireKey();
            var byId = accounts.ToDictionary(a => a.Id);
            if (ids.Length != byId.Count || !byId.Keys.ToHashSet().SetEquals(ids))
                throw new ArgumentException("Supply each account ID exactly once.", nameof(orderedIds));
            Commit(ids.Select((id, i) => byId[id] with { SortOrder = i }).ToList());
        }
    }

    public byte[] ExportEncryptedBackup(string backupPassword)
    {
        lock (gate)
        {
            RequireKey();
            return VaultCrypto.ExportEncryptedBackup(new VaultPayload { Accounts = accounts }, backupPassword);
        }
    }

    public (int Added, int Skipped) ImportEncryptedBackup(byte[] backupBytes, string backupPassword, bool replaceExisting)
    {
        lock (gate)
        {
            RequireKey();
            var payload = VaultCrypto.ImportEncryptedBackup(backupBytes, backupPassword);
            return Merge(payload.Accounts, replaceExisting);
        }
    }

    private void Commit(List<OtpAccount> items)
    {
        var encrypted = VaultCrypto.EncryptPayload(envelope!, RequireKey(), new VaultPayload { Accounts = items });
        Save(encrypted, envelope);
        envelope = encrypted;
        var next = items.Select(a => a.WithOwnedSecret()).ToList();
        var retained = next.Select(a => a.OwnedSecret).ToHashSet();
        foreach (var old in accounts)
            if (old.OwnedSecret is { } secret && !retained.Contains(secret)) Array.Clear(secret);
        accounts = next;
    }

    private VaultEnvelope ReadEnvelope() => JsonSerializer.Deserialize<VaultEnvelope>(File.ReadAllBytes(filePath))
        ?? throw new FormatException("Empty vault envelope.");

    private void Save(VaultEnvelope next, VaultEnvelope? expected, bool purgeBackup = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        using var mutex = new Mutex(false, writerMutexName);
        try { mutex.WaitOne(); }
        catch (AbandonedMutexException) { /* The previous owner exited. Recheck the on-disk vault. */ }
        try
        {
            if (expected == null ? File.Exists(filePath) : ReadEnvelope() != expected)
                throw new IOException("Vault changed on disk. Unlock again before saving.");
            string temp = filePath + ".tmp";
            string backup = filePath + ".bak";
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, next);
                    stream.Flush(true);
                }
                if (expected == null) File.Move(temp, filePath);
                else
                {
                    // Fail before committing a new key if the old backup cannot be removed.
                    // Never create a second copy of the outgoing vault during rotation.
                    if (purgeBackup) File.Delete(backup);
                    File.Replace(temp, filePath, purgeBackup ? null : backup);
                }
            }
            catch { File.Delete(temp); throw; }
        }
        finally { mutex.ReleaseMutex(); }
    }

    private byte[] RequireKey()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return dek ?? throw new InvalidOperationException("Vault is locked.");
    }

    public void Lock()
    {
        lock (gate)
        {
            if (dek != null) CryptographicOperations.ZeroMemory(dek);
            dek = null;
            envelope = null;
            foreach (var account in accounts)
                if (account.OwnedSecret is { } secret) Array.Clear(secret);
            accounts.Clear();
        }
    }

    public void Dispose()
    {
        lock (gate) { Lock(); disposed = true; }
    }
}
