using ScreenNap.Native;

namespace ScreenNap.Monitors;

// Identity is null when Windows reports no display path for the monitor (specification
// MON-4), and also when its display path could not be read, which IdentityUnknown tells
// apart (specification MON-8)
internal sealed record MonitorInfo(string DevicePath, string FriendlyName, RECT Bounds, bool IsPrimary, MonitorIdentity? Identity)
{
    // Read-only, so a copy made with "with" cannot give an identity to a monitor whose
    // identity is unknown
    internal MonitorIdentity? Identity { get; } = Identity;

    internal bool IdentityUnknown { get; private init; }

    internal static MonitorInfo WithUnknownIdentity(string devicePath, string friendlyName, RECT bounds, bool isPrimary)
        => new(devicePath, friendlyName, bounds, isPrimary, null) { IdentityUnknown = true };

    // Whether this record denotes the monitor of that identity and path: the same physical
    // monitor, or for a monitor without a physical identity the same display device path
    // (specification MON-7, INV-2). A monitor whose identity is unknown denotes none (MON-8).
    internal bool Denotes(MonitorIdentity? identity, string devicePath)
        => !IdentityUnknown && (Identity is { } own
            ? identity == own
            : identity is null && string.Equals(DevicePath, devicePath, StringComparison.Ordinal));
}
