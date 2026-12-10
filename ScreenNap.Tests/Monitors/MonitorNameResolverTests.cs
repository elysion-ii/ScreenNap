using ScreenNap.Monitors;
using Xunit;

namespace ScreenNap.Tests.Monitors;

public sealed class MonitorNameResolverTests
{
    // Rows: no names, then empty and blank names, then each name in its turn
    [Theory]
    [Trait("Requirement", "MON-3")]
    [InlineData(null, null, @"\\.\DISPLAY1", "DISPLAY1")]
    [InlineData("", "", @"\\.\DISPLAY1", "DISPLAY1")]
    [InlineData(" ", " ", "DISPLAY1", "DISPLAY1")]
    [InlineData(null, "Fallback", @"\\.\DISPLAY1", "Fallback")]
    [InlineData("", "Fallback", @"\\.\DISPLAY1", "Fallback")]
    [InlineData(" ", "Fallback", @"\\.\DISPLAY1", "Fallback")]
    [InlineData("Dell", "Fallback", @"\\.\DISPLAY1", "Dell")]
    internal void Resolve_AnyNames_FallsBackInOrder(string? friendlyName, string? displayDeviceName, string devicePath, string expected)
    {
        Assert.Equal(expected, MonitorNameResolver.Resolve(devicePath, friendlyName, displayDeviceName));
    }
}
