using ScreenNap.Native;

namespace ScreenNap.Monitors;

// One active display path: the adapter and ID of its source (the GDI device) and of its
// target (the monitor's connection)
internal readonly record struct DisplayPath(LUID SourceAdapter, uint SourceId, LUID TargetAdapter, uint TargetId);
