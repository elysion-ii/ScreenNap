using System.Runtime.InteropServices;
using ScreenNap.Native;
using Xunit;

namespace ScreenNap.Tests.Native;

// QueryDisplayConfig writes its arrays with the native element sizes, so the managed
// structures must match them
public sealed class DisplayConfigStructuresTests
{
    [Fact]
    internal void SizeOf_ModeInfo_IsTheNative64Bytes()
    {
        Assert.Equal(64, Marshal.SizeOf<DISPLAYCONFIG_MODE_INFO>());
    }

    [Fact]
    internal void SizeOf_PathInfo_IsTheNative72Bytes()
    {
        Assert.Equal(72, Marshal.SizeOf<DISPLAYCONFIG_PATH_INFO>());
    }
}
