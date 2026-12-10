using System.Globalization;
using ScreenNap.Native;

namespace ScreenNap.Hotkeys;

internal static class HotkeyInterpreter
{
    private const int MonitorHotkeyCount = 9;
    internal const int MonitorHotkeyIdBase = 3000;
    internal const int IdentifyHotkeyId = 3009;
    private const int IdentifyDigit = 0;

    // The modifiers every hotkey is registered with, and the same combination as the user
    // reads it: keep the two together (specification HK-1)
    internal const uint Modifiers = WindowStyles.MOD_CONTROL | WindowStyles.MOD_SHIFT | WindowStyles.MOD_ALT | WindowStyles.MOD_NOREPEAT;
    private const string ModifiersText = "Ctrl+Shift+Alt+";

    internal static IReadOnlyList<int> HotkeyIds { get; } =
        [.. Enumerable.Range(MonitorHotkeyIdBase, MonitorHotkeyCount), IdentifyHotkeyId];

    internal static string CombinationFor(int digit) => string.Create(CultureInfo.InvariantCulture, $"{ModifiersText}{digit}");

    internal static int DigitFor(int hotkeyId)
        => hotkeyId == IdentifyHotkeyId ? IdentifyDigit : hotkeyId - MonitorHotkeyIdBase + 1;

    internal static uint VirtualKeyFor(int hotkeyId) => WindowStyles.VK_0 + (uint)DigitFor(hotkeyId);

    internal static HotkeyAction Interpret(int hotkeyId)
    {
        if (hotkeyId == IdentifyHotkeyId)
            return HotkeyAction.Identify;

        int monitorIndex = hotkeyId - MonitorHotkeyIdBase;
        return monitorIndex >= 0 && monitorIndex < MonitorHotkeyCount
            ? HotkeyAction.ToggleMonitor(monitorIndex)
            : HotkeyAction.None;
    }

    // A digit pressed while the digit of the last hotkey acted on is still held is part of a
    // chord, and only the first digit of a chord acts (specification HK-5)
    internal static bool IsChordedPress(int? lastActedHotkeyId, int hotkeyId, bool lastActedKeyHeld)
        => lastActedHotkeyId is { } lastActed && lastActed != hotkeyId && lastActedKeyHeld;
}
