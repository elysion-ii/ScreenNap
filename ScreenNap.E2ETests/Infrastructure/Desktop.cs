using System.Runtime.InteropServices;

namespace ScreenNap.E2ETests.Infrastructure;

internal static class Desktop
{
    private const int WindowStringCapacity = 256;

    // Rectangles and pixels are read in the DPI awareness of the window they belong to, so they
    // compare with the coordinates that window's process used to place it
    internal static T MeasuredAs<T>(IntPtr window, Func<T> measurement)
    {
        nint context = Win32.GetWindowDpiAwarenessContext(window);
        if (context == 0)
            throw new InvalidOperationException("GetWindowDpiAwarenessContext returned no context");

        nint previous = Win32.SetThreadDpiAwarenessContext(context);
        if (previous == 0)
            throw new InvalidOperationException("SetThreadDpiAwarenessContext rejected the window's context");
        T result;
        try
        {
            result = measurement();
        }
        catch
        {
            // Restored as far as it can be while the measurement's own failure propagates
            _ = Win32.SetThreadDpiAwarenessContext(previous);
            throw;
        }

        if (Win32.SetThreadDpiAwarenessContext(previous) == 0)
            throw new InvalidOperationException("SetThreadDpiAwarenessContext could not restore the test thread's context");
        return result;
    }

    // A failure inside a callback stops the enumeration and is thrown after it returns: an
    // exception cannot pass back through the Windows code that called the callback
    internal static IReadOnlyList<RECT> Monitors()
    {
        var monitors = new List<RECT>();
        bool informationFailed = false;
        bool enumerated = Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr _, ref RECT _, nint _) =>
        {
            var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (!Win32.GetMonitorInfoW(hMonitor, ref info))
            {
                informationFailed = true;
                return false;
            }
            monitors.Add(info.rcMonitor);
            return true;
        }, 0);
        if (informationFailed)
            throw new InvalidOperationException("GetMonitorInfoW failed while listing monitors");
        if (!enumerated)
            throw new InvalidOperationException("EnumDisplayMonitors failed");
        return monitors;
    }

    internal static IReadOnlyList<IntPtr> TopLevelWindows(int processId)
    {
        var windows = new List<IntPtr>();
        int ownerError = 0;
        bool enumerated = Win32.EnumWindows((hWnd, lParam) =>
        {
            if (Win32.GetWindowThreadProcessId(hWnd, out uint ownerId) == 0)
            {
                // A window destroyed meanwhile belongs to no process any more
                int error = Marshal.GetLastWin32Error();
                if (error == Win32.ERROR_INVALID_WINDOW_HANDLE)
                    return true;
                ownerError = error;
                return false;
            }
            if (ownerId == (uint)processId)
                windows.Add(hWnd);
            return true;
        }, 0);
        if (ownerError != 0)
            throw new InvalidOperationException($"GetWindowThreadProcessId failed (Win32 error: {ownerError})");
        if (!enumerated)
            throw new InvalidOperationException("EnumWindows failed");
        return windows;
    }

    internal static IReadOnlyList<IntPtr> TopLevelWindows(int processId, string className)
        => TopLevelWindows(processId).Where(hWnd => ClassName(hWnd) == className).ToList();

    internal static IReadOnlyList<IntPtr> VisibleTopLevelWindows(int processId, string className)
        => TopLevelWindows(processId, className).Where(Win32.IsWindowVisible).ToList();

    internal static IReadOnlyList<IntPtr> VisibleTopLevelWindows(int processId)
        => TopLevelWindows(processId).Where(Win32.IsWindowVisible).ToList();

    internal static RECT Bounds(IntPtr hWnd)
    {
        if (!Win32.GetWindowRect(hWnd, out RECT rect))
            throw new InvalidOperationException($"GetWindowRect failed (Win32 error: {Marshal.GetLastWin32Error()})");
        return rect;
    }

    // Zero is a valid style, so a failure shows only in the last error, which the call clears first
    internal static long ExtendedStyle(IntPtr hWnd)
    {
        long style = Win32.GetWindowLongPtrW(hWnd, Win32.GWL_EXSTYLE);
        if (style == 0 && Marshal.GetLastWin32Error() is int error and not 0)
            throw new InvalidOperationException($"GetWindowLongPtrW failed (Win32 error: {error})");
        return style;
    }

    // An empty text is valid, so a failure shows only in the last error, which the call clears first
    internal static unsafe string Text(IntPtr hWnd)
    {
        char* buffer = stackalloc char[WindowStringCapacity];
        int length = Win32.GetWindowTextW(hWnd, buffer, WindowStringCapacity);
        if (length == 0 && Marshal.GetLastWin32Error() is int error and not 0)
            throw new InvalidOperationException($"GetWindowTextW failed (Win32 error: {error})");
        return new string(buffer, 0, length);
    }

    internal static uint PixelAt(int x, int y)
    {
        IntPtr screen = Win32.GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
            throw new InvalidOperationException("GetDC failed for the screen");
        uint pixel = Win32.GetPixel(screen, x, y);
        if (Win32.ReleaseDC(IntPtr.Zero, screen) == 0)
            throw new InvalidOperationException("ReleaseDC failed for the screen");
        if (pixel == Win32.CLR_INVALID)
            throw new InvalidOperationException($"GetPixel could not read the pixel at {x},{y}");
        return pixel;
    }

    // The window a click at the point would reach
    internal static IntPtr WindowAt(int x, int y) => Win32.WindowFromPoint(new POINT { X = x, Y = y });

    internal static bool CursorIsHidden()
    {
        var info = new CURSORINFO { cbSize = (uint)Marshal.SizeOf<CURSORINFO>() };
        if (!Win32.GetCursorInfo(ref info))
            throw new InvalidOperationException($"GetCursorInfo failed (Win32 error: {Marshal.GetLastWin32Error()})");
        return info.hCursor == IntPtr.Zero || (info.flags & Win32.CURSOR_SHOWING) == 0;
    }

    internal static void MoveCursor(int x, int y)
    {
        if (!Win32.SetCursorPos(x, y))
            throw new InvalidOperationException($"SetCursorPos failed (Win32 error: {Marshal.GetLastWin32Error()})");
    }

    // Call through ScreenNapApp.Measure: a DPI-unaware caller always reads 96
    internal static uint MonitorDpi(RECT monitor)
    {
        IntPtr handle = Win32.MonitorFromPoint(
            new POINT { X = monitor.Left + monitor.Width / 2, Y = monitor.Top + monitor.Height / 2 },
            Win32.MONITOR_DEFAULTTONEAREST);
        int result = Win32.GetDpiForMonitor(handle, Win32.MDT_EFFECTIVE_DPI, out uint dpi, out _);
        if (result != 0)
            throw new InvalidOperationException($"GetDpiForMonitor failed (HRESULT 0x{result:X8})");
        return dpi;
    }

    internal static IntPtr First(IReadOnlyList<IntPtr> windows) => windows.Count > 0 ? windows[0] : IntPtr.Zero;

    // Null for a window destroyed meanwhile; every window has a class name, so no name is a failure
    private static unsafe string? ClassName(IntPtr hWnd)
    {
        char* buffer = stackalloc char[WindowStringCapacity];
        int length = Win32.GetClassNameW(hWnd, buffer, WindowStringCapacity);
        if (length > 0)
            return new string(buffer, 0, length);
        int error = Marshal.GetLastWin32Error();
        if (error == Win32.ERROR_INVALID_WINDOW_HANDLE)
            return null;
        throw new InvalidOperationException($"GetClassNameW failed (Win32 error: {error})");
    }
}
