using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BubbleAuth.App.Interop;

internal static unsafe class NativeMethods
{
    internal const uint SWP_NOSIZE = 1, SWP_NOZORDER = 4, SWP_NOACTIVATE = 16;
    internal const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;

    [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] internal struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] internal struct LastInput { public uint Size, Time; }
    internal delegate bool MonitorCallback(nint monitor, nint dc, ref Rect bounds, nint data);

    [DllImport("user32")] internal static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32")] internal static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32", ExactSpelling = true)] internal static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32")] internal static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);
    [DllImport("shcore")] internal static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32", SetLastError = true)] internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", SetLastError = true)] internal static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32", SetLastError = true)] internal static extern bool GetCursorPos(out Point point);
    [DllImport("user32", SetLastError = true)] internal static extern bool SetWindowDisplayAffinity(nint hwnd, uint affinity);
    [DllImport("user32", SetLastError = true)] internal static extern bool GetWindowDisplayAffinity(nint hwnd, out uint affinity);
    [DllImport("user32")] internal static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32", EntryPoint = "GetWindowLongW")] internal static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32", EntryPoint = "SetWindowLongW")] internal static extern int SetWindowLong(nint hwnd, int index, int value);
    [DllImport("user32")] internal static extern bool DestroyIcon(nint icon);
    [DllImport("user32", SetLastError = true)] internal static extern bool OpenClipboard(nint owner);
    [DllImport("user32")] internal static extern bool CloseClipboard();
    [DllImport("user32", SetLastError = true)] internal static extern bool EmptyClipboard();
    [DllImport("user32")] internal static extern nint GetClipboardData(uint format);
    [DllImport("user32", SetLastError = true)] internal static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)] internal static extern uint RegisterClipboardFormatW(string format);
    [DllImport("kernel32", SetLastError = true)] internal static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32", SetLastError = true)] internal static extern nint GlobalFree(nint handle);
    [DllImport("kernel32")] internal static extern nint GlobalLock(nint handle);
    [DllImport("kernel32")] internal static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32")] internal static extern nuint GlobalSize(nint handle);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct CredUiInfo { public int Size; public nint Parent; public string Message, Caption; public nint Banner; }
    [DllImport("credui", ExactSpelling = true)]
    internal static extern uint CredUIPromptForWindowsCredentialsW(ref CredUiInfo info, uint error, ref uint package,
        nint input, uint inputSize, out nint output, out uint outputSize, ref int save, uint flags);
    [DllImport("credui", ExactSpelling = true, SetLastError = true)]
    internal static extern bool CredUnPackAuthenticationBufferW(uint flags, nint buffer, uint size,
        char* user, ref uint userSize, char* domain, ref uint domainSize, char* password, ref uint passwordSize);

    [StructLayout(LayoutKind.Sequential)] internal struct SecHandle { public nint Lower, Upper; }
    [StructLayout(LayoutKind.Sequential)] internal struct SecBuffer { public int Size, Type; public byte* Data; }
    [StructLayout(LayoutKind.Sequential)] internal struct SecBufferDesc { public int Version, Count; public SecBuffer* Buffers; }
    [StructLayout(LayoutKind.Sequential)] internal struct Identity
    {
        public char* User; public uint UserLength; public char* Domain; public uint DomainLength;
        public char* Password; public uint PasswordLength, Flags;
    }
    [DllImport("secur32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    internal static extern int AcquireCredentialsHandleW(string? principal, string package, uint use, nint logonId,
        Identity* identity, nint callback, nint argument, out SecHandle credentials, out long expires);
    [DllImport("secur32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    internal static extern int InitializeSecurityContextW(ref SecHandle credentials, SecHandle* context, string? target,
        uint flags, uint reserved, uint representation, SecBufferDesc* input, uint reserved2, SecHandle* next,
        SecBufferDesc* output, out uint attributes, out long expires);
    [DllImport("secur32")]
    internal static extern int AcceptSecurityContext(ref SecHandle credentials, SecHandle* context, SecBufferDesc* input,
        uint flags, uint representation, SecHandle* next, SecBufferDesc* output, out uint attributes, out long expires);
    [DllImport("secur32")] internal static extern int QuerySecurityContextToken(ref SecHandle context, out SafeAccessTokenHandle token);
    [DllImport("secur32")] internal static extern int FreeCredentialsHandle(ref SecHandle credentials);
    [DllImport("secur32")] internal static extern int DeleteSecurityContext(ref SecHandle context);
}
