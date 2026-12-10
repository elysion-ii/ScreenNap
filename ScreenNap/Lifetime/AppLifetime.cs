using System.Globalization;
using ScreenNap.Blackout;
using ScreenNap.Hotkeys;
using ScreenNap.Identify;
using ScreenNap.Logging;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Resources;
using ScreenNap.Tray;
using ScreenNap.Versioning;

namespace ScreenNap.Lifetime;

// Starts ScreenNap, routes the hidden message window's messages to the features, and shuts
// ScreenNap down (specification LIFE-1 to LIFE-3, ERR-1, ERR-2, ERR-12)
internal sealed class AppLifetime
{
    // How long and how often startup tries to add the tray icon before the taskbar is ready
    // (specification ERR-2); its own ID on the message window, apart from the display debounce
    private const nuint TrayRetryTimerId = 5;
    private const uint TrayRetryIntervalMs = 1000;
    private const int TrayRetryAttempts = 60;
    internal const string MessageWindowClassName = "ScreenNap_MessageWindow";

    private readonly ILifetimeApi _lifetimeApi;
    private readonly IWindowApi _windowApi;
    private readonly ITrayIconApi _trayIconApi;
    private readonly IPopupMenuApi _menuApi;
    private readonly IHotkeyApi _hotkeyApi;
    private readonly IOverlayPaintApi _overlayPaintApi;
    private readonly Func<MonitorEnumeration> _enumerateMonitors;
    private readonly CultureInfo _culture;
    private readonly WindowClass _messageWindowClass;
    private uint _taskbarCreatedMessage;
    private int _trayRetriesLeft;
    private bool _hotkeysRegistered;
    private Features? _features;

    internal AppLifetime(
        ILifetimeApi lifetimeApi,
        IWindowApi windowApi,
        ITrayIconApi trayIconApi,
        IPopupMenuApi menuApi,
        IHotkeyApi hotkeyApi,
        IOverlayPaintApi overlayPaintApi,
        Func<MonitorEnumeration> enumerateMonitors,
        CultureInfo culture)
    {
        _lifetimeApi = lifetimeApi;
        _windowApi = windowApi;
        _trayIconApi = trayIconApi;
        _menuApi = menuApi;
        _hotkeyApi = hotkeyApi;
        _overlayPaintApi = overlayPaintApi;
        _enumerateMonitors = enumerateMonitors;
        _culture = culture;
        _messageWindowClass = new WindowClass(MessageWindowClassName, 0, MessageWndProc, windowApi);
    }

    internal void Run()
    {
        SingleInstanceState instance = _lifetimeApi.AcquireSingleInstance(out IDisposable? instanceLock);
        using IDisposable? heldLock = instanceLock;
        if (instance == SingleInstanceState.CheckFailed)
        {
            ShowFailure(Strings.NotifyStartFailed(_culture));
            return;
        }

        if (instance == SingleInstanceState.HeldByAnotherInstance)
        {
            if (!_lifetimeApi.ShowMessage(
                Strings.NotifyAlreadyRunning(_culture),
                Strings.NotifyTitle(_culture),
                WindowStyles.MB_OK | WindowStyles.MB_ICONINFORMATION))
            {
                Logger.Error("MessageBoxW failed for the single-instance notification", _lifetimeApi.LastError);
            }
            return;
        }

        Logger.Info($"Application started (v{AppVersion.Current})");

        _taskbarCreatedMessage = _lifetimeApi.RegisterWindowMessage(WindowStyles.TaskbarCreatedMessage);
        if (_taskbarCreatedMessage == 0)
            Logger.Warn("RegisterWindowMessageW failed for TaskbarCreated; the tray icon is not added again after the taskbar is recreated", _lifetimeApi.LastError);

        IntPtr hInstance = _windowApi.GetModuleHandle();
        if (hInstance == IntPtr.Zero)
        {
            Logger.Error("GetModuleHandleW failed", _windowApi.LastError);
            ShowFailure(Strings.NotifyStartFailed(_culture));
            return;
        }

        if (!_messageWindowClass.Register(hInstance, IntPtr.Zero, IntPtr.Zero))
        {
            Logger.Error("RegisterClassExW failed for message window", _windowApi.LastError);
            ShowFailure(Strings.NotifyStartFailed(_culture));
            return;
        }

        IntPtr messageWindow = _windowApi.CreateWindow(0, _messageWindowClass.Name, string.Empty, 0, 0, 0, 0, 0, hInstance);
        if (messageWindow == IntPtr.Zero)
        {
            Logger.Error("CreateWindowExW failed for message window", _windowApi.LastError);
            if (!_messageWindowClass.Unregister(hInstance))
                Logger.Warn("UnregisterClassW failed after message window creation failure", _windowApi.LastError);
            ShowFailure(Strings.NotifyStartFailed(_culture));
            return;
        }

        Features features = CreateFeatures(messageWindow);
        _features = features;

        switch (features.TrayIcon.Create())
        {
            case TrayIconCreation.Created:
                RegisterHotkeysOnce(messageWindow, features);
                RunMessageLoop();
                break;

            case TrayIconCreation.NotAdded when StartTrayRetry(messageWindow):
                RunMessageLoop();
                break;

            default:
                // Without the tray icon the user has no way to open the menu or exit (specification ERR-2)
                ShowFailure(Strings.NotifyTrayFailed(_culture));
                break;
        }

        Shutdown(features, messageWindow, hInstance);
    }

    // Without messages ScreenNap can react to no input (specification ERR-12)
    private void RunMessageLoop()
    {
        if (!_lifetimeApi.RunMessageLoop())
        {
            Logger.Error("GetMessageW failed; ScreenNap can no longer receive messages", _lifetimeApi.LastError);
            ShowFailure(Strings.NotifyStopped(_culture));
        }
    }

    // The taskbar may not be ready yet, as at sign-in, or may have just been recreated: adding
    // the icon is tried again (specification ERR-2, TRAY-5)
    private bool StartTrayRetry(IntPtr messageWindow)
    {
        if (!_windowApi.SetTimer(messageWindow, TrayRetryTimerId, TrayRetryIntervalMs))
        {
            Logger.Error("SetTimer failed for the tray icon retry", _windowApi.LastError);
            return false;
        }

        Logger.Warn($"The tray icon could not be added; trying again every second for {TrayRetryAttempts} seconds");
        _trayRetriesLeft = TrayRetryAttempts;
        return true;
    }

    // One second of the retry has passed; only these ticks count toward its end (ERR-2)
    private void OnTrayRetryTimer(IntPtr messageWindow, Features features)
    {
        if (TryAddTrayIcon(messageWindow, features))
            return;

        if (--_trayRetriesLeft > 0)
            return;

        StopTrayRetry(messageWindow);
        Logger.Error($"The tray icon could not be added within {TrayRetryAttempts} seconds");
        StopForMissingTrayIcon();
    }

    // The taskbar was created: during a retry this is one extra try that does not shorten it;
    // otherwise the icon is added again, with a retry when that fails (ERR-2, TRAY-5)
    private void OnTaskbarCreated(IntPtr messageWindow, Features features)
    {
        if (_trayRetriesLeft > 0)
        {
            TryAddTrayIcon(messageWindow, features);
            return;
        }

        if (!features.TrayIcon.Restore(features.BlackoutManager.ActiveCount) && !StartTrayRetry(messageWindow))
            StopForMissingTrayIcon();
    }

    private bool TryAddTrayIcon(IntPtr messageWindow, Features features)
    {
        if (!features.TrayIcon.Restore(features.BlackoutManager.ActiveCount))
            return false;

        StopTrayRetry(messageWindow);
        RegisterHotkeysOnce(messageWindow, features);
        return true;
    }

    // Without the tray icon the user has no way to open the menu or exit (specification ERR-2)
    private void StopForMissingTrayIcon()
    {
        ShowFailure(Strings.NotifyTrayFailed(_culture));
        _lifetimeApi.PostQuit();
    }

    // The hotkeys are registered once the icon is first added; adding it again after the
    // taskbar is recreated keeps them (specification ERR-2)
    private void RegisterHotkeysOnce(IntPtr messageWindow, Features features)
    {
        if (_hotkeysRegistered)
            return;

        features.Hotkeys.Register(messageWindow);
        _hotkeysRegistered = true;
    }

    private void StopTrayRetry(IntPtr messageWindow)
    {
        _trayRetriesLeft = 0;
        if (!_windowApi.KillTimer(messageWindow, TrayRetryTimerId))
            Logger.Warn("KillTimer failed for the tray icon retry", _windowApi.LastError);
    }

    private Features CreateFeatures(IntPtr messageWindow)
    {
        var trayIcon = new TrayIcon(messageWindow, _culture, _trayIconApi);
        var blackoutWindows = new BlackoutWindowFactory(_windowApi);
        var blackoutManager = new BlackoutManager(blackoutWindows, trayIcon, _culture);
        blackoutManager.ActiveCountChanged += () => trayIcon.UpdateState(blackoutManager.ActiveCount);
        var overlays = new IdentifyOverlay(_windowApi, _overlayPaintApi);
        // A blackout that takes the top of the topmost band puts the overlays back above it (IDN-7)
        blackoutWindows.WindowRaised += overlays.RaiseAll;
        var identifier = new MonitorIdentifier(overlays, trayIcon, _enumerateMonitors, _culture);

        return new Features(
            trayIcon,
            blackoutWindows,
            blackoutManager,
            new ContextMenu(blackoutManager, _enumerateMonitors, _menuApi, trayIcon, _lifetimeApi.PostQuit, _culture),
            new HotkeyManager(blackoutManager, identifier, trayIcon, _enumerateMonitors, _hotkeyApi, _culture),
            overlays,
            new DisplayChangeDebounce(_windowApi, blackoutManager, _enumerateMonitors));
    }

    // Cleanup failures are logged and never shown to the user (specification ERR-10)
    private void Shutdown(Features features, IntPtr messageWindow, IntPtr hInstance)
    {
        Logger.Info("Application exiting");
        if (_trayRetriesLeft > 0)
            StopTrayRetry(messageWindow);
        features.DisplayChange.Stop(messageWindow);
        features.Hotkeys.Unregister(messageWindow);
        features.TrayIcon.Remove();
        features.BlackoutManager.CloseAllAtExit();
        features.Overlays.DismissAll();
        if (!_windowApi.DestroyWindow(messageWindow))
            Logger.Warn("DestroyWindow failed for message window", _windowApi.LastError);
        features.BlackoutWindows.UnregisterClass(hInstance);
        features.Overlays.UnregisterClass(hInstance);
        if (!_messageWindowClass.Unregister(hInstance))
            Logger.Warn("UnregisterClassW failed for message window", _windowApi.LastError);
    }

    // A failure that stops ScreenNap ends it even when its message cannot be shown
    // (specification LIFE-2, ERR-1, ERR-2, ERR-12)
    private void ShowFailure(string message)
    {
        if (!_lifetimeApi.ShowMessage(message, Strings.NotifyTitle(_culture), WindowStyles.MB_OK | WindowStyles.MB_ICONERROR))
            Logger.Error("MessageBoxW failed for a failure notification", _lifetimeApi.LastError);
    }

    private nint MessageWndProc(IntPtr hWnd, uint msg, nuint wParam, nint lParam)
    {
        // A close request from another process ends the message loop and leaves the window to
        // the shutdown, which still needs it to release the hotkeys (specification LIFE-5)
        if (msg == WindowStyles.WM_CLOSE)
        {
            _lifetimeApi.PostQuit();
            return 0;
        }

        // Messages that arrive while CreateWindowExW is still running precede the features
        if (_features is not { } features)
            return _windowApi.DefWindowProc(hWnd, msg, wParam, lParam);

        // A failed registration leaves zero, the value of WM_NULL, which the menu posts (TRAY-5)
        if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            OnTaskbarCreated(hWnd, features);
            return 0;
        }

        switch (msg)
        {
            case WindowStyles.WM_TRAYICON:
                uint eventMsg = MessageParameter.LowWord(lParam);
                if (eventMsg == WindowStyles.WM_LBUTTONUP || eventMsg == WindowStyles.WM_RBUTTONUP)
                    features.ContextMenu.Show(hWnd);
                return 0;

            case WindowStyles.WM_COMMAND:
                features.ContextMenu.HandleCommand((int)MessageParameter.LowWord(wParam));
                return 0;

            case WindowStyles.WM_HOTKEY:
                features.Hotkeys.HandleHotkey((int)wParam);
                return 0;

            case WindowStyles.WM_DISPLAYCHANGE:
                features.DisplayChange.OnDisplayChange(hWnd);
                return 0;

            case WindowStyles.WM_TIMER when wParam == TrayRetryTimerId:
                OnTrayRetryTimer(hWnd, features);
                return 0;

            case WindowStyles.WM_TIMER when wParam == DisplayChangeDebounce.TimerId:
                features.DisplayChange.OnTimer(hWnd);
                return 0;
        }

        return _windowApi.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private sealed record Features(
        TrayIcon TrayIcon,
        BlackoutWindowFactory BlackoutWindows,
        BlackoutManager BlackoutManager,
        ContextMenu ContextMenu,
        HotkeyManager Hotkeys,
        IdentifyOverlay Overlays,
        DisplayChangeDebounce DisplayChange);
}
