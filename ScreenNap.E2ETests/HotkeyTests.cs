using ScreenNap.E2ETests.Infrastructure;
using Xunit;

namespace ScreenNap.E2ETests;

public sealed class HotkeyTests
{
    private const int MaximumMonitorDigit = 9;

    public HotkeyTests() => TestAssets.RequireNoRunningScreenNap();

    [Fact]
    [Trait("Requirement", "HK-2")]
    [Trait("Requirement", "MON-1")]
    [Trait("Requirement", "MON-2")]
    internal void NumberHotkey_ExistingMonitor_TogglesItsBlackout()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        RECT first = app.Monitors()[0];

        Keyboard.PressHotkey(1);
        app.WaitForBlackoutCovering(first);
        Keyboard.PressHotkey(1);

        app.WaitForBlackoutCount(0);
    }

    [Fact]
    [Trait("Requirement", "HK-2")]
    internal async Task NumberHotkey_NoSuchMonitor_DoesNothing()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        int missingDigit = app.Monitors().Count + 1;
        Assert.True(missingDigit <= MaximumMonitorDigit, "Every monitor hotkey has a monitor; no digit is left to press");
        int enumerationsBefore = await EnumerationsAsync(app);

        Keyboard.PressHotkey(missingDigit);

        await Wait.UntilAsync(
            async token => await EnumerationsAsync(app, token) > enumerationsBefore,
            TimeSpan.FromSeconds(10),
            "ScreenNap handles the hotkey");
        // The enumeration is logged before the hotkey's decision; the menu opens only after it
        app.OpenMenu();
        Assert.Empty(app.BlackoutWindows());
    }

    [Fact]
    [Trait("Requirement", "HK-4")]
    [Trait("Requirement", "ERR-9")]
    internal async Task Start_OneHotkeyHeldElsewhere_RegistersAndServesTheOthers()
    {
        using Keyboard.TakenHotkey taken = Keyboard.TakeHotkey(MaximumMonitorDigit, 0xB001);
        using (ScreenNapApp app = ScreenNapApp.Start())
        {
            await app.WaitForLogAsync(LogEntries.HotkeyNotRegistered(MaximumMonitorDigit));
            Keyboard.PressHotkey(1);
            app.WaitForBlackoutCovering(app.Monitors()[0]);
        }

        Assert.True(taken.Release(), "The test could not release Ctrl+Shift+Alt+9");
    }

    [Fact]
    [Trait("Requirement", "HK-5")]
    internal async Task Hotkeys_SecondDigitPressedWithTheFirst_OnlyTheFirstActs()
    {
        using ScreenNapApp app = ScreenNapApp.Start();
        RECT first = app.Monitors()[0];

        // 0 is pressed while 1 is still held, as a user pressing both together does
        using (Keyboard.HoldHotkey(1))
        {
            app.WaitForBlackoutCovering(first);
            Keyboard.TapDigit(0);
            await app.WaitForLogAsync("ignored while another digit is held");
        }

        Assert.Empty(app.Overlays());
    }

    [Fact]
    [Trait("Requirement", "RUN-2")]
    internal async Task Start_HotkeyReleasedAfterStartup_StaysUnavailable()
    {
        using Keyboard.TakenHotkey taken = Keyboard.TakeHotkey(MaximumMonitorDigit, 0xB002);
        using ScreenNapApp app = ScreenNapApp.Start();
        await app.WaitForLogAsync(LogEntries.HotkeyNotRegistered(MaximumMonitorDigit));
        Assert.True(taken.Release(), "The test could not release Ctrl+Shift+Alt+9");

        // ScreenNap has handled events since the release once the menu opens after a display change
        app.Post(Win32.WM_DISPLAYCHANGE, 0, 0);
        await app.WaitForLogAsync(LogEntries.DisplayChangeDebounced);
        app.OpenMenu();

        Assert.False(Keyboard.HotkeyIsHeldElsewhere(MaximumMonitorDigit), "ScreenNap registered Ctrl+Shift+Alt+9 after startup");
    }

    private static async Task<int> EnumerationsAsync(ScreenNapApp app, CancellationToken cancellationToken = default)
        => (await app.LogLinesAsync(cancellationToken)).Count(line => line.Contains(LogEntries.MonitorsEnumerated, StringComparison.Ordinal));
}
