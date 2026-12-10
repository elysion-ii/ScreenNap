using ScreenNap.Blackout;
using ScreenNap.Monitors;
using ScreenNap.Native;

namespace ScreenNap.Tests.Blackout;

internal sealed class FakeBlackoutWindow : IBlackoutWindow
{
    internal const int FailureError = 1462;

    internal FakeBlackoutWindow(MonitorInfo monitor)
    {
        DevicePath = monitor.DevicePath;
        FriendlyName = monitor.FriendlyName;
        Identity = monitor.Identity;
        Bounds = monitor.Bounds;
    }

    public string DevicePath { get; }
    public string FriendlyName { get; }
    public MonitorIdentity? Identity { get; }
    public bool UserDismissed { get; private set; }
    public Action<IBlackoutWindow>? OnDestroyed { get; set; }
    public Action<IBlackoutWindow>? OnDismissFailed { get; set; }
    internal RECT Bounds { get; private set; }
    internal bool IsOpen { get; private set; } = true;
    internal bool DestroySucceeds { get; set; } = true;
    internal int DestroyCalls { get; private set; }

    public bool Destroy(out int win32Error)
    {
        DestroyCalls++;
        win32Error = DestroySucceeds ? 0 : FailureError;
        if (!DestroySucceeds)
            return false;

        IsOpen = false;
        OnDestroyed?.Invoke(this);
        return true;
    }

    public void MoveTo(RECT bounds) => Bounds = bounds;

    // The user's double-click or right-click on the window, as BlackoutWindow handles it
    // (specification WIN-4, ERR-4)
    internal void DismissByUser()
    {
        UserDismissed = true;
        if (Destroy(out _))
            return;

        UserDismissed = false;
        OnDismissFailed?.Invoke(this);
    }
}
