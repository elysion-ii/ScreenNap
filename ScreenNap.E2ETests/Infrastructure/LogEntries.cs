namespace ScreenNap.E2ETests.Infrastructure;

// The texts of ScreenNap's log entries that end-to-end tests wait for, as ScreenNap writes them
internal static class LogEntries
{
    internal const string ApplicationExiting = "Application exiting";
    internal const string DisplayChangeDebounced = "Display configuration changed (debounced)";
    internal const string MonitorsEnumerated = "Monitors enumerated";
    internal const string BlackoutToggledOn = "Blackout toggled on";
    internal const string BlackoutToggledOff = "Blackout toggled off";
    internal const string ReleasingAll = "Releasing all blackout windows";

    internal static string HotkeyNotRegistered(int digit) => $"Failed to register hotkey Ctrl+Shift+Alt+{digit}";
}
