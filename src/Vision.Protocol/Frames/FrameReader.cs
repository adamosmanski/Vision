using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Protocol.Frames;

public static class FrameReader
{
    public static async Task<(FrameHeader Header, byte[] Payload)?> ReadFrameAsync(
        Stream stream, CancellationToken ct = default)
    {
        var headerBuffer = new byte[FrameHeader.Size];

        try
        {
            await stream.ReadExactlyAsync(headerBuffer, ct);
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        if (!FrameHeader.TryRead(headerBuffer, out var header))
            throw new InvalidDataException("Nieprawidłowy nagłówek klatki.");

        var payload = new byte[header.PayloadLength];
        await stream.ReadExactlyAsync(payload, ct);

        return (header, payload);
    }
}