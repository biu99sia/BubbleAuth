using Microsoft.Win32;
using System.Windows.Threading;
using BubbleAuth.App.Interop;
using BubbleAuth.Core.Models;

namespace BubbleAuth.App.Services;

internal sealed class IdleMonitorService : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly AppSettings settings;
    private readonly DispatcherTimer timer;
    private bool disposed;
    internal event Action? LockRequested;

    internal IdleMonitorService(Dispatcher dispatcher, AppSettings settings)
    {
        this.dispatcher = dispatcher;
        this.settings = settings;
        timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += CheckIdle;
        SystemEvents.SessionSwitch += SessionChanged;
        Refresh();
    }

    internal void Refresh() => timer.IsEnabled = settings.IdleAutoLockMinutes > 0;
    private void CheckIdle(object? sender, EventArgs e)
    {
        if (settings.IdleAutoLockMinutes <= 0) return;
        NativeMethods.LastInput input = new() { Size = 8 };
        if (NativeMethods.GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount - input.Time) >= settings.IdleAutoLockMinutes * 60000L)
            LockRequested?.Invoke();
    }
    private void SessionChanged(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.RemoteDisconnect or SessionSwitchReason.ConsoleDisconnect)
            dispatcher.BeginInvoke(DispatcherPriority.Send, () => { if (!disposed && settings.LockOnSessionSwitch) LockRequested?.Invoke(); });
    }
    public void Dispose()
    {
        disposed = true;
        SystemEvents.SessionSwitch -= SessionChanged;
        timer.Stop();
        timer.Tick -= CheckIdle;
    }
}
