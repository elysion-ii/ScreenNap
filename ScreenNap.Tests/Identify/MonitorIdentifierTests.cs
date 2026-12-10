using System.Globalization;
using ScreenNap.Identify;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Identify;

public sealed class MonitorIdentifierTests
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    [Trait("Requirement", "IDN-1")]
    [Trait("Requirement", "IDN-3")]
    [Trait("Requirement", "MON-2")]
    internal void Toggle_NoOverlayShown_ShowsOneNumberedOverlayPerMonitor()
    {
        var overlays = new FakeIdentifyOverlays();
        MonitorInfo first = Monitor("DISPLAY1", 0);
        MonitorInfo second = Monitor("DISPLAY2", 1920);
        var identifier = new MonitorIdentifier(overlays, new FakeUserNotifier(), () => Enumerations.Complete(first, second), s_english);

        identifier.Toggle();

        Assert.Equal([(1, first.Bounds, true), (2, second.Bounds, false)], overlays.Shown);
    }

    [Fact]
    [Trait("Requirement", "IDN-4")]
    internal void Toggle_OverlaysShown_DismissesThemWithoutShowingAgain()
    {
        var overlays = new FakeIdentifyOverlays();
        int enumerations = 0;
        var identifier = new MonitorIdentifier(overlays, new FakeUserNotifier(), () =>
        {
            enumerations++;
            return Enumerations.Complete(Monitor("DISPLAY1", 0));
        }, s_english);
        identifier.Toggle();

        identifier.Toggle();

        Assert.Equal(1, overlays.DismissCalls);
        Assert.Empty(overlays.Shown);
        Assert.Equal(1, enumerations);
    }

    // Rows: every overlay shown, then one overlay missing, one missing and one without its
    // number, and every overlay missing
    [Theory]
    [Trait("Requirement", "ERR-8")]
    [Trait("Requirement", "IDN-5")]
    [InlineData(new int[0], new int[0], new[] { 1, 2, 3 }, null)]
    [InlineData(new[] { 1 }, new int[0], new[] { 2, 3 }, "1")]
    [InlineData(new[] { 1 }, new[] { 3 }, new[] { 2, 3 }, "1, 3")]
    [InlineData(new[] { 1, 2, 3 }, new int[0], new int[0], "1, 2, 3")]
    internal void Toggle_OverlaysMissingOrWithoutTheirNumber_ShowsTheOthersAndNotifiesTheirNumbersOnce(
        int[] missing, int[] withoutNumber, int[] expectedShown, string? expectedNumbers)
    {
        var overlays = new FakeIdentifyOverlays();
        overlays.FailingNumbers.UnionWith(missing);
        overlays.NumberFailingNumbers.UnionWith(withoutNumber);
        var notifier = new FakeUserNotifier();
        var identifier = new MonitorIdentifier(
            overlays, notifier, () => Enumerations.Complete(Monitor("DISPLAY1", 0), Monitor("DISPLAY2", 1920), Monitor("DISPLAY3", 3840)), s_english);

        identifier.Toggle();

        Assert.Equal(expectedShown, overlays.Shown.Select(shown => shown.DisplayNumber));
        Assert.Equal(
            expectedNumbers is null ? [] : [$"Could not show the identification number on monitor {expectedNumbers}."],
            notifier.Messages);
    }

    [Theory]
    [Trait("Requirement", "IDN-3")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    internal void Toggle_FirstOverlayCannotStartTheTimer_SecondOverlayStartsIt(bool firstFails, bool firstShown)
    {
        var overlays = new FakeIdentifyOverlays();
        if (firstFails)
            overlays.FailingNumbers.Add(1);
        else
            overlays.TimerFailingNumbers.Add(1);
        MonitorInfo first = Monitor("DISPLAY1", 0);
        MonitorInfo second = Monitor("DISPLAY2", 1920);
        MonitorInfo third = Monitor("DISPLAY3", 3840);
        var identifier = new MonitorIdentifier(overlays, new FakeUserNotifier(), () => Enumerations.Complete(first, second, third), s_english);

        identifier.Toggle();

        Assert.Equal(firstShown, overlays.Shown.Contains((1, first.Bounds, true)));
        Assert.Contains((2, second.Bounds, true), overlays.Shown);
        Assert.Contains((3, third.Bounds, false), overlays.Shown);
    }

    [Fact]
    [Trait("Requirement", "IDN-3")]
    internal void Toggle_NoOverlayCanStartTheTimer_OffersItToEveryOverlay()
    {
        var overlays = new FakeIdentifyOverlays();
        overlays.TimerFailingNumbers.UnionWith([1, 2]);
        MonitorInfo first = Monitor("DISPLAY1", 0);
        MonitorInfo second = Monitor("DISPLAY2", 1920);
        var identifier = new MonitorIdentifier(overlays, new FakeUserNotifier(), () => Enumerations.Complete(first, second), s_english);

        identifier.Toggle();

        Assert.Equal([(1, first.Bounds, true), (2, second.Bounds, true)], overlays.Shown);
    }

    [Fact]
    [Trait("Requirement", "IDN-6")]
    internal void Toggle_NoMonitor_ShowsNothingAndDoesNotNotify()
    {
        var overlays = new FakeIdentifyOverlays();
        var notifier = new FakeUserNotifier();
        var identifier = new MonitorIdentifier(overlays, notifier, () => Enumerations.Complete(), s_english);

        identifier.Toggle();

        Assert.Empty(overlays.Shown);
        Assert.Empty(notifier.Messages);
    }

    [Theory]
    [Trait("Requirement", "IDN-6")]
    [Trait("Requirement", "ERR-13")]
    [Trait("Requirement", "MON-6")]
    [InlineData(0)]
    [InlineData(1)]
    internal void Toggle_IncompleteReading_ShowsTheMonitorsFoundAndNotifiesOnce(int found)
    {
        var overlays = new FakeIdentifyOverlays();
        var notifier = new FakeUserNotifier();
        MonitorInfo[] monitors = [.. new[] { Monitor("DISPLAY1", 0) }.Take(found)];
        var identifier = new MonitorIdentifier(overlays, notifier, () => new MonitorEnumeration(monitors, false), s_english);
        using var log = new LogCapture();

        identifier.Toggle();

        Assert.Equal(found, overlays.Shown.Count);
        Assert.Equal(["ScreenNap cannot read the monitors right now. Try again in a moment."], notifier.Messages);
        LogAssert.Logged(log, "ERROR", $"Identification overlays shown for {found} monitor(s) only");
    }

    private static MonitorInfo Monitor(string path, int left)
        => new(path, path, new RECT { Left = left, Right = left + 1920, Bottom = 1080 }, false, default);
}
