using ScreenNap.Monitors;

namespace ScreenNap.Tests.TestDoubles;

// How a unit test builds the result of an enumeration that read every monitor
internal static class Enumerations
{
    internal static MonitorEnumeration Complete(params MonitorInfo[] monitors) => new(monitors, true);
}
