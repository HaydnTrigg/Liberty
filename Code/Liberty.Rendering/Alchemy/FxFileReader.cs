using System;
using System.Buffers.Binary;
using System.Text;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxFileReader(byte[] data)
{
    private const int StringCapacity = 256;

    private int _position;

    public static FxFileReader? Open(UtfEntry directory, string section)
    {
        if (directory.Directory(section) is not UtfEntry folder)
        {
            return null;
        }
        if (folder.File(section) is not UtfEntry file)
        {
            Log.Error("Couldn't create write chunk\n");
            return new FxFileReader([]);
        }
        byte[] bytes = new byte[file.Size];
        int read = file.Read(bytes);
        return new FxFileReader(read == bytes.Length ? bytes : bytes.AsSpan(0, Math.Max(read, 0)).ToArray());
    }

    public byte ReadByte() => Take(1)[0];

    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    public int ReadInt32() => (int)ReadUInt32();

    public float ReadSingle() => BitConverter.UInt32BitsToSingle(ReadUInt32());

    public string? ReadString()
    {
        ushort length = ReadUInt16();
        if (length > StringCapacity)
        {
            return null;
        }
        ReadOnlySpan<byte> bytes = Take(length);
        int end = bytes.IndexOf((byte)0);
        string text = Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        if ((length & 1) != 0)
        {
            Take(1);
        }
        return text;
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (data.Length - _position < count)
        {
            _position = data.Length;
            throw new EndOfDataException();
        }
        _position += count;
        return data.AsSpan(_position - count, count);
    }

    internal sealed class EndOfDataException : Exception;
}
