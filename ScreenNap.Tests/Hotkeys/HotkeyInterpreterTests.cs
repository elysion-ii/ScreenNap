using ScreenNap.Hotkeys;
using ScreenNap.Tests.TestDoubles;
using Xunit;

namespace ScreenNap.Tests.Hotkeys;

public sealed class HotkeyInterpreterTests
{
    [Theory]
    [InlineData(HotkeyInterpreter.IdentifyHotkeyId, HotkeyActionKind.Identify, null)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, HotkeyActionKind.ToggleMonitor, 0)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase + 8, HotkeyActionKind.ToggleMonitor, 8)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase - 1, HotkeyActionKind.None, null)]
    [InlineData(HotkeyInterpreter.IdentifyHotkeyId + 1, HotkeyActionKind.None, null)]
    [InlineData(int.MaxValue, HotkeyActionKind.None, null)]
    [Trait("Requirement", "HK-2")]
    [Trait("Requirement", "HK-3")]
    [Trait("Requirement", "MON-2")]
    internal void Interpret_AnyHotkeyId_MapsToAction(int id, HotkeyActionKind expectedKind, int? expectedIndex)
    {
        HotkeyAction action = HotkeyInterpreter.Interpret(id);

        Assert.Equal(expectedKind, action.Kind);
        Assert.Equal(expectedIndex, action.MonitorIndex);
    }

    [Theory]
    [Trait("Requirement", "ERR-7")]
    [Trait("Requirement", "L10N-5")]
    [InlineData("en-US", 0, "Ctrl+Shift+Alt+0")]
    [InlineData("en-US", 1, "Ctrl+Shift+Alt+1")]
    [InlineData("en-US", 9, "Ctrl+Shift+Alt+9")]
    [InlineData("ja-JP", 1, "Ctrl+Shift+Alt+1")]
    internal void CombinationFor_AnyDigitAndCulture_NamesTheHotkey(string culture, int digit, string expected)
    {
        using var scope = new CultureScope(culture);

        Assert.Equal(expected, HotkeyInterpreter.CombinationFor(digit));
    }

    [Theory]
    [Trait("Requirement", "HK-1")]
    [Trait("Requirement", "HK-3")]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, 1, 0x31u)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase + 8, 9, 0x39u)]
    [InlineData(HotkeyInterpreter.IdentifyHotkeyId, 0, 0x30u)]
    internal void DigitAndVirtualKeyFor_AnyHotkeyId_NameItsDigitKey(int id, int expectedDigit, uint expectedVirtualKey)
    {
        Assert.Equal(expectedDigit, HotkeyInterpreter.DigitFor(id));
        Assert.Equal(expectedVirtualKey, HotkeyInterpreter.VirtualKeyFor(id));
    }

    [Fact]
    [Trait("Requirement", "HK-1")]
    [Trait("Requirement", "HK-3")]
    internal void HotkeyIds_Always_ListsDigitsOneToNineThenZero()
    {
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 0], HotkeyInterpreter.HotkeyIds.Select(HotkeyInterpreter.DigitFor));
    }

    [Theory]
    [Trait("Requirement", "HK-5")]
    [InlineData(null, HotkeyInterpreter.MonitorHotkeyIdBase + 1, false, false)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, HotkeyInterpreter.MonitorHotkeyIdBase, true, false)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, HotkeyInterpreter.MonitorHotkeyIdBase + 1, false, false)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, HotkeyInterpreter.MonitorHotkeyIdBase + 1, true, true)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase + 1, HotkeyInterpreter.MonitorHotkeyIdBase, true, true)]
    [InlineData(HotkeyInterpreter.MonitorHotkeyIdBase, HotkeyInterpreter.IdentifyHotkeyId, true, true)]
    [InlineData(HotkeyInterpreter.IdentifyHotkeyId, HotkeyInterpreter.MonitorHotkeyIdBase, true, true)]
    internal void IsChordedPress_AnyHeldState_IgnoresOnlyAnotherDigitWhileTheFirstIsHeld(int? lastActed, int pressed, bool lastActedKeyHeld, bool expected)
    {
        Assert.Equal(expected, HotkeyInterpreter.IsChordedPress(lastActed, pressed, lastActedKeyHeld));
    }
}
