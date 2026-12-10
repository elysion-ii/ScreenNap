using ScreenNap.Logging;
using ScreenNap.Native;

namespace ScreenNap.Monitors;

internal sealed class MonitorEnumerator
{
    // The display configuration is read again when it changed while it was read, at most
    // this many times in all (specification MON-8)
    private const int MaximumConfigurationReads = 3;

    private readonly IMonitorApi _api;

    internal MonitorEnumerator(IMonitorApi api)
    {
        _api = api;
    }

    internal MonitorEnumeration EnumerateMonitors()
    {
        var monitors = new List<MonitorInfo>();
        bool everyMonitorRead = true;
        (Dictionary<string, DisplayTarget> targets, bool everyPathRead) = ReadDisplayTargets();

        bool enumerated = _api.EnumDisplayMonitors(hMonitor =>
        {
            // The monitors after this one take the following numbers (specification MON-5)
            if (!_api.GetMonitorInfo(hMonitor, out RECT bounds, out uint flags, out string devicePath))
            {
                Logger.Warn("GetMonitorInfoW failed; skipping the monitor", _api.LastError);
                everyMonitorRead = false;
                return true;
            }

            monitors.Add(Describe(devicePath, bounds, (flags & WindowStyles.MONITORINFOF_PRIMARY) != 0, targets.GetValueOrDefault(devicePath), everyPathRead));
            return true;
        });
        // The monitors found before the failure are used (specification MON-6)
        if (!enumerated)
            Logger.Warn("EnumDisplayMonitors failed; using the monitors found before the failure", _api.LastError);

        var enumeration = new MonitorEnumeration(monitors, enumerated && everyMonitorRead);
        LogEnumeration(enumeration);
        return enumeration;
    }

    private MonitorInfo Describe(string devicePath, RECT bounds, bool isPrimary, DisplayTarget? target, bool everyPathRead)
    {
        string friendlyName = MonitorNameResolver.Resolve(
            devicePath,
            target?.FriendlyName,
            string.IsNullOrWhiteSpace(target?.FriendlyName) ? _api.GetDisplayDeviceName(devicePath) : null);

        // The identity does not depend on whether Windows reports a friendly name (specification MON-7);
        // a monitor without a path read is unknown when some path could not be read (MON-8)
        if (target is not null)
            return new MonitorInfo(devicePath, friendlyName, bounds, isPrimary, MonitorIdentity.For(target.Edid, target.Connection));
        return everyPathRead
            ? new MonitorInfo(devicePath, friendlyName, bounds, isPrimary, null)
            : MonitorInfo.WithUnknownIdentity(devicePath, friendlyName, bounds, isPrimary);
    }

    // The monitor of each display path read, keyed by GDI device name, and whether every
    // path of the configuration was read (specification MON-8)
    private (Dictionary<string, DisplayTarget> Targets, bool EveryPathRead) ReadDisplayTargets()
    {
        var targets = new Dictionary<string, DisplayTarget>(StringComparer.Ordinal);
        int status = WindowStyles.ERROR_INSUFFICIENT_BUFFER;
        IReadOnlyList<DisplayPath> paths = [];
        for (int attempt = 0; attempt < MaximumConfigurationReads && status == WindowStyles.ERROR_INSUFFICIENT_BUFFER; attempt++)
            status = _api.QueryDisplayPaths(out paths);

        if (status != WindowStyles.ERROR_SUCCESS)
        {
            Logger.Warn("The display configuration cannot be read; every monitor's identity is unknown", status);
            return (targets, false);
        }

        bool everyPathRead = true;
        foreach (DisplayPath path in paths)
        {
            int targetStatus = _api.GetTargetName(path, out string friendlyName, out string connection);
            if (targetStatus != WindowStyles.ERROR_SUCCESS)
            {
                Logger.Warn("DisplayConfigGetDeviceInfo failed for a target name; that monitor's identity is unknown", targetStatus);
                everyPathRead = false;
                continue;
            }

            int sourceStatus = _api.GetSourceName(path, out string gdiDeviceName);
            if (sourceStatus != WindowStyles.ERROR_SUCCESS)
            {
                Logger.Warn("DisplayConfigGetDeviceInfo failed for a source name; that monitor's identity is unknown", sourceStatus);
                everyPathRead = false;
                continue;
            }

            if (string.IsNullOrWhiteSpace(gdiDeviceName) || string.IsNullOrWhiteSpace(connection))
            {
                Logger.Warn($"A display path reports a blank device name or connection ({gdiDeviceName}); that monitor's identity is unknown");
                everyPathRead = false;
                continue;
            }

            targets[gdiDeviceName] = new DisplayTarget(friendlyName, connection, _api.ReadEdid(connection));
        }

        return (targets, everyPathRead);
    }

    private static void LogEnumeration(MonitorEnumeration enumeration)
    {
        string completeness = enumeration.IsComplete ? "" : " (incomplete)";
        Logger.Info($"Monitors enumerated: {enumeration.Monitors.Count} found{completeness}");
        for (int i = 0; i < enumeration.Monitors.Count; i++)
        {
            MonitorInfo m = enumeration.Monitors[i];
            string primary = m.IsPrimary ? " Primary" : "";
            string identity = m.Identity?.Value ?? (m.IdentityUnknown ? "unknown identity" : "no identity");
            Logger.Info($"  #{i + 1} \"{m.FriendlyName}\" ({m.Bounds.Left},{m.Bounds.Top} {m.Bounds.Width}x{m.Bounds.Height}){primary} {m.DevicePath} [{identity}]");
        }
    }
}
