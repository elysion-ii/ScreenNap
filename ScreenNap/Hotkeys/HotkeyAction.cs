namespace ScreenNap.Hotkeys;

// What a hotkey does; only a monitor toggle names a monitor, by its zero-based index
internal readonly record struct HotkeyAction
{
    private HotkeyAction(HotkeyActionKind kind, int? monitorIndex)
    {
        Kind = kind;
        MonitorIndex = monitorIndex;
    }

    internal HotkeyActionKind Kind { get; }
    internal int? MonitorIndex { get; }

    internal static HotkeyAction None => new(HotkeyActionKind.None, null);
    internal static HotkeyAction Identify => new(HotkeyActionKind.Identify, null);

    internal static HotkeyAction ToggleMonitor(int monitorIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(monitorIndex);
        return new(HotkeyActionKind.ToggleMonitor, monitorIndex);
    }
}
