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

    public static FxFileReader? Open(UtfArchive archive, UtfEntry directory, string section)
    {
        if (archive.Find(section, directory) is not { IsDirectory: true } folder)
        {
            return null;
        }
        if (archive.Find(section, folder) is not { IsDirectory: false } file)
        {
            Log.Error("Couldn't create write chunk\n");
            return new FxFileReader([]);
        }
        byte[] bytes = new byte[file.Size];
        int read = archive.Read(file, bytes, 0);
        return new FxFileReader(read == bytes.Length ? bytes : bytes.AsSpan(0, Math.Max(read, 0)).ToArray());
    }

    public bool Read(Span<byte> buffer)
    {
        int count = Math.Min(buffer.Length, data.Length - _position);
        data.AsSpan(_position, count).CopyTo(buffer);
        _position += count;
        return count == buffer.Length;
    }

    public bool ReadByte(out byte value)
    {
        Span<byte> bytes = new byte[1];
        bool succeeded = Read(bytes);
        value = bytes[0];
        return succeeded;
    }

    public bool ReadUInt16(out ushort value)
    {
        Span<byte> bytes = new byte[2];
        bool succeeded = Read(bytes);
        value = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        return succeeded;
    }

    public bool ReadUInt32(out uint value)
    {
        Span<byte> bytes = new byte[4];
        bool succeeded = Read(bytes);
        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return succeeded;
    }

    public bool ReadInt32(out int value)
    {
        bool succeeded = ReadUInt32(out uint bits);
        value = (int)bits;
        return succeeded;
    }

    public bool ReadSingle(out float value)
    {
        bool succeeded = ReadUInt32(out uint bits);
        value = BitConverter.UInt32BitsToSingle(bits);
        return succeeded;
    }

    public bool ReadString(out string text)
    {
        text = "";
        if (!ReadUInt16(out ushort length))
        {
            return false;
        }
        if (length == 0)
        {
            return true;
        }
        if (length > StringCapacity)
        {
            return false;
        }
        byte[] bytes = new byte[length];
        bool result = Read(bytes);
        int end = Array.IndexOf(bytes, (byte)0);
        text = Encoding.Latin1.GetString(bytes, 0, end < 0 ? bytes.Length : end);
        if ((length & 1) != 0)
        {
            return ReadByte(out _);
        }
        return result;
    }
}
