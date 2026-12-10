using ScreenNap.Monitors;
using ScreenNap.Native;

namespace ScreenNap.Tests.Monitors;

// Stands in for Windows' display functions: it reports the monitors a test lists, fails the
// information request of the monitors a test names, reports one display path for each
// display target a test sets, fails the reads a test names, and can end the enumeration
// with a failure
internal sealed class FakeMonitorApi : IMonitorApi
{
    internal const int FailureError = 1461;

    public int LastError { get; private set; }

    internal List<(RECT Bounds, bool IsPrimary, string DevicePath)> Monitors { get; } = [];
    internal HashSet<int> MonitorsFailingInformation { get; } = [];
    // The enumeration fails after reporting this many monitors
    internal int? EnumerationFailsAfter { get; set; }

    // The display target Windows reports for each GDI device name, one display path each
    internal Dictionary<string, DisplayTarget> Targets { get; } = new(StringComparer.Ordinal);
    // The secondary display-device name of each GDI device name
    internal Dictionary<string, string> DisplayDeviceNames { get; } = new(StringComparer.Ordinal);
    // The status of each successive read of the display configuration; success once used up
    internal Queue<int> ConfigurationReadStatuses { get; } = [];
    internal int ConfigurationReads { get; private set; }
    // GDI device names whose path's target name, or source name, cannot be read
    internal HashSet<string> TargetNameFailures { get; } = new(StringComparer.Ordinal);
    internal HashSet<string> SourceNameFailures { get; } = new(StringComparer.Ordinal);

    public bool EnumDisplayMonitors(Func<IntPtr, bool> onMonitor)
    {
        int reported = EnumerationFailsAfter ?? Monitors.Count;
        for (int i = 0; i < reported; i++)
        {
            if (!onMonitor(new IntPtr(i + 1)))
                return true;
        }

        if (EnumerationFailsAfter is null)
            return true;
        LastError = FailureError;
        return false;
    }

    public bool GetMonitorInfo(IntPtr monitor, out RECT bounds, out uint flags, out string devicePath)
    {
        int index = checked((int)monitor) - 1;
        if (MonitorsFailingInformation.Contains(index))
        {
            LastError = FailureError;
            bounds = default;
            flags = 0;
            devicePath = string.Empty;
            return false;
        }

        (bounds, bool isPrimary, devicePath) = Monitors[index];
        flags = isPrimary ? WindowStyles.MONITORINFOF_PRIMARY : 0;
        return true;
    }

    public int QueryDisplayPaths(out IReadOnlyList<DisplayPath> paths)
    {
        ConfigurationReads++;
        int status = ConfigurationReadStatuses.Count > 0 ? ConfigurationReadStatuses.Dequeue() : WindowStyles.ERROR_SUCCESS;
        paths = status == WindowStyles.ERROR_SUCCESS
            ? [.. Enumerable.Range(0, Targets.Count).Select(i => new DisplayPath(default, (uint)i, default, (uint)i))]
            : [];
        return status;
    }

    public int GetTargetName(DisplayPath path, out string friendlyName, out string connection)
    {
        (string gdiDeviceName, DisplayTarget target) = TargetOf(path);
        friendlyName = target.FriendlyName;
        connection = target.Connection;
        return TargetNameFailures.Contains(gdiDeviceName) ? FailureError : WindowStyles.ERROR_SUCCESS;
    }

    public int GetSourceName(DisplayPath path, out string gdiDeviceName)
    {
        (gdiDeviceName, _) = TargetOf(path);
        return SourceNameFailures.Contains(gdiDeviceName) ? FailureError : WindowStyles.ERROR_SUCCESS;
    }

    public byte[]? ReadEdid(string connection) => Targets.Values.First(target => target.Connection == connection).Edid;

    public string? GetDisplayDeviceName(string devicePath) => DisplayDeviceNames.GetValueOrDefault(devicePath);

    private (string GdiDeviceName, DisplayTarget Target) TargetOf(DisplayPath path)
    {
        KeyValuePair<string, DisplayTarget> entry = Targets.ElementAt((int)path.SourceId);
        return (entry.Key, entry.Value);
    }
}
