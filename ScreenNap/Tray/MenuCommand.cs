namespace ScreenNap.Tray;

// What a menu command does; only a monitor toggle names a monitor, by its zero-based index
internal readonly record struct MenuCommand
{
    private MenuCommand(MenuCommandKind kind, int? monitorIndex)
    {
        Kind = kind;
        MonitorIndex = monitorIndex;
    }

    internal MenuCommandKind Kind { get; }
    internal int? MonitorIndex { get; }

    internal static MenuCommand None => new(MenuCommandKind.None, null);
    internal static MenuCommand Exit => new(MenuCommandKind.Exit, null);
    internal static MenuCommand ReleaseAll => new(MenuCommandKind.ReleaseAll, null);

    internal static MenuCommand ToggleMonitor(int monitorIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(monitorIndex);
        return new(MenuCommandKind.ToggleMonitor, monitorIndex);
    }
}
