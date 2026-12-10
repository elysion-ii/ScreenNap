using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Monitors;

public sealed class MonitorEnumeratorTests
{
    [Fact]
    [Trait("Requirement", "MON-2")]
    [Trait("Requirement", "MON-4")]
    internal void EnumerateMonitors_EveryMonitorAnswers_ListsThemInEnumerationOrder()
    {
        FakeMonitorApi api = ThreeMonitors();

        IReadOnlyList<MonitorInfo> monitors = new MonitorEnumerator(api).EnumerateMonitors().Monitors;

        Assert.Equal([@"\\.\DISPLAY1", @"\\.\DISPLAY2", @"\\.\DISPLAY3"], monitors.Select(monitor => monitor.DevicePath));
        Assert.Equal([true, false, false], monitors.Select(monitor => monitor.IsPrimary));
        Assert.Equal(1920, monitors[1].Bounds.Left);
    }

    [Fact]
    [Trait("Requirement", "MON-5")]
    internal void EnumerateMonitors_OneMonitorFailsToAnswer_LeavesOnlyThatMonitorOut()
    {
        FakeMonitorApi api = ThreeMonitors();
        api.MonitorsFailingInformation.Add(1);
        using var log = new LogCapture();

        IReadOnlyList<MonitorInfo> monitors = new MonitorEnumerator(api).EnumerateMonitors().Monitors;

        Assert.Equal([@"\\.\DISPLAY1", @"\\.\DISPLAY3"], monitors.Select(monitor => monitor.DevicePath));
        LogAssert.Logged(log, "WARN", "GetMonitorInfoW failed; skipping the monitor");
    }

    [Theory]
    [Trait("Requirement", "MON-6")]
    [InlineData(0)]
    [InlineData(2)]
    internal void EnumerateMonitors_EnumerationFails_UsesTheMonitorsFoundBeforeTheFailureAndLogsIt(int foundBeforeFailure)
    {
        FakeMonitorApi api = ThreeMonitors();
        api.EnumerationFailsAfter = foundBeforeFailure;
        using var log = new LogCapture();

        IReadOnlyList<MonitorInfo> monitors = new MonitorEnumerator(api).EnumerateMonitors().Monitors;

        Assert.Equal(
            api.Monitors.Take(foundBeforeFailure).Select(monitor => monitor.DevicePath),
            monitors.Select(monitor => monitor.DevicePath));
        LogAssert.Logged(log, "WARN", $"EnumDisplayMonitors failed; using the monitors found before the failure (Win32 error: {FakeMonitorApi.FailureError})");
    }

    // Two monitors of the same model; the first lacks a friendly name and the third has no display path
    [Fact]
    [Trait("Requirement", "MON-3")]
    [Trait("Requirement", "MON-4")]
    [Trait("Requirement", "MON-7")]
    internal void EnumerateMonitors_DisplayTargetsReported_NamesAndIdentifiesEachMonitor()
    {
        FakeMonitorApi api = ThreeMonitors();
        api.Targets[@"\\.\DISPLAY1"] = new DisplayTarget(" ", "port 1", EdidTests.Build(0xAC10, 0xA0DB, 0, "SERIAL-A"));
        api.Targets[@"\\.\DISPLAY2"] = new DisplayTarget("DELL P2417H", "port 2", EdidTests.Build(0xAC10, 0xA0DB, 0, "SERIAL-B"));
        api.DisplayDeviceNames[@"\\.\DISPLAY1"] = "Generic PnP Monitor";

        IReadOnlyList<MonitorInfo> monitors = new MonitorEnumerator(api).EnumerateMonitors().Monitors;

        Assert.Equal(["Generic PnP Monitor", "DELL P2417H", "DISPLAY3"], monitors.Select(monitor => monitor.FriendlyName));
        Assert.Equal(
            [
                MonitorIdentity.For(api.Targets[@"\\.\DISPLAY1"].Edid, "port 1"),
                MonitorIdentity.For(api.Targets[@"\\.\DISPLAY2"].Edid, "port 2"),
                null,
            ],
            monitors.Select(monitor => monitor.Identity));
        Assert.NotEqual(monitors[0].Identity, monitors[1].Identity);
    }

    [Theory]
    [Trait("Requirement", "MON-9")]
    [InlineData(null, null, true)]
    [InlineData(1, null, false)]
    [InlineData(null, 2, false)]
    internal void EnumerateMonitors_FailureOrMonitorLeftOut_IsIncomplete(int? monitorFailing, int? enumerationFailsAfter, bool expectedComplete)
    {
        FakeMonitorApi api = ThreeMonitors();
        if (monitorFailing is { } failing)
            api.MonitorsFailingInformation.Add(failing);
        api.EnumerationFailsAfter = enumerationFailsAfter;

        Assert.Equal(expectedComplete, new MonitorEnumerator(api).EnumerateMonitors().IsComplete);
    }

    // Rows: read at once, read after the configuration changed while it was read, then unreadable
    [Theory]
    [Trait("Requirement", "MON-8")]
    [InlineData(new int[0], 1, false)]
    [InlineData(new[] { 122 }, 2, false)]
    [InlineData(new[] { 122, 122 }, 3, false)]
    [InlineData(new[] { 122, 122, 122 }, 3, true)]
    [InlineData(new[] { 87 }, 1, true)]
    internal void EnumerateMonitors_ConfigurationReads_RetriesAChangedConfigurationAtMostThreeTimes(int[] statuses, int expectedReads, bool expectedUnknown)
    {
        FakeMonitorApi api = TwoIdentifiedMonitors();
        foreach (int status in statuses)
            api.ConfigurationReadStatuses.Enqueue(status);
        using var log = new LogCapture();

        MonitorEnumeration enumeration = new MonitorEnumerator(api).EnumerateMonitors();

        Assert.Equal(expectedReads, api.ConfigurationReads);
        // The third monitor has no display path: unknown when nothing was read, else without identity
        Assert.All(enumeration.Monitors, monitor => Assert.Equal(expectedUnknown, monitor.IdentityUnknown));
        Assert.All(enumeration.Monitors.Take(2), monitor => Assert.Equal(expectedUnknown, monitor.Identity is null));
        Assert.True(enumeration.IsComplete);
        Assert.Equal(!expectedUnknown, enumeration.IsCertain);
        if (expectedUnknown)
            LogAssert.Logged(log, "WARN", "The display configuration cannot be read; every monitor's identity is unknown");
    }

    // A path whose read fails, or which reports blank names, leaves every monitor without a path
    // read unknown, while Windows reporting no path for a monitor leaves it without an identity
    [Theory]
    [Trait("Requirement", "MON-8")]
    [Trait("Requirement", "MON-4")]
    [InlineData("none", false)]
    [InlineData("target", true)]
    [InlineData("source", true)]
    [InlineData("blank", true)]
    internal void EnumerateMonitors_OnePathNotRead_MakesTheMonitorsWithoutAPathUnknown(string failure, bool expectedUnknown)
    {
        FakeMonitorApi api = TwoIdentifiedMonitors();
        switch (failure)
        {
            case "target":
                api.TargetNameFailures.Add(@"\\.\DISPLAY2");
                break;
            case "source":
                api.SourceNameFailures.Add(@"\\.\DISPLAY2");
                break;
            case "blank":
                api.Targets[@"\\.\DISPLAY2"] = new DisplayTarget("DELL P2417H", " ", null);
                break;
        }
        using var log = new LogCapture();

        IReadOnlyList<MonitorInfo> monitors = new MonitorEnumerator(api).EnumerateMonitors().Monitors;

        Assert.NotNull(monitors[0].Identity);
        Assert.False(monitors[0].IdentityUnknown);
        Assert.Equal(expectedUnknown, monitors[1].IdentityUnknown);
        Assert.Equal(expectedUnknown, monitors[1].Identity is null);
        Assert.Equal(expectedUnknown, monitors[2].IdentityUnknown);
        Assert.Null(monitors[2].Identity);
        if (expectedUnknown)
            LogAssert.Logged(log, "WARN", "that monitor's identity is unknown");
        else
            Assert.DoesNotContain(log.Entries, entry => entry.Level == "WARN");
    }

    private static FakeMonitorApi TwoIdentifiedMonitors()
    {
        FakeMonitorApi api = ThreeMonitors();
        api.Targets[@"\\.\DISPLAY1"] = new DisplayTarget("DELL P2417H", "port 1", EdidTests.Build(0xAC10, 0xA0DB, 0, "SERIAL-A"));
        api.Targets[@"\\.\DISPLAY2"] = new DisplayTarget("DELL P2417H", "port 2", EdidTests.Build(0xAC10, 0xA0DB, 0, "SERIAL-B"));
        return api;
    }

    private static FakeMonitorApi ThreeMonitors()
    {
        var api = new FakeMonitorApi();
        api.Monitors.Add((new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }, true, @"\\.\DISPLAY1"));
        api.Monitors.Add((new RECT { Left = 1920, Top = 0, Right = 3840, Bottom = 1080 }, false, @"\\.\DISPLAY2"));
        api.Monitors.Add((new RECT { Left = -1920, Top = 0, Right = 0, Bottom = 1080 }, false, @"\\.\DISPLAY3"));
        return api;
    }
}
