using System.Globalization;
using ScreenNap.Blackout;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Blackout;

public sealed class BlackoutManagerTests
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");
    private static readonly RECT s_fullHd = new() { Right = 1920, Bottom = 1080 };

    private readonly FakeBlackoutWindowFactory _factory = new();
    private readonly FakeUserNotifier _notifier = new();
    private readonly BlackoutManager _manager;

    public BlackoutManagerTests()
    {
        _manager = new BlackoutManager(_factory, _notifier, s_english);
    }

    [Fact]
    [Trait("Requirement", "BLK-1")]
    [Trait("Requirement", "BLK-5")]
    [Trait("Requirement", "INV-3")]
    [Trait("Requirement", "ERR-3")]
    internal void Toggle_InactiveMonitor_CreatesWindowAndRaisesEvent()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        int changes = 0;
        _manager.ActiveCountChanged += () => changes++;

        _manager.Toggle(monitor);

        Assert.Equal(1, _manager.ActiveCount);
        Assert.True(_manager.IsActive(monitor));
        Assert.Equal([monitor], _factory.Requests);
        Assert.Equal(1, changes);
        Assert.Empty(_notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "BLK-2")]
    [Trait("Requirement", "INV-4")]
    internal void Toggle_ActiveMonitor_ClosesItsBlackoutAndClearsItsDesiredState()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);

        _manager.Toggle(monitor);

        Assert.Equal(0, _manager.ActiveCount);
        Assert.False(_factory.Windows[0].IsOpen);
        _manager.Reconcile(Enumerations.Complete(monitor));
        Assert.Single(_factory.Requests);
    }

    [Fact]
    [Trait("Requirement", "BLK-2")]
    [Trait("Requirement", "ERR-4")]
    internal void Toggle_DestroyFailure_PreservesActiveAndDesiredStateAndNotifies()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);
        _factory.Windows[0].DestroySucceeds = false;
        using var log = new LogCapture();

        _manager.Toggle(monitor);

        Assert.True(_manager.IsActive(monitor));
        Assert.Equal(["Could not release the blackout on DISPLAY1."], _notifier.Messages);
        LogAssert.Logged(log, "ERROR", $"DestroyWindow failed for blackout window DISPLAY1 (Win32 error: {FakeBlackoutWindow.FailureError})");

        // Still desired: closed for a disconnection, it is restored when the monitor returns
        _factory.Windows[0].DestroySucceeds = true;
        _manager.Reconcile(Enumerations.Complete());
        _manager.Reconcile(Enumerations.Complete(monitor));
        Assert.Equal(2, _factory.Requests.Count);
    }

    [Fact]
    [Trait("Requirement", "BLK-1")]
    [Trait("Requirement", "ERR-3")]
    internal void Toggle_FactoryFailure_LeavesTheMonitorInactiveAndNotifies()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _factory.ReturnFailure();

        _manager.Toggle(monitor);

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Equal(["Could not black out DISPLAY1."], _notifier.Messages);
        _manager.Reconcile(Enumerations.Complete(monitor));
        Assert.Single(_factory.Requests);
    }

    // A display device path that another monitor takes over carries no blackout with it
    [Fact]
    [Trait("Requirement", "INV-2")]
    [Trait("Requirement", "DISP-2")]
    [Trait("Requirement", "HK-2")]
    internal void Toggle_PathTakenOverByAnotherMonitor_ActsOnlyOnTheMonitorItNames()
    {
        _manager.Toggle(Monitor("DISPLAY1", Identity(1)));
        MonitorInfo newcomer = Monitor("DISPLAY1", Identity(2));

        _manager.Toggle(newcomer);

        Assert.Equal(2, _manager.ActiveCount);
        Assert.Equal(0, _factory.Windows[0].DestroyCalls);
        Assert.True(_manager.IsActive(newcomer));
    }

    [Fact]
    [Trait("Requirement", "INV-2")]
    internal void Toggle_MonitorWithoutIdentity_IsTrackedByItsPath()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", null);
        _manager.Toggle(monitor);

        Assert.True(_manager.IsActive(monitor));
        Assert.False(_manager.IsActive(Monitor("DISPLAY2", null)));
        Assert.False(_manager.IsActive(Monitor("DISPLAY1", Identity(1))));

        _manager.Toggle(monitor);
        Assert.Equal(0, _manager.ActiveCount);
    }

    [Fact]
    [Trait("Requirement", "INV-2")]
    [Trait("Requirement", "DISP-6")]
    internal void Toggle_ReconcileInsideChangeEvent_DoesNotRecreateWindow()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.ActiveCountChanged += () => _manager.Reconcile(Enumerations.Complete(monitor));

        _manager.Toggle(monitor);

        Assert.Single(_factory.Requests);
        Assert.Equal(1, _manager.ActiveCount);
    }

    [Fact]
    [Trait("Requirement", "BLK-4")]
    [Trait("Requirement", "ERR-5")]
    internal void ReleaseAll_NoWindows_DoesNothing()
    {
        _manager.ReleaseAll();

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Empty(_notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "BLK-3")]
    [Trait("Requirement", "BLK-4")]
    [Trait("Requirement", "ERR-5")]
    internal void ReleaseAll_MultipleWindows_ClosesEveryWindowAndClearsTheirDesiredState()
    {
        MonitorInfo first = Monitor("DISPLAY1", Identity(1));
        MonitorInfo second = Monitor("DISPLAY2", Identity(2));
        _manager.Toggle(first);
        _manager.Toggle(second);

        _manager.ReleaseAll();

        Assert.Equal(0, _manager.ActiveCount);
        Assert.All(_factory.Windows, window => Assert.False(window.IsOpen));
        Assert.Empty(_notifier.Messages);
        _manager.Reconcile(Enumerations.Complete(first, second));
        Assert.Equal(2, _factory.Requests.Count);
    }

    [Fact]
    [Trait("Requirement", "BLK-4")]
    [Trait("Requirement", "ERR-5")]
    internal void ReleaseAll_DestroyFailure_KeepsOnlyThatWindowsDesiredStateAndNotifiesTheCount()
    {
        MonitorInfo first = Monitor("DISPLAY1", Identity(1));
        MonitorInfo second = Monitor("DISPLAY2", Identity(2));
        _manager.Toggle(first);
        _manager.Toggle(second);
        _factory.Windows[0].DestroySucceeds = false;
        using var log = new LogCapture();

        _manager.ReleaseAll();

        Assert.Equal(1, _manager.ActiveCount);
        Assert.True(_manager.IsActive(first));
        Assert.Equal(["1 blackout(s) could not be released."], _notifier.Messages);
        LogAssert.Logged(log, "ERROR", $"DestroyWindow failed for blackout window DISPLAY1 on Release All (Win32 error: {FakeBlackoutWindow.FailureError})");

        // The first stays desired across a disconnection; the second is not restored
        _factory.Windows[0].DestroySucceeds = true;
        _manager.Reconcile(Enumerations.Complete());
        _manager.Reconcile(Enumerations.Complete(first, second));
        Assert.Equal([first, second, first], _factory.Requests);
    }

    [Fact]
    [Trait("Requirement", "BLK-4")]
    [Trait("Requirement", "DISP-4")]
    internal void ReleaseAll_DisconnectedDesiredMonitor_IsNotRestoredOnReconnection()
    {
        MonitorInfo disconnected = Monitor("DISPLAY2", Identity(2));
        MonitorInfo present = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(present);
        _manager.Toggle(disconnected);
        _manager.Reconcile(Enumerations.Complete(present));

        _manager.ReleaseAll();
        _manager.Reconcile(Enumerations.Complete(present, disconnected));

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Equal(2, _factory.Requests.Count);
    }

    [Fact]
    [Trait("Requirement", "LIFE-3")]
    [Trait("Requirement", "INV-5")]
    internal void CloseAllAtExit_OneWindowCannotBeClosed_ClosesTheOthersClearsIntentAndLogsWithoutNotification()
    {
        MonitorInfo first = Monitor("DISPLAY1", Identity(1));
        MonitorInfo second = Monitor("DISPLAY2", Identity(2));
        _manager.Toggle(first);
        _manager.Toggle(second);
        _factory.Windows[0].DestroySucceeds = false;
        using var log = new LogCapture();

        _manager.CloseAllAtExit();

        Assert.True(_manager.IsActive(first));
        Assert.False(_factory.Windows[1].IsOpen);
        Assert.Empty(_notifier.Messages);
        LogAssert.Logged(log, "WARN", $"DestroyWindow failed for blackout window DISPLAY1 at exit (Win32 error: {FakeBlackoutWindow.FailureError})");
        Assert.DoesNotContain(log.Entries, entry => entry.Level == "ERROR");

        // Intent is gone: neither monitor is restored after its blackout closes
        _factory.Windows[0].DestroySucceeds = true;
        _manager.Reconcile(Enumerations.Complete());
        _manager.Reconcile(Enumerations.Complete(first, second));
        Assert.Equal(2, _factory.Requests.Count);
    }

    [Fact]
    [Trait("Requirement", "DISP-7")]
    [Trait("Requirement", "WIN-1")]
    [Trait("Requirement", "DISP-6")]
    internal void Reconcile_MonitorResizedOnAnotherPath_FitsTheLiveBlackoutWithoutRecreatingIt()
    {
        _manager.Toggle(Monitor("DISPLAY1", Identity(1)));
        var resized = new RECT { Left = 1920, Top = -360, Right = 4480, Bottom = 1080 };

        _manager.Reconcile(Enumerations.Complete(Monitor("DISPLAY3", Identity(1), resized)));

        Assert.Single(_factory.Requests);
        Assert.Equal(resized, _factory.Windows[0].Bounds);
        Assert.True(_factory.Windows[0].IsOpen);
    }

    [Fact]
    [Trait("Requirement", "DISP-2")]
    [Trait("Requirement", "DISP-3")]
    [Trait("Requirement", "DISP-4")]
    [Trait("Requirement", "INV-3")]
    [Trait("Requirement", "INV-4")]
    internal void Reconcile_MonitorDisconnected_ClosesItsBlackoutAndRestoresItOnReconnection()
    {
        _manager.Toggle(Monitor("DISPLAY1", Identity(1)));
        int changes = 0;
        _manager.ActiveCountChanged += () => changes++;

        _manager.Reconcile(Enumerations.Complete());

        Assert.False(_factory.Windows[0].IsOpen);
        Assert.Equal(0, _manager.ActiveCount);
        Assert.Equal(1, changes);

        MonitorInfo reconnected = Monitor("DISPLAY2", Identity(1));
        _manager.Reconcile(Enumerations.Complete(reconnected));

        Assert.Equal(reconnected, _factory.Requests[^1]);
        Assert.True(_manager.IsActive(reconnected));
        Assert.Equal(2, changes);
        Assert.Empty(_notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "DISP-2")]
    internal void Reconcile_DisconnectedBlackoutCannotBeClosed_TriesAgainAtTheNextReconciliationWithoutNotification()
    {
        _manager.Toggle(Monitor("DISPLAY1", Identity(1)));
        _factory.Windows[0].DestroySucceeds = false;
        using var log = new LogCapture();

        _manager.Reconcile(Enumerations.Complete());

        Assert.Equal(1, _manager.ActiveCount);
        Assert.Empty(_notifier.Messages);
        LogAssert.Logged(log, "WARN", "DestroyWindow failed for blackout window DISPLAY1; the next reconciliation tries again");
        Assert.DoesNotContain(log.Entries, entry => entry.Level == "ERROR");

        _factory.Windows[0].DestroySucceeds = true;
        _manager.Reconcile(Enumerations.Complete());
        Assert.Equal(2, _factory.Windows[0].DestroyCalls);
        Assert.Equal(0, _manager.ActiveCount);
    }

    // Two monitors whose paths swap while one of them waits for restoration
    [Fact]
    [Trait("Requirement", "INV-2")]
    [Trait("Requirement", "INV-3")]
    [Trait("Requirement", "DISP-2")]
    [Trait("Requirement", "DISP-3")]
    internal void Reconcile_PathsSwapped_KeepsEveryBlackoutOnItsOwnMonitorAndWithinReach()
    {
        MonitorInfo first = Monitor("DISPLAY1", Identity(1));
        MonitorInfo second = Monitor("DISPLAY2", Identity(2), new RECT { Left = 1920, Right = 3840, Bottom = 1080 });
        _manager.Toggle(first);
        _manager.Toggle(second);
        _manager.Reconcile(Enumerations.Complete(second));

        _manager.Reconcile(Enumerations.Complete(second with { DevicePath = "DISPLAY1" }, first with { DevicePath = "DISPLAY2" }));

        Assert.Equal(2, _manager.ActiveCount);
        Assert.Equal(second.Bounds, _factory.Windows[1].Bounds);
        _manager.ReleaseAll();
        Assert.Equal(0, _manager.ActiveCount);
        Assert.All(_factory.Windows, window => Assert.False(window.IsOpen));
    }

    [Fact]
    [Trait("Requirement", "DISP-6")]
    internal void Reconcile_UndesiredMonitor_IsIgnored()
    {
        _manager.Reconcile(Enumerations.Complete(Monitor("DISPLAY1", Identity(1))));

        Assert.Empty(_factory.Requests);
    }

    [Fact]
    [Trait("Requirement", "DISP-5")]
    internal void Reconcile_MonitorWithoutIdentity_ClosesItsBlackoutWhenGoneAndNeverRestoresIt()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", null);
        _manager.Toggle(monitor);

        _manager.Reconcile(Enumerations.Complete());
        _manager.Reconcile(Enumerations.Complete(monitor));

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Single(_factory.Requests);
    }

    [Fact]
    [Trait("Requirement", "WIN-4")]
    [Trait("Requirement", "INV-4")]
    internal void Reconcile_AfterUserDismissal_DoesNotRestore()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);

        _factory.Windows[0].DismissByUser();
        _manager.Reconcile(Enumerations.Complete(monitor));

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Single(_factory.Requests);
    }

    [Fact]
    [Trait("Requirement", "ERR-6")]
    internal void Reconcile_FactoryFailure_LeavesTheMonitorInactiveAndNotifies()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);
        _manager.Reconcile(Enumerations.Complete());
        _factory.ReturnFailure();

        _manager.Reconcile(Enumerations.Complete(monitor));

        Assert.Equal(0, _manager.ActiveCount);
        Assert.Equal(["Could not restore the blackout on DISPLAY1."], _notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "BLK-5")]
    [Trait("Requirement", "INV-3")]
    internal void Reconcile_NothingChanges_RaisesNoEvent()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);
        int changes = 0;
        _manager.ActiveCountChanged += () => changes++;

        _manager.Reconcile(Enumerations.Complete(monitor));
        _manager.Reconcile(Enumerations.Complete(monitor));

        Assert.Equal(0, changes);
    }

    // An enumeration that failed or left a monitor out, or one with a monitor of unknown identity
    public static TheoryData<string> UncertainReadings => ["incomplete", "unknown identity"];

    [Theory]
    [Trait("Requirement", "DISP-8")]
    [Trait("Requirement", "MON-6")]
    [Trait("Requirement", "MON-8")]
    [Trait("Requirement", "MON-9")]
    [Trait("Requirement", "WIN-6")]
    [MemberData(nameof(UncertainReadings))]
    internal void Reconcile_UncertainReadingWithoutTheBlackoutsMonitor_NeitherClosesNorMovesIt(string reading)
    {
        _manager.Toggle(Monitor("DISPLAY1", Identity(1)));

        _manager.Reconcile(Uncertain(reading, MonitorInfo.WithUnknownIdentity("DISPLAY1", "DISPLAY1", new RECT { Right = 800, Bottom = 600 }, false)));

        Assert.True(_factory.Windows[0].IsOpen);
        Assert.Equal(s_fullHd, _factory.Windows[0].Bounds);
        Assert.Equal(1, _manager.ActiveCount);
        Assert.Empty(_notifier.Messages);
    }

    [Theory]
    [Trait("Requirement", "DISP-8")]
    [MemberData(nameof(UncertainReadings))]
    internal void Reconcile_UncertainReading_RestoresADesiredMonitorOnlyWhereItsIdentityIsKnown(string reading)
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);
        _manager.Reconcile(Enumerations.Complete());

        _manager.Reconcile(Uncertain(reading, MonitorInfo.WithUnknownIdentity("DISPLAY1", "DISPLAY1", s_fullHd, false)));
        Assert.Equal(0, _manager.ActiveCount);

        _manager.Reconcile(Uncertain(reading, monitor));
        Assert.True(_manager.IsActive(monitor));
    }

    [Fact]
    [Trait("Requirement", "ERR-4")]
    [Trait("Requirement", "WIN-4")]
    [Trait("Requirement", "INV-4")]
    internal void Dismissal_WindowCannotBeClosed_NotifiesAndKeepsTheMonitorDesired()
    {
        MonitorInfo monitor = Monitor("DISPLAY1", Identity(1));
        _manager.Toggle(monitor);
        _factory.Windows[0].DestroySucceeds = false;

        _factory.Windows[0].DismissByUser();

        Assert.Equal(["Could not release the blackout on DISPLAY1."], _notifier.Messages);
        Assert.Equal(1, _manager.ActiveCount);

        _factory.Windows[0].DestroySucceeds = true;
        _manager.Reconcile(Enumerations.Complete());
        _manager.Reconcile(Enumerations.Complete(monitor));
        Assert.True(_manager.IsActive(monitor));
    }

    // The monitors given, in a reading that is incomplete, or complete with one more monitor
    // whose identity is unknown
    private static MonitorEnumeration Uncertain(string reading, params MonitorInfo[] monitors)
        => reading == "incomplete"
            ? new MonitorEnumeration(monitors, false)
            : new MonitorEnumeration([.. monitors, MonitorInfo.WithUnknownIdentity("DISPLAY9", "DISPLAY9", s_fullHd, false)], true);

    private static MonitorInfo Monitor(string path, MonitorIdentity? identity, RECT? bounds = null)
        => new(path, path, bounds ?? s_fullHd, false, identity);

    private static MonitorIdentity Identity(int value) => MonitorIdentity.For(null, $"connection {value}");
}
