using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Protocol.Frames;

public static class FrameWriter
{
    public static async Task WriteFrameAsync(
        Stream stream, uint frameNumber, ReadOnlyMemory<byte> jpeg,
        int rotation = 0, CancellationToken ct = default)
    {
        var headerBuffer = new byte[FrameHeader.Size];
        new FrameHeader(frameNumber, jpeg.Length, rotation).WriteTo(headerBuffer);

        await stream.WriteAsync(headerBuffer, ct);
        await stream.WriteAsync(jpeg, ct);
        await stream.FlushAsync(ct);
    }
}