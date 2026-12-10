using ScreenNap.Tray;
using Xunit;

namespace ScreenNap.Tests.Tray;

public sealed class IcoParserTests
{
    // The .ico layout: a header, then one directory entry per image (width at its start,
    // the image's length and offset further in), then the images
    private const int HeaderLength = 6;
    private const int TypeOffset = 2;
    private const int CountOffset = 4;
    private const int EntryLength = 16;
    private const int EntryHeightOffset = 1;
    private const int EntryImageLengthOffset = 8;
    private const int EntryImageOffsetOffset = 12;
    private const int LargestWidth = 256;
    // The length of each test image's data
    private const int ImageLength = 10;

    // The image sizes ScreenNap's icons carry
    private static readonly int[] s_shippedSizes = [16, 24, 32, 48, 64, 72, 96, 128, 256];

    [Theory]
    [Trait("Requirement", "TRAY-7")]
    [InlineData(16, 16)]
    [InlineData(20, 24)]
    [InlineData(24, 24)]
    [InlineData(32, 32)]
    [InlineData(40, 48)]
    [InlineData(256, 256)]
    [InlineData(300, 256)]
    [InlineData(1, 16)]
    internal void TryGetImage_AnySize_TakesThatSizeOrTheNextLarger(int requested, int expectedWidth)
    {
        byte[] ico = Ico(s_shippedSizes);

        Assert.True(IcoParser.TryGetImage(ico, requested, out int offset, out int size));

        Assert.Equal(ImageOffset(s_shippedSizes, expectedWidth), offset);
        Assert.Equal(ImageLength, size);
    }

    [Fact]
    [Trait("Requirement", "TRAY-7")]
    internal void TryGetImage_ImagesInAnyOrder_StillTakesTheBestFit()
    {
        int[] sizes = [256, 32, 24, 16];

        Assert.True(IcoParser.TryGetImage(Ico(sizes), 20, out int offset, out _));

        Assert.Equal(ImageOffset(sizes, 24), offset);
    }

    [Theory]
    [Trait("Requirement", "ERR-2")]
    [InlineData(0)]
    [InlineData(5)]
    internal void TryGetImage_DataTooShort_ReturnsFalse(int length)
    {
        Assert.False(IcoParser.TryGetImage(new byte[length], 16, out _, out _));
    }

    [Fact]
    [Trait("Requirement", "ERR-2")]
    internal void TryGetImage_DirectoryLongerThanTheData_ReturnsFalse()
    {
        byte[] ico = Ico([16, 32]);

        Assert.False(IcoParser.TryGetImage(ico[..(HeaderLength + EntryLength - 2)], 16, out _, out _));
    }

    [Theory]
    [Trait("Requirement", "ERR-2")]
    [InlineData(0, 22)]
    [InlineData(-1, 22)]
    [InlineData(10, -1)]
    [InlineData(10, 1000)]
    internal void TryGetImage_ImageOutsideTheData_SkipsIt(int imageSize, int imageOffset)
    {
        byte[] ico = Ico([16, 32]);
        BitConverter.GetBytes(imageSize).CopyTo(ico, HeaderLength + EntryImageLengthOffset);
        BitConverter.GetBytes(imageOffset).CopyTo(ico, HeaderLength + EntryImageOffsetOffset);

        Assert.True(IcoParser.TryGetImage(ico, 16, out int offset, out _));

        Assert.Equal(ImageOffset([16, 32], 32), offset);
    }

    // An .ico file with one image per size, the images stored after the directory in its order
    private static byte[] Ico(int[] widths)
    {
        int dataStart = HeaderLength + (EntryLength * widths.Length);
        var ico = new byte[dataStart + (ImageLength * widths.Length)];
        BitConverter.GetBytes((ushort)1).CopyTo(ico, TypeOffset);
        BitConverter.GetBytes((ushort)widths.Length).CopyTo(ico, CountOffset);
        for (int i = 0; i < widths.Length; i++)
        {
            int entry = HeaderLength + (EntryLength * i);
            // A width of 256 is stored as 0
            ico[entry] = (byte)(widths[i] == LargestWidth ? 0 : widths[i]);
            ico[entry + EntryHeightOffset] = ico[entry];
            BitConverter.GetBytes(ImageLength).CopyTo(ico, entry + EntryImageLengthOffset);
            BitConverter.GetBytes(dataStart + (ImageLength * i)).CopyTo(ico, entry + EntryImageOffsetOffset);
        }
        return ico;
    }

    private static int ImageOffset(int[] widths, int width)
        => HeaderLength + (EntryLength * widths.Length) + (ImageLength * Array.IndexOf(widths, width));
}
