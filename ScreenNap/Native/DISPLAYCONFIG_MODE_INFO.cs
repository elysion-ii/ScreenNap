using System.Runtime.InteropServices;

namespace ScreenNap.Native;

// QueryDisplayConfig fills an array of these; ScreenNap reads no mode, so the union of
// target, source, and desktop-image modes is held as its 48 bytes, giving the native
// 64-byte structure
[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_MODE_INFO
{
    internal uint infoType;
    internal uint id;
    internal LUID adapterId;
    private unsafe fixed ulong modeInfo[6];
}
