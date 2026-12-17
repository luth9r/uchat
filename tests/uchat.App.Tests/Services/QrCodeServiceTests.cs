using System.Buffers.Binary;
using Shouldly;
using uchat.App.Services;

namespace uchat.App.Tests;

public sealed class QrCodeServiceTests
{
    private const int IhdrWidthOffset = 16;
    private const int IhdrHeightOffset = 20;
    private const int IhdrMinimumLength = 24;
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void GeneratePng_ValidPayload_ReturnsValidPngWithSquareDimensions()
    {
        var bytes = QrCodeService.GeneratePng("uchat://invite/chat/ABCD1234EFGH5678");

        bytes.Length.ShouldBeGreaterThan(IhdrMinimumLength, "PNG output should include signature and IHDR chunk.");
        bytes[..PngSignature.Length].ShouldBe(PngSignature, "Output should start with standard 8-byte PNG signature.");
        var (width, height) = ReadIhdrDimensions(bytes);
        width.ShouldBeGreaterThan(0, "QR code image width should be positive.");
        width.ShouldBe(height, "QR code PNG should have square dimensions.");
    }

    [Fact]
    public void GeneratePng_DoubledPixelsPerModule_DoublesPngDimensions()
    {
        const string payload = "uchat://invite/register/SCALE_TEST_1";
        var smallPng = QrCodeService.GeneratePng(payload, pixelsPerModule: 4);
        var largePng = QrCodeService.GeneratePng(payload, pixelsPerModule: 8);

        var (smallWidth, smallHeight) = ReadIhdrDimensions(smallPng);
        var (largeWidth, largeHeight) = ReadIhdrDimensions(largePng);

        largeWidth.ShouldBe(smallWidth * 2, "Doubling pixelsPerModule should double image width.");
        largeHeight.ShouldBe(smallHeight * 2, "Doubling pixelsPerModule should double image height.");
    }

    [Fact]
    public void GeneratePng_NullPayload_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => QrCodeService.GeneratePng(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GeneratePng_WhitespacePayload_ThrowsArgumentException(string payload)
    {
        Should.Throw<ArgumentException>(() => QrCodeService.GeneratePng(payload));
    }

    private static (int Width, int Height) ReadIhdrDimensions(byte[] png)
    {
        var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(IhdrWidthOffset, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(IhdrHeightOffset, 4));
        return (width, height);
    }
}
