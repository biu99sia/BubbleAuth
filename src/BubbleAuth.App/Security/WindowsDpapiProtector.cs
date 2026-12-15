using System.Security.Cryptography;
using BubbleAuth.Core.Security;

namespace BubbleAuth.App.Security;

internal sealed class WindowsDpapiProtector : IDpapiProtector
{
    public byte[] Protect(byte[] plaintext, byte[] entropy) => ProtectedData.Protect(plaintext, entropy, DataProtectionScope.CurrentUser);
    public byte[] Unprotect(byte[] ciphertext, byte[] entropy) => ProtectedData.Unprotect(ciphertext, entropy, DataProtectionScope.CurrentUser);
}
