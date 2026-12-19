using System;
using System.IO;

namespace Liberty.Network;

internal static class Wire
{
    public static byte[] Write(Action<BinaryWriter> write)
    {
        MemoryStream stream = new();
        using (BinaryWriter writer = new(stream))
        {
            write(writer);
        }
        return stream.ToArray();
    }

    public static T Read<T>(ReadOnlySpan<byte> data, T none, Func<BinaryReader, T> read)
    {
        using BinaryReader reader = new(new MemoryStream(data.ToArray()));
        try
        {
            return read(reader);
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException or FormatException)
        {
            return none;
        }
    }

    public static void WriteGuid(this BinaryWriter writer, Guid value)
    {
        Span<byte> bytes = stackalloc byte[Protocol.ApplicationSize];
        value.TryWriteBytes(bytes);
        writer.Write(bytes);
    }

    public static Guid ReadGuid(this BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[Protocol.ApplicationSize];
        reader.BaseStream.ReadExactly(bytes);
        return new Guid(bytes);
    }

    public static byte[] ReadRest(this BinaryReader reader) => reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position));
}
