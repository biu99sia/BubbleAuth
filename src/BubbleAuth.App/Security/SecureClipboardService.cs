using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Threading;
using BubbleAuth.App.Interop;
using static BubbleAuth.App.Interop.NativeMethods;

namespace BubbleAuth.App.Security;

internal sealed class SecureClipboardService : IDisposable
{
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE_ZEROINIT = 0x0042;
    private static readonly uint ExcludeMonitorFormat = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");
    private static readonly uint ClipboardHistoryFormat = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
    private static readonly uint CloudClipboardFormat = RegisterClipboardFormatW("CanUploadToCloudClipboard");

    private byte[]? hash;
    private readonly DispatcherTimer timer = new();

    internal SecureClipboardService() => timer.Tick += (_, _) => ClearIfMatching();

    internal unsafe void Copy(string code, int seconds)
    {
        nint owner = App.Current is App { Bubble: { } bubble } ? MultiMonitorHelper.Handle(bubble) : 0;
        bool opened = false;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (OpenClipboard(owner)) { opened = true; break; }
            Thread.Sleep(15);
        }
        if (!opened)
            throw new ExternalException("Clipboard is busy.", Marshal.GetLastWin32Error());

        try
        {
            if (!EmptyClipboard())
                throw new ExternalException("EmptyClipboard failed.", Marshal.GetLastWin32Error());

            SetGlobalData(CF_UNICODETEXT, MemoryMarshal.AsBytes(code.AsSpan()), extraZeroBytes: 2);
            Span<byte> zeroDword = stackalloc byte[4];
            if (ExcludeMonitorFormat != 0) SetGlobalData(ExcludeMonitorFormat, zeroDword);
            if (ClipboardHistoryFormat != 0) SetGlobalData(ClipboardHistoryFormat, zeroDword);
            if (CloudClipboardFormat != 0) SetGlobalData(CloudClipboardFormat, zeroDword);
        }
        finally { CloseClipboard(); }

        Forget();
        hash = SHA256.HashData(MemoryMarshal.AsBytes(code.AsSpan()));
        timer.Interval = TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 3600));
        timer.Start();
    }

    private static unsafe void SetGlobalData(uint format, ReadOnlySpan<byte> payload, int extraZeroBytes = 0)
    {
        int totalBytes = checked(payload.Length + extraZeroBytes);
        nint hGlobal = GlobalAlloc(GMEM_MOVEABLE_ZEROINIT, (nuint)totalBytes);
        if (hGlobal == 0)
            throw new ExternalException("GlobalAlloc failed.", Marshal.GetLastWin32Error());

        bool transferredToOs = false;
        try
        {
            nint ptr = GlobalLock(hGlobal);
            if (ptr == 0)
                throw new ExternalException("GlobalLock failed.", Marshal.GetLastWin32Error());
            try
            {
                payload.CopyTo(new Span<byte>((void*)ptr, totalBytes));
            }
            finally { GlobalUnlock(hGlobal); }

            if (SetClipboardData(format, hGlobal) == 0)
                throw new ExternalException("SetClipboardData failed.", Marshal.GetLastWin32Error());
            transferredToOs = true;
        }
        finally
        {
            if (!transferredToOs)
            {
                nint ptr = GlobalLock(hGlobal);
                if (ptr != 0)
                {
                    try { CryptographicOperations.ZeroMemory(new Span<byte>((void*)ptr, totalBytes)); }
                    finally { GlobalUnlock(hGlobal); }
                }
                GlobalFree(hGlobal);
            }
        }
    }

    internal unsafe void ClearIfMatching()
    {
        if (hash == null) return;
        // Compare and empty while owning the clipboard so another app cannot replace the text between the two operations.
        if (!OpenClipboard(0)) { Retry(); return; }
        try
        {
            nint handle = GetClipboardData(13); // CF_UNICODETEXT
            if (handle != 0)
            {
                nint data = GlobalLock(handle);
                if (data == 0) { Retry(); return; }
                bool matches;
                try
                {
                    // OTPs have six or eight digits. Read at most nine chars including the NUL terminator.
                    var chars = new ReadOnlySpan<char>((void*)data, (int)Math.Min((ulong)GlobalSize(handle) / 2, 9UL));
                    int end = chars.IndexOf('\0');
                    matches = end is 6 or 8 && CryptographicOperations.FixedTimeEquals(hash, SHA256.HashData(MemoryMarshal.AsBytes(chars[..end])));
                }
                finally { GlobalUnlock(handle); }
                if (matches && !EmptyClipboard()) { Retry(); return; }
            }
            Forget();
        }
        finally { CloseClipboard(); }
    }

    private void Retry() { timer.Interval = TimeSpan.FromMilliseconds(200); timer.Start(); }
    private void Forget()
    {
        timer.Stop();
        if (hash != null) CryptographicOperations.ZeroMemory(hash);
        hash = null;
    }

    public void Dispose()
    {
        for (int i = 0; hash != null && i < 10; i++)
        {
            ClearIfMatching();
            if (hash != null) Thread.Sleep(20);
        }
        Forget();
    }
}
