using ScreenNap.Native;

namespace ScreenNap.Monitors;

// The display functions monitor enumeration calls, behind one interface so a unit test can
// make any of them fail (docs/rules/ScreenNap.md, Win32 and P/Invoke)
internal interface IMonitorApi
{
    // The Win32 error code the most recent call left
    int LastError { get; }

    // Calls onMonitor with each display monitor's handle while it returns true; false when
    // the enumeration itself fails, possibly after some monitors were reported
    bool EnumDisplayMonitors(Func<IntPtr, bool> onMonitor);

    bool GetMonitorInfo(IntPtr monitor, out RECT bounds, out uint flags, out string devicePath);

    // The active display paths; returns a Win32 error code, zero on success, with no paths
    // otherwise (ERROR_INSUFFICIENT_BUFFER when the configuration changed while it was read)
    int QueryDisplayPaths(out IReadOnlyList<DisplayPath> paths);

    // The name and device interface path of the path's monitor; returns a Win32 error code,
    // zero on success
    int GetTargetName(DisplayPath path, out string friendlyName, out string connection);

    // The GDI device name of the path's source; returns a Win32 error code, zero on success
    int GetSourceName(DisplayPath path, out string gdiDeviceName);

    // The EDID the display driver stores for the monitor at that connection; null when it
    // cannot be read
    byte[]? ReadEdid(string connection);

    // Null when the display device has no name
    string? GetDisplayDeviceName(string devicePath);
}
