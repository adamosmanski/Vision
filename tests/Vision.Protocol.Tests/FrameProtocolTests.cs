using System;
using System.Collections.Generic;
using System.Text;

using Vision.Protocol.Frames;

namespace Vision.Protocol.Tests;

public class FrameProtocolTests
{
    [Fact]
    public void Header_RoundTrip_PreservesValues()
    {
        var original = new FrameHeader(42, 1234, 90);
        var buffer = new byte[FrameHeader.Size];

        original.WriteTo(buffer);

        Assert.True(FrameHeader.TryRead(buffer, out var read));
        Assert.Equal(original, read);
    }

    [Fact]
    public void Header_WithWrongMagic_IsRejected()
    {
        var buffer = new byte[FrameHeader.Size];
        new FrameHeader(1, 100, 0).WriteTo(buffer);
        buffer[0] ^= 0xFF;

        Assert.False(FrameHeader.TryRead(buffer, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(FrameHeader.MaxPayload + 1)]
    public void Header_WithInvalidLength_IsRejected(int length)
    {
        var buffer = new byte[FrameHeader.Size];
        new FrameHeader(1, length, 0).WriteTo(buffer);

        Assert.False(FrameHeader.TryRead(buffer, out _));
    }

    [Theory]
    [InlineData(45)]
    [InlineData(360)]
    [InlineData(-90)]
    public void Header_WithInvalidRotation_IsRejected(int rotation)
    {
        var buffer = new byte[FrameHeader.Size];
        new FrameHeader(1, 100, rotation).WriteTo(buffer);

        Assert.False(FrameHeader.TryRead(buffer, out _));
    }

    [Fact]
    public async Task WriterAndReader_TransferFrameUnchanged()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        using var stream = new MemoryStream();

        await FrameWriter.WriteFrameAsync(stream, 7, payload, 270);
        stream.Position = 0;
        var frame = await FrameReader.ReadFrameAsync(stream);

        Assert.NotNull(frame);
        Assert.Equal(7u, frame.Value.Header.FrameNumber);
        Assert.Equal(270, frame.Value.Header.Rotation);
        Assert.Equal(payload, frame.Value.Payload);
    }

    [Fact]
    public async Task Reader_OnEmptyStream_ReturnsNull()
    {
        using var stream = new MemoryStream();

        Assert.Null(await FrameReader.ReadFrameAsync(stream));
    }

    [Fact]
    public async Task Reader_OnTruncatedPayload_Throws()
    {
        using var stream = new MemoryStream();
        await FrameWriter.WriteFrameAsync(stream, 1, new byte[100]);
        stream.SetLength(stream.Length - 10);
        stream.Position = 0;

        await Assert.ThrowsAsync<EndOfStreamException>(() => FrameReader.ReadFrameAsync(stream));
    }
}