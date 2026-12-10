using ScreenNap.Monitors;
using ScreenNap.Native;

namespace ScreenNap.Blackout;

internal interface IBlackoutWindow
{
    string DevicePath { get; }
    string FriendlyName { get; }
    MonitorIdentity? Identity { get; }
    bool UserDismissed { get; }
    Action<IBlackoutWindow>? OnDestroyed { get; set; }
    // Called when the user's dismissal on the window cannot close it (specification ERR-4)
    Action<IBlackoutWindow>? OnDismissFailed { get; set; }
    // False when the window cannot be closed, with the Win32 error; the caller logs it at the
    // level its own situation calls for (specification ERR-9)
    bool Destroy(out int win32Error);

    // Fits the window to the bounds without changing its place in the z-order or activating it;
    // a failure is logged and the window keeps its bounds (specification DISP-7)
    void MoveTo(RECT bounds);
}
