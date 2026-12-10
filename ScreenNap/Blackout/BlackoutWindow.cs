using ScreenNap.Logging;
using ScreenNap.Monitors;
using ScreenNap.Native;

namespace ScreenNap.Blackout;

internal sealed class BlackoutWindow : IBlackoutWindow
{
    private const nuint TopmostTimerId = 1;
    private const uint TopmostIntervalMs = 1000;

    private readonly IWindowApi _api;
    private readonly CursorIdleTracker _cursorIdleTracker;
    private readonly Action _raised;
    private IntPtr _handle;

    internal BlackoutWindow(IWindowApi api, IntPtr handle, MonitorInfo monitor, long createdTick, Action raised)
    {
        _api = api;
        _raised = raised;
        _handle = handle;
        DevicePath = monitor.DevicePath;
        FriendlyName = monitor.FriendlyName;
        Identity = monitor.Identity;
        _cursorIdleTracker = new CursorIdleTracker(createdTick);
    }

    public string DevicePath { get; }
    public string FriendlyName { get; }
    public MonitorIdentity? Identity { get; }
    public bool UserDismissed { get; private set; }
    public Action<IBlackoutWindow>? OnDestroyed { get; set; }
    public Action<IBlackoutWindow>? OnDismissFailed { get; set; }

    // The blackout works without the timer; it only stops reasserting its topmost position
    // (specification WIN-3, ERR-9)
    internal void StartTopmostMaintenance()
    {
        if (!_api.SetTimer(_handle, TopmostTimerId, TopmostIntervalMs))
            Logger.Warn($"SetTimer failed for blackout window {DevicePath}", _api.LastError);
    }

    public bool Destroy(out int win32Error)
    {
        win32Error = 0;
        if (_handle == IntPtr.Zero || _api.DestroyWindow(_handle))
            return true;

        win32Error = _api.LastError;
        return false;
    }

    public void MoveTo(RECT bounds)
    {
        if (!_api.SetWindowPos(_handle, IntPtr.Zero,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height,
            WindowStyles.SWP_NOZORDER | WindowStyles.SWP_NOACTIVATE))
        {
            Logger.Warn($"SetWindowPos failed to fit blackout window {DevicePath} to its monitor", _api.LastError);
        }
    }

    internal nint HandleMessage(uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case WindowStyles.WM_TIMER when wParam == TopmostTimerId:
                if (!_api.SetWindowPos(_handle, WindowStyles.HWND_TOPMOST,
                    0, 0, 0, 0,
                    WindowStyles.SWP_NOMOVE | WindowStyles.SWP_NOSIZE | WindowStyles.SWP_NOACTIVATE))
                {
                    Logger.Warn($"SetWindowPos failed for blackout window {DevicePath}", _api.LastError);
                }
                else
                {
                    _raised();
                }

                if (_cursorIdleTracker.OnTimerTick(Environment.TickCount64) == CursorAction.Hide)
                    _api.SetCursor(IntPtr.Zero);
                return 0;

            case WindowStyles.WM_MOUSEMOVE:
                int x = MessageParameter.SignedLowWord(lParam);
                int y = MessageParameter.SignedHighWord(lParam);
                if (_cursorIdleTracker.OnMouseMove(x, y, Environment.TickCount64) == CursorAction.Show)
                {
                    IntPtr cursor = _api.LoadSystemCursor(WindowStyles.IDC_ARROW);
                    if (cursor != IntPtr.Zero)
                        _api.SetCursor(cursor);
                    else
                        Logger.Warn($"LoadCursorW failed to show the cursor over blackout window {DevicePath}", _api.LastError);
                }
                return 0;

            case WindowStyles.WM_SETCURSOR:
                if (MessageParameter.LowWord(lParam) == WindowStyles.HTCLIENT && _cursorIdleTracker.IsHidden)
                {
                    _api.SetCursor(IntPtr.Zero);
                    return 1;
                }
                break;

            case WindowStyles.WM_LBUTTONDBLCLK:
                Dismiss("double-click");
                return 0;

            // Right-click also dismisses (safety: allows recovery when main monitor is blacked out)
            case WindowStyles.WM_RBUTTONUP:
                Dismiss("right-click");
                return 0;

            // Another process cannot close a blackout the user wants (specification WIN-6)
            case WindowStyles.WM_CLOSE:
                return 0;

            case WindowStyles.WM_DESTROY:
                if (!_api.KillTimer(_handle, TopmostTimerId))
                    Logger.Warn($"KillTimer failed for blackout window {DevicePath}", _api.LastError);
                Logger.Info($"Blackout window destroyed: {DevicePath}");
                _handle = IntPtr.Zero;
                OnDestroyed?.Invoke(this);
                return 0;
        }

        return _api.DefWindowProc(_handle, msg, wParam, lParam);
    }

    // A window that stays was not dismissed, so a later close for another reason keeps the
    // monitor desired (specification ERR-4, INV-4)
    private void Dismiss(string gesture)
    {
        UserDismissed = true;
        if (_api.DestroyWindow(_handle))
            return;

        UserDismissed = false;
        Logger.Error($"DestroyWindow failed after {gesture} on blackout window {DevicePath}", _api.LastError);
        OnDismissFailed?.Invoke(this);
    }
}
