using System.Globalization;
using ScreenNap.Monitors;
using ScreenNap.Native;
using ScreenNap.Tests.TestDoubles;
using ScreenNap.Tray;
using Xunit;

namespace ScreenNap.Tests.Tray;

public sealed class MenuModelTests
{
    private const string VersionText = "ScreenNap 1.4.0";
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    [Trait("Requirement", "MENU-1")]
    [Trait("Requirement", "MENU-2")]
    [Trait("Requirement", "MENU-8")]
    internal void Build_NoMonitors_ContainsVersionSingleSeparatorAndExit()
    {
        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(), new HashSet<string>(), 0, VersionText, s_english);

        Assert.Collection(items,
            item => Assert.Equal(VersionText, item.Text),
            item => Assert.True(item.IsSeparator),
            item => Assert.Equal(MenuCommandIds.Exit, item.CommandId));
    }

    [Fact]
    [Trait("Requirement", "MENU-1")]
    [Trait("Requirement", "VER-2")]
    internal void Build_OneMonitor_PlacesDisabledVersionItemFirst()
    {
        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(Monitor("DISPLAY1")), new HashSet<string>(), 0, VersionText, s_english);

        Assert.Equal(MenuItem.Command(MenuCommandIds.None, VersionText, disabled: true), items[0]);
    }

    [Fact]
    [Trait("Requirement", "MENU-3")]
    [Trait("Requirement", "MENU-5")]
    [Trait("Requirement", "MON-2")]
    internal void Build_OneInactiveMonitor_CreatesUncheckedMonitorItem()
    {
        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(Monitor("DISPLAY1")), new HashSet<string>(), 0, VersionText, s_english);

        Assert.False(items[2].Checked);
        Assert.Equal(MenuCommandIds.MonitorBase, items[2].CommandId);
        Assert.StartsWith("&1", items[2].Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Requirement", "MENU-2")]
    [Trait("Requirement", "MENU-3")]
    [Trait("Requirement", "MENU-4")]
    [Trait("Requirement", "MENU-5")]
    [Trait("Requirement", "MENU-7")]
    internal void Build_MixedActiveMonitors_CreatesCompleteOrderedModel()
    {
        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(
            Enumerations.Complete(Monitor("DISPLAY1"), Monitor("DISPLAY2")),
            new HashSet<string>(["DISPLAY2"], StringComparer.Ordinal),
            1,
            VersionText,
            s_english);

        Assert.Collection(
            items,
            item => Assert.Equal(MenuItem.Command(MenuCommandIds.None, VersionText, disabled: true), item),
            item => Assert.Equal(MenuItem.Separator, item),
            item => Assert.Equal(MenuItem.Command(MenuCommandIds.MonitorBase, "&1  DISPLAY1  1920x1080"), item),
            item => Assert.Equal(MenuItem.Command(MenuCommandIds.MonitorBase + 1, "&2  DISPLAY2  1920x1080  (Active)", isChecked: true), item),
            item => Assert.Equal(MenuItem.Separator, item),
            item => Assert.Equal(MenuItem.Command(MenuCommandIds.ReleaseAll, "Release All"), item),
            item => Assert.Equal(MenuItem.Separator, item),
            item => Assert.Equal(MenuItem.Command(MenuCommandIds.Exit, "Exit"), item));
    }

    // A blackout stays live while a failed enumeration lists no monitor (MON-6, DISP-8)
    [Theory]
    [Trait("Requirement", "MENU-2")]
    [Trait("Requirement", "MENU-7")]
    [Trait("Requirement", "MENU-11")]
    [Trait("Requirement", "MON-6")]
    [InlineData(0)]
    [InlineData(1)]
    internal void Build_FailedEnumerationWithoutMonitors_SaysSoWithNoTwoSeparatorsInARow(int liveBlackouts)
    {
        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(new MonitorEnumeration([], false), new HashSet<string>(), liveBlackouts, VersionText, s_english);

        MenuItem separator = MenuItem.Separator;
        MenuItem[] releaseAll = liveBlackouts > 0 ? [MenuItem.Command(MenuCommandIds.ReleaseAll, "Release All"), separator] : [];
        Assert.Equal(
            [
                MenuItem.Command(MenuCommandIds.None, VersionText, disabled: true),
                separator,
                MenuItem.Command(MenuCommandIds.None, "Some monitors could not be read. Open this menu again.", disabled: true),
                separator,
                .. releaseAll,
                MenuItem.Command(MenuCommandIds.Exit, "Exit"),
            ],
            items);
    }

    [Fact]
    [Trait("Requirement", "MENU-10")]
    [Trait("Requirement", "MENU-11")]
    [Trait("Requirement", "MON-8")]
    internal void Build_MonitorOfUnknownIdentity_ListsItDisabledAndSaysSomeCouldNotBeRead()
    {
        MonitorInfo unread = MonitorInfo.WithUnknownIdentity("DISPLAY2", "DISPLAY2", new RECT { Right = 1920, Bottom = 1080 }, true);

        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(Monitor("DISPLAY1"), unread), new HashSet<string>(), 0, VersionText, s_english);

        Assert.Equal(MenuItem.Command(MenuCommandIds.MonitorBase, "&1  DISPLAY1  1920x1080"), items[2]);
        Assert.Equal(MenuItem.Command(MenuCommandIds.MonitorBase + 1, "&2  DISPLAY2  1920x1080  [Primary]", disabled: true), items[3]);
        Assert.True(items[4].IsSeparator);
        Assert.Equal(MenuItem.Command(MenuCommandIds.None, "Some monitors could not be read. Open this menu again.", disabled: true), items[5]);
    }

    [Theory]
    [Trait("Requirement", "MENU-4")]
    [InlineData("R&D Monitor", "&1  R&&D Monitor  1920x1080")]
    [InlineData("&&&", "&1  &&&&&&  1920x1080")]
    internal void Build_AmpersandInTheName_ShowsItAsText(string name, string expected)
    {
        MonitorInfo monitor = Monitor("DISPLAY1") with { FriendlyName = name };

        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(monitor), new HashSet<string>(), 0, VersionText, s_english);

        Assert.Equal(expected, items[2].Text);
    }

    [Theory]
    [InlineData(MenuCommandIds.None, 2, MenuCommandKind.None, null)]
    [InlineData(MenuCommandIds.MonitorBase, 2, MenuCommandKind.ToggleMonitor, 0)]
    [InlineData(MenuCommandIds.MonitorBase + 1, 2, MenuCommandKind.ToggleMonitor, 1)]
    [InlineData(MenuCommandIds.ReleaseAll, 2, MenuCommandKind.ReleaseAll, null)]
    [InlineData(MenuCommandIds.Exit, 2, MenuCommandKind.Exit, null)]
    [InlineData(MenuCommandIds.MonitorBase - 1, 2, MenuCommandKind.None, null)]
    [InlineData(MenuCommandIds.MonitorBase + 2, 2, MenuCommandKind.None, null)]
    [Trait("Requirement", "MENU-6")]
    [Trait("Requirement", "MENU-7")]
    [Trait("Requirement", "MENU-8")]
    [Trait("Requirement", "VER-2")]
    [Trait("Requirement", "MENU-9")]
    internal void Interpret_AnyCommandId_MapsToCommand(int id, int count, MenuCommandKind expectedKind, int? expectedIndex)
    {
        MenuCommand command = MenuCommandInterpreter.Interpret(id, count);

        Assert.Equal(expectedKind, command.Kind);
        Assert.Equal(expectedIndex, command.MonitorIndex);
    }

    [Fact]
    [Trait("Requirement", "MENU-9")]
    internal void Build_TenMonitors_ListsEveryMonitorWithItsNumber()
    {
        MonitorInfo[] monitors = [.. Enumerable.Range(1, 10).Select(number => Monitor($"DISPLAY{number}"))];

        IReadOnlyList<MenuItem> items = MenuModelBuilder.Build(Enumerations.Complete(monitors), new HashSet<string>(), 0, VersionText, s_english);

        Assert.Equal(
            Enumerable.Range(1, 10).Select(number => $"&{number}  DISPLAY{number}  1920x1080"),
            items.Where(item => item.CommandId >= MenuCommandIds.MonitorBase && item.CommandId < MenuCommandIds.ReleaseAll).Select(item => item.Text));
    }

    private static MonitorInfo Monitor(string path)
        => new(path, path, new RECT { Right = 1920, Bottom = 1080 }, false, null);
}
