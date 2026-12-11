global using static Liberty.Game.Network.DAPacket_h;
using System.Buffers.Binary;

namespace Liberty.Game.Network;

public partial class CDAPacket
{
    public CDAPacket()
    {
        type = 0;
    }

    public uint type;

    protected void SetType(uint packetType)
    {
        type = packetType;
    }

    protected bool WriteByte(byte value)
    {
        if (!Take(1, PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        bytes[0] = value;
        return true;
    }

    protected bool WriteSByte(sbyte value)
    {
        return WriteByte((byte)value);
    }

    protected bool WriteBool(bool value)
    {
        return WriteByte(value ? (byte)1 : (byte)0);
    }

    protected bool WriteUInt16(ushort value)
    {
        if (!Take(sizeof(ushort), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        return true;
    }

    protected bool WriteInt16(short value)
    {
        return WriteUInt16((ushort)value);
    }

    protected bool WriteUInt32(uint value)
    {
        if (!Take(sizeof(uint), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return true;
    }

    protected bool WriteInt32(int value)
    {
        return WriteUInt32((uint)value);
    }

    protected bool WriteSingle(float value)
    {
        return WriteUInt32(global::System.BitConverter.SingleToUInt32Bits(value));
    }

    protected bool WriteVector(PacketVector value)
    {
        if (!Take(3 * sizeof(float), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteSingleLittleEndian(bytes, value.x);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(4), value.y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(8), value.z);
        return true;
    }

    protected bool WriteVector(Vector value)
    {
        return WriteVector(new PacketVector(value.X, value.Y, value.Z));
    }

    protected bool WriteQuaternion(PacketQuaternion value)
    {
        if (!Take(4 * sizeof(float), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteSingleLittleEndian(bytes, value.w);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(4), value.x);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(8), value.y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(12), value.z);
        return true;
    }

    protected bool WriteUInt32s(global::System.ReadOnlySpan<uint> values, uint count)
    {
        if (!Take((ulong)count * sizeof(uint), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.Slice(i * sizeof(uint)), values[i]);
        }
        return true;
    }

    protected bool WriteChars(global::System.ReadOnlySpan<char> text, uint count)
    {
        if (!Take((ulong)count * sizeof(char), PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(i * sizeof(char)), text[i]);
        }
        return true;
    }

    protected bool ReadByte(ref byte value)
    {
        if (!Take(1, PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        value = bytes[0];
        return true;
    }

    protected bool ReadByte(ref ushort value)
    {
        byte raw = 0;
        if (!ReadByte(ref raw))
        {
            return false;
        }
        value = raw;
        return true;
    }

    protected bool ReadByte(ref int value)
    {
        byte raw = 0;
        if (!ReadByte(ref raw))
        {
            return false;
        }
        value = raw;
        return true;
    }

    protected bool ReadByte(ref uint value)
    {
        byte raw = 0;
        if (!ReadByte(ref raw))
        {
            return false;
        }
        value = raw;
        return true;
    }

    protected bool ReadSByte(ref sbyte value)
    {
        byte raw = 0;
        if (!ReadByte(ref raw))
        {
            return false;
        }
        value = (sbyte)raw;
        return true;
    }

    protected bool ReadSByte(ref uint value)
    {
        sbyte raw = 0;
        if (!ReadSByte(ref raw))
        {
            return false;
        }
        value = (uint)raw;
        return true;
    }

    protected bool ReadBool(ref bool value)
    {
        byte raw = 0;
        if (!ReadByte(ref raw))
        {
            return false;
        }
        value = raw != 0;
        return true;
    }

    protected bool ReadUInt16(ref ushort value)
    {
        if (!Take(sizeof(ushort), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        value = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        return true;
    }

    protected bool ReadInt16(ref short value)
    {
        ushort raw = 0;
        if (!ReadUInt16(ref raw))
        {
            return false;
        }
        value = (short)raw;
        return true;
    }

    protected bool ReadUInt32(ref uint value)
    {
        if (!Take(sizeof(uint), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return true;
    }

    protected bool ReadInt32(ref int value)
    {
        uint raw = 0;
        if (!ReadUInt32(ref raw))
        {
            return false;
        }
        value = (int)raw;
        return true;
    }

    protected bool ReadSingle(ref float value)
    {
        uint raw = 0;
        if (!ReadUInt32(ref raw))
        {
            return false;
        }
        value = global::System.BitConverter.UInt32BitsToSingle(raw);
        return true;
    }

    protected bool ReadVector(ref PacketVector value)
    {
        if (!Take(3 * sizeof(float), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        value = new PacketVector(
            BinaryPrimitives.ReadSingleLittleEndian(bytes),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(4)),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(8)));
        return true;
    }

    protected bool ReadVector(ref Vector value)
    {
        PacketVector raw = default;
        if (!ReadVector(ref raw))
        {
            return false;
        }
        value = new Vector(raw.x, raw.y, raw.z);
        return true;
    }

    protected bool ReadQuaternion(ref PacketQuaternion value)
    {
        if (!Take(4 * sizeof(float), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        value = new PacketQuaternion(
            BinaryPrimitives.ReadSingleLittleEndian(bytes),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(4)),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(8)),
            BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(12)));
        return true;
    }

    protected bool ReadUInt32s(global::System.Span<uint> values, uint count)
    {
        if (!Take((ulong)count * sizeof(uint), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            values[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(i * sizeof(uint)));
        }
        return true;
    }

    protected bool ReadUInt32Array(ref uint[]? array, uint count)
    {
        array = null;
        if (!CanRead((ulong)count * sizeof(uint)))
        {
            return false;
        }
        uint[] fresh = new uint[count + 1];
        if (!ReadUInt32s(fresh, count))
        {
            return false;
        }
        array = fresh;
        return true;
    }

    protected bool ReadByteArray(ref byte[]? array, uint count)
    {
        array = null;
        if (!CanRead(count))
        {
            return false;
        }
        byte[] fresh = new byte[count + 1];
        if (!ReadBytes(fresh, count))
        {
            return false;
        }
        array = fresh;
        return true;
    }

    protected bool ReadChars(ref string text, uint count)
    {
        if (!Take((ulong)count * sizeof(char), PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        text = global::Liberty.Game.Text.FromUtf16(bytes);
        return true;
    }

    protected const uint MAX_TEXT_LENGTH = 0x4000;

    protected bool WriteWideText(string text)
    {
        return WriteUInt32((uint)text.Length) && WriteChars(text, (uint)text.Length);
    }

    protected bool WriteAnsiText(string text)
    {
        return WriteUInt32((uint)text.Length) && WriteBytes(AnsiBytes(text), (uint)text.Length);
    }

    protected bool ReadWideText(ref string text)
    {
        uint length = 0;
        return ReadTextLength(ref length) && ReadChars(ref text, length);
    }

    protected bool ReadAnsiText(ref string text)
    {
        uint length = 0;
        if (!ReadTextLength(ref length) ||
            !Take(length, PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        text = global::System.Text.Encoding.Latin1.GetString(bytes);
        return true;
    }

    private bool ReadTextLength(ref uint length)
    {
        if (!ReadUInt32(ref length))
        {
            return false;
        }
        if (length >= MAX_TEXT_LENGTH)
        {
            stream.error = PACKET_E_TOO_LONG;
            return false;
        }
        return true;
    }

    public partial class Stream
    {
        public uint size = 0;
        public uint maxSize = 0;
        public global::System.Memory<byte> buffer;
        public int pos = 0;
        public int error = PACKET_OK;
    }

    protected CDAPacket.Stream stream = new();
}

public static partial class Globals
{
    public const uint PACKET_COMMON = 1;
    public const uint PACKET_SERVER = 2;
    public const uint PACKET_CLIENT = 3;

    public static uint MakePacketType(uint direction, uint message)
    {
        return (direction << 16) | message;
    }

    public static long PacketTruncate(double value)
    {
        if (!(value > -9223372036854775808.0 && value < 9223372036854775808.0))
        {
            return long.MinValue;
        }
        return (long)value;
    }

    public static sbyte PackUnit(float value)
    {
        return (sbyte)PacketTruncate(value * 127.0);
    }

    public static float UnpackUnit(sbyte value)
    {
        return (float)(value * (1.0 / 127.0));
    }

    public static CDAPacket CreatePacketOf<T>() where T : CDAPacket, new()
    {
        return new T();
    }
}

public static partial class DAPacket_h
{
    public const int PACKET_OK = 0;
    public const int PACKET_E_INVALID_ARG = 4;
    public const int PACKET_E_WRITE = 22;
    public const int PACKET_E_READ = 23;
    public const int PACKET_E_TOO_LONG = 74;
}
