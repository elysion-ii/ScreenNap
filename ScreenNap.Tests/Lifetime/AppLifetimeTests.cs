using System.Globalization;
using ScreenNap.Blackout;
using ScreenNap.Hotkeys;
using ScreenNap.Identify;
using ScreenNap.Lifetime;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Resources;
using ScreenNap.Tests.TestDoubles;
using ScreenNap.Tray;
using Xunit;

namespace ScreenNap.Tests.Lifetime;

public sealed class AppLifetimeTests
{
    private const string MessageWindowClass = AppLifetime.MessageWindowClassName;
    private const string BlackoutClass = BlackoutWindowFactory.ClassName;
    private const string OverlayClass = IdentifyOverlay.ClassName;
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");
    private static readonly MonitorInfo s_monitor = new(
        @"\\.\DISPLAY1", "Monitor", new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }, true, MonitorIdentity.For(null, "connection 1"));

    [Fact]
    [Trait("Requirement", "LIFE-1")]
    [Trait("Requirement", "LIFE-3")]
    [Trait("Requirement", "INV-5")]
    internal void Run_NoOtherInstance_RunsWithTheTrayIconAndHotkeysThenReleasesEverything()
    {
        var harness = new Harness();
        bool trayShownWhileRunning = false;
        int hotkeysWhileRunning = 0;
        harness.Lifetime.Loop = () =>
        {
            trayShownWhileRunning = harness.Tray.IconShown;
            hotkeysWhileRunning = harness.Hotkeys.Registered.Count;
        };

        harness.Run();

        Assert.Equal(1, harness.Lifetime.LoopRuns);
        Assert.True(trayShownWhileRunning);
        Assert.Equal(HotkeyInterpreter.HotkeyIds.Count, hotkeysWhileRunning);
        Assert.Empty(harness.Lifetime.Messages);
        Assert.False(harness.Tray.IconShown);
        Assert.Empty(harness.Hotkeys.Registered);
        Assert.False(harness.Windows.Windows[harness.MessageWindow].IsAlive);
        Assert.Contains(MessageWindowClass, harness.Windows.UnregisteredClasses);
        Assert.True(harness.Lifetime.MutexReleased);
    }

    [Fact]
    [Trait("Requirement", "LIFE-2")]
    internal void Run_AnotherInstanceRuns_ShowsTheMessageAndEndsWithoutStarting()
    {
        var harness = new Harness();
        harness.Lifetime.Instance = SingleInstanceState.HeldByAnotherInstance;

        harness.Run();

        (string text, string caption, uint type) = Assert.Single(harness.Lifetime.Messages);
        Assert.Equal(Strings.NotifyAlreadyRunning(s_english), text);
        Assert.Equal(Strings.NotifyTitle(s_english), caption);
        Assert.Equal(WindowStyles.MB_ICONINFORMATION, type & WindowStyles.MB_ICONINFORMATION);
        Assert.Empty(harness.Windows.Windows);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    [Fact]
    [Trait("Requirement", "LIFE-2")]
    internal void Run_AnotherInstanceRunsAndTheMessageCannotBeShown_LogsItAndEndsAsAfterTheMessage()
    {
        var harness = new Harness();
        harness.Lifetime.Instance = SingleInstanceState.HeldByAnotherInstance;
        harness.Lifetime.MessageBoxFails = true;
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", $"MessageBoxW failed for the single-instance notification (Win32 error: {FakeLifetimeApi.FailureError})");
        Assert.Empty(harness.Windows.Windows);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    [Fact]
    [Trait("Requirement", "LIFE-2")]
    [Trait("Requirement", "ERR-1")]
    internal void Run_SingleInstanceCheckFails_ShowsTheStartupFailureAndEndsWithoutStarting()
    {
        var harness = new Harness();
        harness.Lifetime.Instance = SingleInstanceState.CheckFailed;

        harness.Run();

        (string text, _, uint type) = Assert.Single(harness.Lifetime.Messages);
        Assert.Equal(Strings.NotifyStartFailed(s_english), text);
        Assert.Equal(WindowStyles.MB_ICONERROR, type & WindowStyles.MB_ICONERROR);
        Assert.Empty(harness.Windows.Windows);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    [Theory]
    [Trait("Requirement", "ERR-1")]
    [InlineData(StartupStep.ModuleHandle, "GetModuleHandleW failed")]
    [InlineData(StartupStep.ClassRegistration, "RegisterClassExW failed for message window")]
    [InlineData(StartupStep.WindowCreation, "CreateWindowExW failed for message window")]
    internal void Run_HiddenWindowCannotBeCreated_LogsItShowsTheStartupFailureAndStops(StartupStep failingStep, string logged)
    {
        var harness = new Harness();
        harness.Fail(failingStep);
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", logged);
        (string text, _, uint type) = Assert.Single(harness.Lifetime.Messages);
        Assert.Equal(Strings.NotifyStartFailed(s_english), text);
        Assert.Equal(WindowStyles.MB_ICONERROR, type & WindowStyles.MB_ICONERROR);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
        Assert.Empty(harness.Tray.Calls);
        Assert.Empty(harness.Hotkeys.Registered);
    }

    [Fact]
    [Trait("Requirement", "LIFE-2")]
    [Trait("Requirement", "ERR-1")]
    internal void Run_StartupFailureCannotBeShown_LogsItAndStops()
    {
        var harness = new Harness();
        harness.Fail(StartupStep.WindowCreation);
        harness.Lifetime.MessageBoxFails = true;
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", $"MessageBoxW failed for a failure notification (Win32 error: {FakeLifetimeApi.FailureError})");
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    [Fact]
    [Trait("Requirement", "ERR-2")]
    internal void Run_TrayIconImageCannotBeLoaded_LogsItShowsTheFailureAndShutsDownNormally()
    {
        var harness = new Harness();
        harness.Tray.IconsFailingToLoad.Add(TrayIcon.ActiveIconResource);
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", $"Tray icon image could not be loaded ({TrayIcon.ActiveIconResource})");
        AssertTrayFailureShownAndShutDown(harness, log);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    // The taskbar is not ready at startup, as at sign-in, and never becomes ready
    [Fact]
    [Trait("Requirement", "ERR-2")]
    internal void Run_TrayIconNotAddedForSixtySeconds_ShowsTheFailureAndShutsDownNormally()
    {
        var harness = new Harness();
        harness.Tray.FailingCommands.Add(WindowStyles.NIM_ADD);
        int quitsBeforeTheLastTry = -1;
        harness.Lifetime.Loop = () =>
        {
            for (int second = 1; second < 60; second++)
                harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
            quitsBeforeTheLastTry = harness.Lifetime.QuitRequests;
            harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
        };
        using var log = new LogCapture();

        harness.Run();

        Assert.Equal(0, quitsBeforeTheLastTry);
        Assert.Equal(1, harness.Lifetime.QuitRequests);
        Assert.Equal(61, harness.Tray.Count(WindowStyles.NIM_ADD));
        LogAssert.Logged(log, "ERROR", "The tray icon could not be added within 60 seconds");
        AssertTrayFailureShownAndShutDown(harness, log);
    }

    [Theory]
    [Trait("Requirement", "ERR-2")]
    [Trait("Requirement", "TRAY-5")]
    [InlineData(false)]
    [InlineData(true)]
    internal void Run_TaskbarReadyAfterStartup_AddsTheIconAndRegistersTheHotkeys(bool announcedByTheTaskbar)
    {
        var harness = new Harness();
        harness.Tray.FailingCommands.Add(WindowStyles.NIM_ADD);
        bool waitingWithoutHotkeys = false;
        bool retryStopped = false;
        int hotkeysAfterTheIcon = 0;
        harness.Lifetime.Loop = () =>
        {
            harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
            waitingWithoutHotkeys = !harness.Tray.IconShown && harness.Hotkeys.Registered.Count == 0;

            harness.Tray.FailingCommands.Remove(WindowStyles.NIM_ADD);
            if (announcedByTheTaskbar)
                harness.Send(FakeLifetimeApi.RegisteredTaskbarCreated);
            else
                harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);

            retryStopped = !harness.Windows.Timers.Keys.Any(timer => timer.Window == harness.MessageWindow);
            hotkeysAfterTheIcon = harness.Tray.IconShown ? harness.Hotkeys.Registered.Count : 0;
        };

        harness.Run();

        Assert.True(waitingWithoutHotkeys);
        Assert.True(retryStopped);
        Assert.Equal(HotkeyInterpreter.HotkeyIds.Count, hotkeysAfterTheIcon);
        Assert.Empty(harness.Lifetime.Messages);
    }

    // The taskbar announces itself while the icon still cannot be added; those extra tries
    // leave the retry its full 60 seconds
    [Fact]
    [Trait("Requirement", "ERR-2")]
    internal void Run_TaskbarCreatedDuringTheRetry_DoesNotShortenTheSixtySeconds()
    {
        var harness = new Harness();
        harness.Tray.FailingCommands.Add(WindowStyles.NIM_ADD);
        int quitsBeforeTheLastTick = -1;
        harness.Lifetime.Loop = () =>
        {
            for (int announcement = 0; announcement < 5; announcement++)
                harness.Send(FakeLifetimeApi.RegisteredTaskbarCreated);
            for (int second = 1; second < 60; second++)
                harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
            quitsBeforeTheLastTick = harness.Lifetime.QuitRequests;
            harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
        };
        using var log = new LogCapture();

        harness.Run();

        Assert.Equal(0, quitsBeforeTheLastTick);
        Assert.Equal(1, harness.Lifetime.QuitRequests);
        AssertTrayFailureShownAndShutDown(harness, log);
    }

    // The icon cannot be added again at once after the taskbar is recreated (TRAY-5): it is
    // tried every second as at startup, and the hotkeys registered at startup stay as they are
    [Theory]
    [Trait("Requirement", "TRAY-5")]
    [Trait("Requirement", "ERR-2")]
    [InlineData(true)]
    [InlineData(false)]
    internal void TaskbarCreated_IconCannotBeAddedAtOnce_RetriesEverySecondAsAtStartup(bool addedLater)
    {
        var harness = new Harness();
        int hotkeysAfterTheRetry = -1;
        int quitsBeforeTheLastTick = -1;
        harness.Lifetime.Loop = () =>
        {
            harness.Tray.RecreateTaskbar();
            harness.Tray.FailingCommands.Add(WindowStyles.NIM_ADD);
            harness.Send(FakeLifetimeApi.RegisteredTaskbarCreated);
            for (int second = 1; second < 60; second++)
                harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
            quitsBeforeTheLastTick = harness.Lifetime.QuitRequests;

            if (addedLater)
                harness.Tray.FailingCommands.Remove(WindowStyles.NIM_ADD);
            harness.Windows.Tick(harness.MessageWindow, IsTrayRetry);
            hotkeysAfterTheRetry = harness.Hotkeys.Registered.Count;
        };
        using var log = new LogCapture();

        harness.Run();

        Assert.Equal(0, quitsBeforeTheLastTick);
        if (addedLater)
        {
            Assert.Equal(0, harness.Lifetime.QuitRequests);
            Assert.Equal(HotkeyInterpreter.HotkeyIds.Count, hotkeysAfterTheRetry);
            Assert.Empty(harness.Lifetime.Messages);
            Assert.DoesNotContain(log.Entries, entry => entry.Message.StartsWith("Failed to register hotkey", StringComparison.Ordinal));
        }
        else
        {
            Assert.Equal(1, harness.Lifetime.QuitRequests);
            AssertTrayFailureShownAndShutDown(harness, log);
        }
    }

    [Fact]
    [Trait("Requirement", "ERR-2")]
    internal void Run_TrayRetryCannotStart_ShowsTheFailureAtOnce()
    {
        var harness = new Harness();
        harness.Tray.FailingCommands.Add(WindowStyles.NIM_ADD);
        harness.Windows.TimerStartFails = (_, _) => true;
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", "SetTimer failed for the tray icon retry");
        AssertTrayFailureShownAndShutDown(harness, log);
        Assert.Equal(0, harness.Lifetime.LoopRuns);
    }

    // The tray retry is the message window's one-second timer, apart from the display debounce
    private static bool IsTrayRetry(uint intervalMs) => intervalMs == 1000;

    private static void AssertTrayFailureShownAndShutDown(Harness harness, LogCapture log)
    {
        (string text, _, uint type) = Assert.Single(harness.Lifetime.Messages);
        Assert.Equal(Strings.NotifyTrayFailed(s_english), text);
        Assert.Equal(WindowStyles.MB_ICONERROR, type & WindowStyles.MB_ICONERROR);
        Assert.Empty(harness.Hotkeys.Registered);
        Assert.False(harness.Windows.Windows[harness.MessageWindow].IsAlive);
        Assert.Contains(MessageWindowClass, harness.Windows.UnregisteredClasses);
        LogAssert.Logged(log, "INFO", "Application exiting");
    }

    [Fact]
    [Trait("Requirement", "ERR-12")]
    internal void Run_MessagesCannotBeReceived_LogsItShowsTheFailureAndShutsDownNormally()
    {
        var harness = new Harness();
        harness.Lifetime.MessagesFail = true;
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "ERROR", $"GetMessageW failed; ScreenNap can no longer receive messages (Win32 error: {FakeLifetimeApi.FailureError})");
        (string text, _, uint type) = Assert.Single(harness.Lifetime.Messages);
        Assert.Equal(Strings.NotifyStopped(s_english), text);
        Assert.Equal(WindowStyles.MB_ICONERROR, type & WindowStyles.MB_ICONERROR);
        Assert.False(harness.Tray.IconShown);
        Assert.Empty(harness.Hotkeys.Registered);
        Assert.False(harness.Windows.Windows[harness.MessageWindow].IsAlive);
        LogAssert.Logged(log, "INFO", "Application exiting");
    }

    [Fact]
    [Trait("Requirement", "TRAY-5")]
    internal void TaskbarCreated_IconGone_AddsTheIconAgainWithTheCurrentCount()
    {
        var harness = new Harness();
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(1));
            harness.Tray.RecreateTaskbar();

            harness.Send(FakeLifetimeApi.RegisteredTaskbarCreated);

            Assert.True(harness.Tray.IconShown);
            Assert.Equal(FakeTrayIconApi.ActiveIcon, harness.Tray.ShownIcon);
        };

        harness.Run();

        Assert.Equal(1, harness.Lifetime.LoopRuns);
    }

    [Fact]
    [Trait("Requirement", "TRAY-5")]
    internal void Run_TaskbarNotificationCannotBeRegistered_LogsItAndKeepsRunningWithoutAddingTheIconAgain()
    {
        var harness = new Harness();
        harness.Lifetime.RegistrationFails = true;
        using var log = new LogCapture();
        harness.Lifetime.Loop = () =>
        {
            harness.Tray.RecreateTaskbar();

            // WM_NULL, which the menu posts, is the value a failed registration leaves
            harness.Send(WindowStyles.WM_NULL);
            harness.Send(FakeLifetimeApi.RegisteredTaskbarCreated);

            Assert.False(harness.Tray.IconShown);
        };

        harness.Run();

        Assert.Equal(1, harness.Lifetime.LoopRuns);
        Assert.Equal(1, harness.Tray.Count(WindowStyles.NIM_ADD));
        LogAssert.Logged(log, "WARN", $"RegisterWindowMessageW failed for TaskbarCreated; the tray icon is not added again after the taskbar is recreated (Win32 error: {FakeLifetimeApi.FailureError})");
    }

    [Fact]
    [Trait("Requirement", "LIFE-3")]
    internal void Exit_BlackoutCannotBeClosed_LogsItShowsNoNotificationAndEnds()
    {
        var harness = new Harness();
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(1));
            Assert.Single(harness.Windows.LiveWindows(BlackoutClass));
            harness.Windows.ClassesFailingDestruction.Add(BlackoutClass);
        };
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "WARN", $@"DestroyWindow failed for blackout window \\.\DISPLAY1 at exit (Win32 error: {FakeWindowApi.FailureError})");
        Assert.Empty(harness.Tray.ShownNotifications);
        Assert.Equal(0, harness.Tray.Calls.Count(call => (call.Flags & WindowStyles.NIF_INFO) != 0));
        Assert.Empty(harness.Lifetime.Messages);
        Assert.False(harness.Windows.Windows[harness.MessageWindow].IsAlive);
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void Shutdown_CleanupFails_LogsItWithoutShowingAnything()
    {
        var harness = new Harness();
        harness.Lifetime.Loop = () =>
        {
            harness.Windows.ClassesFailingDestruction.Add(MessageWindowClass);
            harness.Windows.ClassesFailingUnregistration.Add(MessageWindowClass);
            harness.Windows.ClassesFailingUnregistration.Add(BlackoutClass);
            harness.Windows.ClassesFailingUnregistration.Add(OverlayClass);
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(1));
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(0));
        };
        using var log = new LogCapture();

        harness.Run();

        LogAssert.Logged(log, "WARN", "DestroyWindow failed for message window");
        LogAssert.Logged(log, "WARN", "UnregisterClassW failed for message window");
        LogAssert.Logged(log, "WARN", "UnregisterClassW failed for blackout window");
        LogAssert.Logged(log, "WARN", "UnregisterClassW failed for identify overlay");
        Assert.Empty(harness.Lifetime.Messages);
        Assert.Empty(harness.Tray.ShownNotifications);
    }

    [Fact]
    [Trait("Requirement", "TRAY-4")]
    [Trait("Requirement", "MENU-8")]
    internal void TrayIconRelease_EitherButtonThenExit_OpensTheMenuAndRequestsTheQuit()
    {
        var harness = new Harness();
        int quitRequestsAfterExit = 0;
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_TRAYICON, 0, (nint)WindowStyles.WM_LBUTTONUP);
            harness.Send(WindowStyles.WM_TRAYICON, 0, (nint)WindowStyles.WM_RBUTTONUP);
            harness.Send(WindowStyles.WM_COMMAND, MenuCommandIds.Exit);
            quitRequestsAfterExit = harness.Lifetime.QuitRequests;
        };

        harness.Run();

        Assert.Equal(2, harness.Menu.OpenedAt.Count);
        Assert.Equal(1, quitRequestsAfterExit);
    }

    [Fact]
    [Trait("Requirement", "DISP-1")]
    internal void DisplayChange_TimerElapses_ReconcilesOnce()
    {
        var harness = new Harness();
        using var log = new LogCapture();
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_DISPLAYCHANGE);
            harness.Send(WindowStyles.WM_DISPLAYCHANGE);
            harness.Send(WindowStyles.WM_TIMER, DisplayChangeDebounce.TimerId);
        };

        harness.Run();

        Assert.Single(log.Entries, entry => entry.Message == "Display configuration changed (debounced)");
    }

    // What the installer and taskkill without /F send (specification DIST-7 to DIST-9)
    [Fact]
    [Trait("Requirement", "LIFE-5")]
    [Trait("Requirement", "LIFE-3")]
    internal void CloseRequest_WhileRunning_ShutsDownNormallyWithoutLoggingAFailure()
    {
        var harness = new Harness();
        bool windowKeptForTheShutdown = false;
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_CLOSE);
            windowKeptForTheShutdown = harness.Lifetime.QuitRequests == 1 && harness.Windows.Windows[harness.MessageWindow].IsAlive;
        };
        using var log = new LogCapture();

        harness.Run();

        Assert.True(windowKeptForTheShutdown);
        Assert.False(harness.Tray.IconShown);
        Assert.Empty(harness.Hotkeys.Registered);
        Assert.False(harness.Windows.Windows[harness.MessageWindow].IsAlive);
        Assert.DoesNotContain(log.Entries, entry => entry.Level != "INFO");
        LogAssert.Logged(log, "INFO", "Application exiting");
    }

    [Fact]
    [Trait("Requirement", "IDN-7")]
    internal void BlackoutReassertsItsPosition_WhileOverlaysShow_PutsTheOverlaysBackAboveIt()
    {
        var harness = new Harness();
        List<IntPtr> raisedAfterTheBlackout = [];
        harness.Lifetime.Loop = () =>
        {
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(1));
            harness.Send(WindowStyles.WM_HOTKEY, harness.Hotkeys.IdFor(0));
            IntPtr blackout = harness.Windows.LiveWindows(BlackoutWindowFactory.ClassName).Count() == 1
                ? harness.Windows.HandleOf(BlackoutClass)
                : IntPtr.Zero;
            harness.Windows.Positions.Clear();

            harness.Windows.Tick(blackout);

            raisedAfterTheBlackout = [.. harness.Windows.Positions.SkipWhile(position => position.Window == blackout).Select(position => position.Window)];
        };

        harness.Run();

        IntPtr overlay = harness.Windows.HandleOf(OverlayClass);
        Assert.Equal([overlay], raisedAfterTheBlackout);
    }

    internal enum StartupStep
    {
        ModuleHandle,
        ClassRegistration,
        WindowCreation
    }

    private sealed class Harness
    {
        internal FakeLifetimeApi Lifetime { get; } = new();
        internal FakeWindowApi Windows { get; } = new();
        internal FakeTrayIconApi Tray { get; } = new();
        internal FakePopupMenuApi Menu { get; } = new();
        internal FakeHotkeyApi Hotkeys { get; } = new();
        internal FakeOverlayPaintApi Paint { get; } = new();

        internal IntPtr MessageWindow => Windows.HandleOf(MessageWindowClass);

        internal void Fail(StartupStep step)
        {
            switch (step)
            {
                case StartupStep.ModuleHandle:
                    Windows.ModuleHandleFails = true;
                    break;
                case StartupStep.ClassRegistration:
                    Windows.ClassesFailingRegistration.Add(MessageWindowClass);
                    break;
                case StartupStep.WindowCreation:
                    Windows.ClassesFailingCreation.Add(MessageWindowClass);
                    break;
            }
        }

        internal void Run()
            => new AppLifetime(Lifetime, Windows, Tray, Menu, Hotkeys, Paint, () => Enumerations.Complete(s_monitor), s_english).Run();

        internal void Send(uint message, nuint wParam = 0, nint lParam = 0) => Windows.Send(MessageWindow, message, wParam, lParam);
    }
}
