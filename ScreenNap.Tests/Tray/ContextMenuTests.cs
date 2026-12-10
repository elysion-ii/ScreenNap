using System.Globalization;
using ScreenNap.Blackout;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using ScreenNap.Tray;
using Xunit;

namespace ScreenNap.Tests.Tray;

public sealed class ContextMenuTests
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");
    private static readonly IntPtr s_messageWindow = new(0x77);
    private static readonly MonitorInfo s_monitor = new(
        @"\\.\DISPLAY1", "Monitor", new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }, true, MonitorIdentity.For(null, "connection 1"));

    [Fact]
    [Trait("Requirement", "TRAY-4")]
    internal void Show_CursorPositionKnown_OpensTheMenuThere()
    {
        var api = new FakePopupMenuApi { CursorPosition = new POINT { X = 1500, Y = 1040 } };

        Menu(api, new FakeUserNotifier()).Show(s_messageWindow);

        Assert.Equal([(1500, 1040)], api.OpenedAt);
    }

    [Fact]
    [Trait("Requirement", "TRAY-4")]
    internal void Show_CursorPositionUnavailable_OpensTheMenuAtTheScreenOriginAndLogsIt()
    {
        var api = new FakePopupMenuApi { CursorPosition = null };
        using var log = new LogCapture();

        Menu(api, new FakeUserNotifier()).Show(s_messageWindow);

        Assert.Equal([(0, 0)], api.OpenedAt);
        LogAssert.Logged(log, "WARN", $"GetCursorPos failed before displaying context menu; opening it at 0,0 (Win32 error: {FakePopupMenuApi.FailureError})");
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void Show_MenuCannotBeDestroyed_LogsItWithoutANotification()
    {
        var api = new FakePopupMenuApi { DestroyMenuFails = true };
        var notifier = new FakeUserNotifier();
        using var log = new LogCapture();

        Menu(api, notifier).Show(s_messageWindow);

        Assert.Empty(notifier.Messages);
        LogAssert.Logged(log, "WARN", "DestroyMenu failed for context menu");
    }

    // The version item is disabled, a live blackout's item checked, and the menu destroyed
    // once it closes (VER-2, MENU-5, docs/rules/ScreenNap.md, Win32 Resource Cleanup)
    [Fact]
    [Trait("Requirement", "VER-2")]
    [Trait("Requirement", "MENU-5")]
    [Trait("Requirement", "MENU-1")]
    internal void Show_LiveBlackout_AppendsEachItemWithItsStateAndDestroysTheMenu()
    {
        var api = new FakePopupMenuApi();
        var notifier = new FakeUserNotifier();
        BlackoutManager manager = Manager(notifier);
        manager.Toggle(s_monitor);
        var menu = new ContextMenu(manager, () => Enumerations.Complete(s_monitor), api, notifier, () => { }, s_english);

        menu.Show(s_messageWindow);

        Assert.Equal(
            [
                WindowStyles.MF_STRING | WindowStyles.MF_GRAYED,
                WindowStyles.MF_SEPARATOR,
                WindowStyles.MF_STRING | WindowStyles.MF_CHECKED,
                WindowStyles.MF_SEPARATOR,
                WindowStyles.MF_STRING,
                WindowStyles.MF_SEPARATOR,
                WindowStyles.MF_STRING,
            ],
            api.Items.Select(item => item.Flags));
        Assert.Equal(1, api.DestroyedMenus);
    }

    [Theory]
    [Trait("Requirement", "ERR-14")]
    [Trait("Requirement", "ERR-9")]
    [InlineData(true, false, "CreatePopupMenu failed")]
    [InlineData(false, true, "TrackPopupMenuEx failed")]
    internal void Show_MenuCannotBeCreatedOrShown_NotifiesTheUserToClickAgain(bool createFails, bool trackFails, string logged)
    {
        var api = new FakePopupMenuApi { CreateFails = createFails, TrackFails = trackFails };
        var notifier = new FakeUserNotifier();
        using var log = new LogCapture();

        Menu(api, notifier).Show(s_messageWindow);

        Assert.Equal(["The menu could not be opened. Click the tray icon again."], notifier.Messages);
        LogAssert.Logged(log, "ERROR", $"{logged} (Win32 error: {FakePopupMenuApi.FailureError})");
    }

    [Fact]
    [Trait("Requirement", "ERR-14")]
    internal void Show_MenuShown_DoesNotNotify()
    {
        var notifier = new FakeUserNotifier();

        Menu(new FakePopupMenuApi(), notifier).Show(s_messageWindow);

        Assert.Empty(notifier.Messages);
    }

    // The selected monitor is missing from a reading that is incomplete, or that has a monitor
    // of unknown identity, so it may be the monitor that could not be read (MENU-6, ERR-13)
    [Theory]
    [Trait("Requirement", "MENU-6")]
    [Trait("Requirement", "ERR-13")]
    [InlineData(false)]
    [InlineData(true)]
    internal void HandleCommand_SelectedMonitorMissingFromAnUncertainReading_ChangesNothingAndNotifies(bool incomplete)
    {
        var windows = new FakeWindowApi();
        var notifier = new FakeUserNotifier();
        var manager = new BlackoutManager(new BlackoutWindowFactory(windows), notifier, s_english);
        MonitorEnumeration current = Enumerations.Complete(s_monitor);
        var menu = new ContextMenu(manager, () => current, new FakePopupMenuApi(), notifier, () => { }, s_english);
        menu.Show(s_messageWindow);
        MonitorInfo unread = MonitorInfo.WithUnknownIdentity(s_monitor.DevicePath, s_monitor.FriendlyName, s_monitor.Bounds, true);
        current = incomplete ? new MonitorEnumeration([], false) : Enumerations.Complete(unread);
        using var log = new LogCapture();

        menu.HandleCommand(MenuCommandIds.MonitorBase);

        Assert.Empty(windows.LiveWindows(BlackoutWindowFactory.ClassName));
        Assert.Equal(["ScreenNap cannot read the monitors right now. Try again in a moment."], notifier.Messages);
        LogAssert.Logged(log, "ERROR", "Menu selection ignored: Monitor");
    }

    [Fact]
    [Trait("Requirement", "MENU-10")]
    internal void HandleCommand_MonitorOfUnknownIdentity_DoesNothing()
    {
        var windows = new FakeWindowApi();
        var notifier = new FakeUserNotifier();
        var manager = new BlackoutManager(new BlackoutWindowFactory(windows), notifier, s_english);
        MonitorInfo unread = MonitorInfo.WithUnknownIdentity(s_monitor.DevicePath, s_monitor.FriendlyName, s_monitor.Bounds, true);
        var menu = new ContextMenu(manager, () => Enumerations.Complete(unread), new FakePopupMenuApi(), notifier, () => { }, s_english);
        menu.Show(s_messageWindow);

        menu.HandleCommand(MenuCommandIds.MonitorBase);

        Assert.Empty(windows.LiveWindows(BlackoutWindowFactory.ClassName));
        Assert.Empty(notifier.Messages);
    }

    [Fact]
    [Trait("Requirement", "MENU-8")]
    internal void HandleCommand_Exit_RequestsTheExit()
    {
        int exits = 0;
        var menu = new ContextMenu(Manager(new FakeUserNotifier()), () => Enumerations.Complete(s_monitor), new FakePopupMenuApi(), new FakeUserNotifier(), () => exits++, s_english);
        menu.Show(s_messageWindow);

        menu.HandleCommand(MenuCommandIds.Exit);

        Assert.Equal(1, exits);
    }

    // The display changes while the menu is open, before the user selects the monitor
    [Theory]
    [Trait("Requirement", "MENU-6")]
    [Trait("Requirement", "WIN-1")]
    [InlineData(true)]
    [InlineData(false)]
    internal void HandleCommand_MonitorChangedWhileTheMenuWasOpen_ActsOnTheMonitorAsItIsNow(bool stillPresent)
    {
        var windows = new FakeWindowApi();
        var manager = new BlackoutManager(new BlackoutWindowFactory(windows), new FakeUserNotifier(), s_english);
        MonitorInfo moved = s_monitor with { DevicePath = @"\\.\DISPLAY2", Bounds = new RECT { Left = 1920, Right = 4480, Bottom = 1440 } };
        IReadOnlyList<MonitorInfo> current = [s_monitor];
        var menu = new ContextMenu(manager, () => Enumerations.Complete([.. current]), new FakePopupMenuApi(), new FakeUserNotifier(), () => { }, s_english);
        menu.Show(s_messageWindow);
        current = stillPresent ? [moved] : [];

        menu.HandleCommand(MenuCommandIds.MonitorBase);

        if (stillPresent)
            Assert.Equal((1920, 0, 2560, 1440), Assert.Single(windows.LiveWindows(BlackoutWindowFactory.ClassName)).CreatedBounds);
        else
            Assert.Empty(windows.LiveWindows(BlackoutWindowFactory.ClassName));
    }

    private static ContextMenu Menu(FakePopupMenuApi api, FakeUserNotifier notifier)
        => new(Manager(notifier), () => Enumerations.Complete(s_monitor), api, notifier, () => { }, s_english);

    private static BlackoutManager Manager(FakeUserNotifier notifier)
        => new(new BlackoutWindowFactory(new FakeWindowApi()), notifier, s_english);
}
