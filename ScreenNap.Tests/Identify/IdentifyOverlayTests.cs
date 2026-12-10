using ScreenNap.Identify;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Identify;

public sealed class IdentifyOverlayTests
{
    private const string OverlayClass = IdentifyOverlay.ClassName;
    private static readonly RECT s_monitor = new() { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };

    [Theory]
    [Trait("Requirement", "IDN-2")]
    [InlineData(96u, 860, 465, 200, 150)]
    [InlineData(144u, 810, 427, 300, 225)]
    internal void Show_MonitorDpiKnown_SizesTheOverlayByTheScaleFactor(uint dpi, int x, int y, int width, int height)
    {
        var api = new FakeWindowApi { Dpi = dpi };

        Assert.Equal(new OverlayShowResult(true, true, true), new IdentifyOverlay(api, new FakeOverlayPaintApi()).Show(1, s_monitor, startsClosingTimer: true));

        Assert.Contains(api.Positions, position => (position.X, position.Y, position.Width, position.Height) == (x, y, width, height));
    }

    [Fact]
    [Trait("Requirement", "IDN-2")]
    internal void Show_DpiCannotBeRead_UsesTheHundredPercentSizeAndLogsIt()
    {
        var api = new FakeWindowApi { Dpi = 0 };
        using var log = new LogCapture();

        Assert.Equal(new OverlayShowResult(true, true, true), new IdentifyOverlay(api, new FakeOverlayPaintApi()).Show(2, s_monitor, startsClosingTimer: true));

        Assert.Contains(api.Positions, position => (position.X, position.Y, position.Width, position.Height) == (860, 465, 200, 150));
        LogAssert.Logged(log, "WARN", "GetDpiForWindow failed for the identify overlay on monitor 2; showing it at 100% size");
    }

    [Fact]
    [Trait("Requirement", "IDN-2")]
    internal void Show_Monitor_DrawsItsNumberAsTheOverlayAppears()
    {
        var paint = new FakeOverlayPaintApi();

        OverlayShowResult result = new IdentifyOverlay(new FakeWindowApi(), paint).Show(3, s_monitor, startsClosingTimer: true);

        Assert.True(result.NumberDrawn);
        Assert.Equal(["3"], paint.DrawnTexts);
    }

    [Theory]
    [Trait("Requirement", "ERR-8")]
    [InlineData(nameof(IOverlayPaintApi.BeginPaint), "BeginPaint failed for the identify overlay on monitor 2")]
    [InlineData(nameof(IOverlayPaintApi.CreateFont), "CreateFontW failed for the identify overlay on monitor 2")]
    [InlineData(nameof(IOverlayPaintApi.SelectObject), "SelectObject failed for the identify overlay font on monitor 2")]
    [InlineData(nameof(IOverlayPaintApi.SetTextColor), "SetTextColor failed for the identify overlay on monitor 2")]
    [InlineData(nameof(IOverlayPaintApi.DrawText), "DrawTextW failed for the identify overlay on monitor 2")]
    internal void Show_NumberCannotBeDrawn_ReportsItLogsItAndKeepsTheOverlay(string failingCall, string logged)
    {
        var paint = new FakeOverlayPaintApi();
        paint.FailingCalls.Add(failingCall);
        var overlays = new IdentifyOverlay(new FakeWindowApi(), paint);
        using var log = new LogCapture();

        OverlayShowResult result = overlays.Show(2, s_monitor, startsClosingTimer: true);

        Assert.Equal(new OverlayShowResult(true, true, false), result);
        Assert.True(overlays.AnyShown);
        LogAssert.Logged(log, "ERROR", logged);
    }

    [Fact]
    [Trait("Requirement", "ERR-8")]
    internal void Show_WindowCannotBePaintedNow_ReportsTheNumberAsNotDrawn()
    {
        var api = new FakeWindowApi { UpdateWindowFails = true };
        using var log = new LogCapture();

        OverlayShowResult result = new IdentifyOverlay(api, new FakeOverlayPaintApi()).Show(1, s_monitor, startsClosingTimer: true);

        Assert.False(result.NumberDrawn);
        LogAssert.Logged(log, "ERROR", "UpdateWindow failed for the identify overlay on monitor 1");
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void Show_TransparentBackgroundCannotBeSet_StillCountsTheNumberAsDrawn()
    {
        var paint = new FakeOverlayPaintApi();
        paint.FailingCalls.Add(nameof(IOverlayPaintApi.SetTransparentBackground));
        using var log = new LogCapture();

        OverlayShowResult result = new IdentifyOverlay(new FakeWindowApi(), paint).Show(1, s_monitor, startsClosingTimer: true);

        Assert.True(result.NumberDrawn);
        LogAssert.Logged(log, "WARN", "SetBkMode failed for the identify overlay on monitor 1");
    }

    [Fact]
    [Trait("Requirement", "ERR-8")]
    [Trait("Requirement", "ERR-10")]
    internal void LaterRedraw_NumberCannotBeDrawn_IsOnlyLogged()
    {
        var api = new FakeWindowApi();
        var paint = new FakeOverlayPaintApi();
        var overlays = new IdentifyOverlay(api, paint);
        Assert.True(overlays.Show(1, s_monitor, startsClosingTimer: true).NumberDrawn);
        IntPtr overlay = api.Windows.Single().Key;
        paint.FailingCalls.Add(nameof(IOverlayPaintApi.DrawText));
        using var log = new LogCapture();

        api.Send(overlay, WindowStyles.WM_PAINT);

        Assert.True(overlays.AnyShown);
        LogAssert.Logged(log, "WARN", "DrawTextW failed for the identify overlay on monitor 1");
        Assert.DoesNotContain(log.Entries, entry => entry.Level == "ERROR");
    }

    [Theory]
    [Trait("Requirement", "ERR-10")]
    [Trait("Requirement", "IDN-3")]
    [InlineData(true, false, "SetTimer failed for identify overlay dismissal on monitor 1")]
    [InlineData(false, true, "SetTimer failed for identify overlay topmost maintenance on monitor 1")]
    internal void Show_TimerCannotStart_LogsItAndShowsTheOverlay(bool closingTimerFails, bool expectedClosingTimer, string logged)
    {
        var api = new FakeWindowApi();
        api.TimerStartFails = (_, interval) => IsClosingTimer(interval) == closingTimerFails;
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        using var log = new LogCapture();

        Assert.Equal(new OverlayShowResult(true, expectedClosingTimer, true), overlays.Show(1, s_monitor, startsClosingTimer: true));

        Assert.True(overlays.AnyShown);
        LogAssert.Logged(log, "WARN", logged);
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void TopmostTimer_PositionCannotBeRestored_LogsItAndKeepsTheOverlay()
    {
        var api = new FakeWindowApi();
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        overlays.Show(1, s_monitor, startsClosingTimer: true);
        IntPtr overlay = api.Windows.Single().Key;
        api.SetWindowPosFails = true;
        using var log = new LogCapture();

        api.Tick(overlay, interval => !IsClosingTimer(interval));

        Assert.True(overlays.AnyShown);
        LogAssert.Logged(log, "WARN", "SetWindowPos failed for identify overlay");
    }

    [Fact]
    [Trait("Requirement", "IDN-3")]
    internal void ClosingTimer_Elapses_ClosesEveryOverlay()
    {
        var api = new FakeWindowApi();
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        overlays.Show(1, s_monitor, startsClosingTimer: true);
        overlays.Show(2, s_monitor, startsClosingTimer: false);
        IntPtr first = api.Windows.First().Key;

        api.Tick(first, IsClosingTimer);

        Assert.False(overlays.AnyShown);
        Assert.Empty(api.LiveWindows(OverlayClass));
        Assert.Empty(api.Timers);
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void DismissAll_OverlayCannotBeClosed_LogsItAndKeepsTheOverlay()
    {
        var api = new FakeWindowApi();
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        overlays.Show(1, s_monitor, startsClosingTimer: true);
        api.ClassesFailingDestruction.Add(OverlayClass);
        using var log = new LogCapture();

        overlays.DismissAll();

        Assert.True(overlays.AnyShown);
        LogAssert.Logged(log, "WARN", "DestroyWindow failed for identify overlay");
    }

    [Fact]
    [Trait("Requirement", "ERR-10")]
    internal void DismissAll_TimersCannotBeStopped_LogsItAndClosesTheOverlay()
    {
        var api = new FakeWindowApi();
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        overlays.Show(1, s_monitor, startsClosingTimer: true);
        api.TimerStopFails = (_, _) => true;
        using var log = new LogCapture();

        overlays.DismissAll();

        Assert.False(overlays.AnyShown);
        LogAssert.Logged(log, "WARN", "KillTimer failed for identify overlay dismissal");
        LogAssert.Logged(log, "WARN", "KillTimer failed for identify overlay topmost maintenance");
    }

    [Fact]
    [Trait("Requirement", "IDN-7")]
    internal void RaiseAll_OverlaysShown_PutsEachBackOnTopWithoutMovingResizingOrActivating()
    {
        var api = new FakeWindowApi();
        var overlays = new IdentifyOverlay(api, new FakeOverlayPaintApi());
        overlays.Show(1, s_monitor, startsClosingTimer: true);
        overlays.Show(2, s_monitor, startsClosingTimer: false);
        api.Positions.Clear();

        overlays.RaiseAll();

        const uint KeepPlace = WindowStyles.SWP_NOMOVE | WindowStyles.SWP_NOSIZE | WindowStyles.SWP_NOACTIVATE;
        Assert.Equal(
            api.LiveWindows(OverlayClass).Count(),
            api.Positions.Count(position => position.InsertAfter == WindowStyles.HWND_TOPMOST && position.Flags == KeepPlace));
        Assert.Equal(2, api.Positions.Count);
    }

    [Fact]
    [Trait("Requirement", "IDN-3")]
    internal void Show_ClosingOverlay_RestoresItsPlaceEvery250MillisecondsAndClosesAfterThreeSeconds()
    {
        var api = new FakeWindowApi();

        new IdentifyOverlay(api, new FakeOverlayPaintApi()).Show(1, s_monitor, startsClosingTimer: true);

        Assert.Equal([250u, 3000u], api.Timers.Values.Order());
    }

    [Theory]
    [Trait("Requirement", "ERR-9")]
    [Trait("Requirement", "IDN-5")]
    [InlineData(false, "Failed to create identify overlay for monitor 1")]
    [InlineData(true, "SetWindowPos failed to show identify overlay for monitor 1")]
    internal void Show_OverlayCannotBeCreatedOrShown_FailsAndLogsAnError(bool showFails, string logged)
    {
        var api = new FakeWindowApi { SetWindowPosFails = showFails };
        if (!showFails)
            api.ClassesFailingCreation.Add(OverlayClass);
        using var log = new LogCapture();

        Assert.Equal(OverlayShowResult.Failed, new IdentifyOverlay(api, new FakeOverlayPaintApi()).Show(1, s_monitor, startsClosingTimer: true));

        Assert.Empty(api.LiveWindows(OverlayClass));
        LogAssert.Logged(log, "ERROR", logged);
    }

    // The closing timer is the overlay's three-second timer (specification IDN-3)
    private static bool IsClosingTimer(uint intervalMs) => intervalMs == 3000;
}
