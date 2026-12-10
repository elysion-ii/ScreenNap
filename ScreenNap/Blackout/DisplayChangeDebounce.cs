using ScreenNap.Logging;
using ScreenNap.Monitors;
using ScreenNap.Native;

namespace ScreenNap.Blackout;

// Waits for a burst of display changes to settle before reconciling (specification DISP-1)
internal sealed class DisplayChangeDebounce
{
    internal const nuint TimerId = 4;
    private const uint DelayMs = 500;

    private readonly IWindowApi _api;
    private readonly BlackoutManager _manager;
    private readonly Func<MonitorEnumeration> _enumerateMonitors;
    // Whether a started wait has not reconciled yet; a timer that could not be stopped keeps
    // firing, and its later firings reconcile nothing
    private bool _waiting;

    internal DisplayChangeDebounce(IWindowApi api, BlackoutManager manager, Func<MonitorEnumeration> enumerateMonitors)
    {
        _api = api;
        _manager = manager;
        _enumerateMonitors = enumerateMonitors;
    }

    // Setting the timer again restarts its delay, so only the last change of a burst reconciles
    internal void OnDisplayChange(IntPtr hwnd)
    {
        if (_api.SetTimer(hwnd, TimerId, DelayMs))
            _waiting = true;
        else
            Logger.Warn("SetTimer failed for display-change debounce; this display change is not reconciled", _api.LastError);
    }

    // At shutdown a wait still running is ended (docs/rules/ScreenNap.md, Win32 Resource Cleanup)
    internal void Stop(IntPtr hwnd)
    {
        if (_waiting && !_api.KillTimer(hwnd, TimerId))
            Logger.Warn("KillTimer failed for display-change debounce at shutdown", _api.LastError);
        _waiting = false;
    }

    internal void OnTimer(IntPtr hwnd)
    {
        if (!_api.KillTimer(hwnd, TimerId))
            Logger.Warn("KillTimer failed for display-change debounce", _api.LastError);
        if (!_waiting)
            return;

        _waiting = false;
        Logger.Info("Display configuration changed (debounced)");
        _manager.Reconcile(_enumerateMonitors());
    }
}
