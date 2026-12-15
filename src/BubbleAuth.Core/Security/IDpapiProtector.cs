namespace BubbleAuth.Core.Security;

public interface IDpapiProtector
{
    byte[] Protect(byte[] plaintext, byte[] entropy);
    byte[] Unprotect(byte[] ciphertext, byte[] entropy);
}
