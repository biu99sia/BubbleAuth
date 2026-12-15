using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using Windows.Security.Credentials.UI;
using static BubbleAuth.App.Interop.NativeMethods;

namespace BubbleAuth.App.Security;

internal static class WindowsAuthService
{
    internal static async Task<UserConsentVerifierAvailability> CheckWindowsHelloAvailabilityAsync() =>
        await UserConsentVerifier.CheckAvailabilityAsync();

    internal static async Task<bool> VerifyUserAsync(nint ownerHwnd, string message)
    {
        var available = await CheckWindowsHelloAvailabilityAsync();
        if (available != UserConsentVerifierAvailability.Available)
            return PromptForCurrentUser(ownerHwnd, message);

        // The SDK projection activates IUserConsentVerifierInterop (39E050C3-4E74-441A-8DC0-B81104DF949C).
        Windows.Foundation.IAsyncOperation<UserConsentVerificationResult> operation;
        try { operation = UserConsentVerifierInterop.RequestVerificationForWindowAsync(ownerHwnd, message); }
        catch (Exception ex) when (ex.HResult is unchecked((int)0x80004002) or unchecked((int)0x80040154)
            || ex is TypeInitializationException or PlatformNotSupportedException)
        {
            operation = UserConsentVerifier.RequestVerificationAsync(message);
        }
        return await operation == UserConsentVerificationResult.Verified;
    }

    private static unsafe bool PromptForCurrentUser(nint owner, string message)
    {
        CredUiInfo info = new() { Size = Marshal.SizeOf<CredUiInfo>(), Parent = owner, Caption = "BubbleAuth", Message = message };
        uint package = 0;
        int save = 0;
        uint status = CredUIPromptForWindowsCredentialsW(ref info, 0, ref package, 0, 0, out var packed, out var bytes, ref save, 0x200);
        try
        {
            if (status != 0) return false;
            uint u = 0, d = 0, p = 0;
            CredUnPackAuthenticationBufferW(1, packed, bytes, null, ref u, null, ref d, null, ref p);
            if (Marshal.GetLastWin32Error() != 122 || u == 0 || p == 0) return false;
            var user = new char[u];
            var domain = new char[Math.Max(d, 1)];
            var password = new char[p];
            fixed (char* up = user, dp = domain, pp = password)
            {
                try
                {
                    if (!CredUnPackAuthenticationBufferW(1, packed, bytes, up, ref u, dp, ref d, pp, ref p)) return false;
                    string name = new(up);
                    string authority = new(dp);
                    int slash = name.LastIndexOf('\\');
                    if (slash >= 0) { authority = name[..slash]; name = name[(slash + 1)..]; }
                    if (!name.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase)) return false;
                    if (authority.Length == 0) authority = Environment.UserDomainName;
                    int length = Array.IndexOf(password, '\0');
                    if (length <= 0) return false;
                    fixed (char* namePtr = name, authorityPtr = authority)
                    {
                        Identity identity = new() { User = namePtr, UserLength = (uint)name.Length,
                            Domain = authorityPtr, DomainLength = (uint)authority.Length, Password = pp, PasswordLength = (uint)length, Flags = 2 };
                        return VerifyLoopback(&identity);
                    }
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(password.AsSpan()));
                    Array.Clear(user);
                    Array.Clear(domain);
                }
            }
        }
        finally
        {
            if (packed != 0)
            {
                CryptographicOperations.ZeroMemory(new Span<byte>((void*)packed, checked((int)bytes)));
                Marshal.FreeCoTaskMem(packed);
            }
        }
    }

    private static unsafe bool VerifyLoopback(Identity* identity)
    {
        // NTLM's three-message exchange stays inside this process. Authenticate the resulting token SID as well as the name.
        const int Continue = 0x90312;
        SecHandle outbound = default, inbound = default, client = default, server = default;
        bool haveOutbound = false, haveInbound = false, haveClient = false, haveServer = false;
        const int capacity = 65536;
        var clientBytes = new byte[capacity];
        var serverBytes = new byte[capacity];
        fixed (byte* c = clientBytes, s = serverBytes)
        try
        {
            if (AcquireCredentialsHandleW(null, "NTLM", 2, 0, identity, 0, 0, out outbound, out _) != 0) return false;
            haveOutbound = true;
            if (AcquireCredentialsHandleW(null, "NTLM", 1, 0, null, 0, 0, out inbound, out _) != 0) return false;
            haveInbound = true;
            SecBuffer cb = new() { Data = c, Size = capacity, Type = 2 }, sb = new() { Data = s, Size = capacity, Type = 2 };
            SecBufferDesc clientToken = new() { Count = 1, Buffers = &cb }, serverToken = new() { Count = 1, Buffers = &sb };
            int first = InitializeSecurityContextW(ref outbound, null, null, 0x800, 0, 0x10, null, 0, &client, &clientToken, out _, out _);
            haveClient = first >= 0;
            if (first != Continue) return false;
            int challenge = AcceptSecurityContext(ref inbound, null, &clientToken, 0x800, 0x10, &server, &serverToken, out _, out _);
            haveServer = challenge >= 0;
            if (challenge != Continue) return false;
            cb.Size = capacity;
            if (InitializeSecurityContextW(ref outbound, &client, null, 0x800, 0, 0x10, &serverToken, 0, &client, &clientToken, out _, out _) != 0) return false;
            sb.Size = capacity;
            if (AcceptSecurityContext(ref inbound, &server, &clientToken, 0x800, 0x10, &server, &serverToken, out _, out _) != 0) return false;
            if (QuerySecurityContextToken(ref server, out var token) != 0) return false;
            using (token)
            using (var verified = new WindowsIdentity(token.DangerousGetHandle()))
            using (var current = WindowsIdentity.GetCurrent())
                return verified.User is { } sid && current.User?.Equals(sid) == true;
        }
        finally
        {
            if (haveServer) DeleteSecurityContext(ref server);
            if (haveClient) DeleteSecurityContext(ref client);
            if (haveInbound) FreeCredentialsHandle(ref inbound);
            if (haveOutbound) FreeCredentialsHandle(ref outbound);
            CryptographicOperations.ZeroMemory(clientBytes);
            CryptographicOperations.ZeroMemory(serverBytes);
        }
    }
}
