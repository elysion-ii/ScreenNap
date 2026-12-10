using ScreenNap.Monitors;
using Xunit;

namespace ScreenNap.Tests.Monitors;

public sealed class MonitorIdentityTests
{
    private const string FirstPort = @"\\?\DISPLAY#DELA0DB#5&1f3a8ef1&0&UID4352#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
    private const string SecondPort = @"\\?\DISPLAY#DELA0DB#5&1f3a8ef1&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";

    // Two monitors with EDIDs of these products and serial numbers, on these connections
    [Theory]
    [Trait("Requirement", "MON-7")]
    [InlineData((ushort)0xA0DB, 0u, "ABC123", FirstPort, (ushort)0xA0DB, 0u, "ABC124", SecondPort, false)]
    [InlineData((ushort)0xA0DB, 7u, null, FirstPort, (ushort)0xA0DB, 7u, null, SecondPort, true)]
    [InlineData((ushort)0xA0DB, 7u, null, FirstPort, (ushort)0xA0DC, 7u, null, FirstPort, false)]
    internal void For_TwoEdidsWithSerialNumbers_AreTheSameMonitorOnlyForTheSameModelAndSerialNumber(
        ushort firstProduct, uint firstSerial, string? firstSerialText, string firstConnection,
        ushort secondProduct, uint secondSerial, string? secondSerialText, string secondConnection,
        bool expectedSame)
    {
        MonitorIdentity first = MonitorIdentity.For(EdidTests.Build(0xAC10, firstProduct, firstSerial, firstSerialText), firstConnection);
        MonitorIdentity second = MonitorIdentity.For(EdidTests.Build(0xAC10, secondProduct, secondSerial, secondSerialText), secondConnection);

        Assert.Equal(expectedSame, first == second);
    }

    [Theory]
    [Trait("Requirement", "MON-7")]
    [InlineData(true)]
    [InlineData(false)]
    internal void For_NoSerialNumberOrNoEdid_IsIdentifiedByItsConnection(bool hasEdid)
    {
        byte[]? edid = hasEdid ? EdidTests.Build(0xAC10, 0xA0DB, 0, null) : null;

        Assert.NotEqual(MonitorIdentity.For(edid, FirstPort), MonitorIdentity.For(edid, SecondPort));
        Assert.Equal(MonitorIdentity.For(edid, FirstPort), MonitorIdentity.For(edid, FirstPort));
    }

    [Fact]
    [Trait("Requirement", "MON-7")]
    internal void For_UnreadableEdid_IsIdentifiedByItsConnection()
    {
        Assert.Equal(MonitorIdentity.For(null, FirstPort), MonitorIdentity.For([1, 2, 3], FirstPort));
    }
}
