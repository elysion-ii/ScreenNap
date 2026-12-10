namespace ScreenNap.Monitors;

// The order in which a monitor's name falls back (specification MON-3)
internal static class MonitorNameResolver
{
    private const string DevicePathPrefix = @"\\.\";

    internal static string Resolve(string devicePath, string? friendlyName, string? displayDeviceName)
    {
        if (!string.IsNullOrWhiteSpace(friendlyName))
            return friendlyName;

        if (!string.IsNullOrWhiteSpace(displayDeviceName))
            return displayDeviceName;

        return devicePath.StartsWith(DevicePathPrefix, StringComparison.Ordinal)
            ? devicePath[DevicePathPrefix.Length..]
            : devicePath;
    }
}
