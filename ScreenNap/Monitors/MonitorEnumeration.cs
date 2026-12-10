namespace ScreenNap.Monitors;

// The monitors of one enumeration, and whether it is complete: false when the enumeration
// failed or left out a monitor that could not be read (specification MON-5, MON-6, MON-9)
internal sealed record MonitorEnumeration(IReadOnlyList<MonitorInfo> Monitors, bool IsComplete)
{
    // Whether a monitor missing from this enumeration is really gone: the enumeration is
    // complete and every identity in it is known (specification MON-8, MON-9, DISP-8)
    internal bool IsCertain => IsComplete && !Monitors.Any(monitor => monitor.IdentityUnknown);
}
