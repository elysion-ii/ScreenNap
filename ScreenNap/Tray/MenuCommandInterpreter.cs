namespace ScreenNap.Tray;

internal static class MenuCommandInterpreter
{
    internal static MenuCommand Interpret(int commandId, int monitorCount)
    {
        if (commandId == MenuCommandIds.Exit)
            return MenuCommand.Exit;
        if (commandId == MenuCommandIds.ReleaseAll)
            return MenuCommand.ReleaseAll;

        int monitorIndex = commandId - MenuCommandIds.MonitorBase;
        return monitorIndex >= 0 && monitorIndex < monitorCount
            ? MenuCommand.ToggleMonitor(monitorIndex)
            : MenuCommand.None;
    }
}
