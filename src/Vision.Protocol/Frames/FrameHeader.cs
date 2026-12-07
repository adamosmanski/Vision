using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Vision.Protocol.Frames;

public readonly record struct FrameHeader(uint FrameNumber, int PayloadLength, int Rotation)
{
    public const uint Magic = 0x4E534956;
    public const int Size = 16;
    public const int MaxPayload = 10 * 1024 * 1024;

    public void WriteTo(Span<byte> buffer)
    {
        if (buffer.Length < Size)
            throw new ArgumentException($"Bufor musi mieć co najmniej {Size} bajtów.", nameof(buffer));

        BinaryPrimitives.WriteUInt32LittleEndian(buffer[0..4], Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[4..8], FrameNumber);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[8..12], PayloadLength);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[12..16], Rotation);
    }

    public static bool TryRead(ReadOnlySpan<byte> buffer, out FrameHeader header)
    {
        header = default;
        if (buffer.Length < Size) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(buffer[0..4]) != Magic) return false;

        var number = BinaryPrimitives.ReadUInt32LittleEndian(buffer[4..8]);
        var length = BinaryPrimitives.ReadInt32LittleEndian(buffer[8..12]);
        var rotation = BinaryPrimitives.ReadInt32LittleEndian(buffer[12..16]);

        if (length is <= 0 or > MaxPayload) return false;
        if (rotation is not (0 or 90 or 180 or 270)) return false;

        header = new FrameHeader(number, length, rotation);
        return true;
    }
}
