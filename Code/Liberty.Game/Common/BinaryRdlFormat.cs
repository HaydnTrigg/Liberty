namespace Liberty.Game.Common;

internal static class BinaryRdlFormat
{
    internal struct Chunk
    {
        public const int ChunkSize = 8;

        public ChunkType Type;
        public uint Length;

        public static Chunk Read(global::System.ReadOnlySpan<byte> buffer, int offset)
        {
            return new Chunk { Type = (ChunkType)ReadUint(buffer, offset), Length = ReadUint(buffer, offset + 4) };
        }

        public readonly void Write(global::System.Span<byte> buffer)
        {
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer, (uint)Type);
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4), Length);
        }
    }

    internal enum ChunkType : uint
    {
        Attributes = 1,
        Text = 2,
        Skipped = 3,
        Position = 4,
        Paragraph = 5,
        Style = 6,
    }

    internal static uint ReadUint(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(buffer, offset, 4));
    }

    internal static ushort ReadUshort(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(buffer, offset, 2));
    }

    internal static float ReadFloat(global::System.ReadOnlySpan<byte> buffer, int offset)
    {
        return global::System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(ReadBytes(buffer, offset, 4));
    }

    internal static string ReadText(global::System.ReadOnlySpan<byte> buffer, int offset, int units)
    {
        char[] text = new char[units];
        int count = 0;
        while (count < units)
        {
            char unit = (char)global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(offset + count * 2, 2));
            if (unit == '\0')
            {
                break;
            }
            text[count++] = unit;
        }
        return new string(text, 0, count);
    }

    internal static void WriteText(global::System.Span<byte> buffer, global::System.ReadOnlySpan<char> text)
    {
        for (int unitIndex = 0; unitIndex < text.Length; unitIndex++)
        {
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(unitIndex * 2, 2), text[unitIndex]);
        }
    }

    private static global::System.ReadOnlySpan<byte> ReadBytes(global::System.ReadOnlySpan<byte> buffer, int offset, int size)
    {
        if (offset + size <= buffer.Length)
        {
            return buffer.Slice(offset, size);
        }
        byte[] value = new byte[size];
        int available = global::System.Math.Min(size, buffer.Length - offset);
        if (available > 0)
        {
            buffer.Slice(offset, available).CopyTo(value);
        }
        return value;
    }
}
