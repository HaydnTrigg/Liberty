using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace Liberty.Game.Network;

public class Packet
{
    public Packet()
    {
    }

    protected Packet(PacketType type)
    {
        Type = type;
    }

    public PacketType Type;

    protected bool Reading { get; private set; }

    protected virtual void Transfer()
    {
    }

    protected void Transfer(ref bool value)
    {
        if (Reading)
        {
            ReadBool(ref value);
        }
        else
        {
            WriteBool(value);
        }
    }

    protected void Transfer(ref byte value)
    {
        if (Reading)
        {
            ReadByte(ref value);
        }
        else
        {
            WriteByte(value);
        }
    }

    protected void Transfer(ref ushort value)
    {
        if (Reading)
        {
            ReadUInt16(ref value);
        }
        else
        {
            WriteUInt16(value);
        }
    }

    protected void Transfer(ref uint value)
    {
        if (Reading)
        {
            ReadUInt32(ref value);
        }
        else
        {
            WriteUInt32(value);
        }
    }

    protected void Transfer(ref int value) => Transfer(ref Unsafe.As<int, uint>(ref value));

    protected void Transfer(FormattedText text)
    {
        if (Reading)
        {
            ReadFormattedText(text);
        }
        else
        {
            WriteFormattedText(text);
        }
    }

    protected void TransferTerminatedAnsi(ref string text)
    {
        byte[] terminated = text.Length == 0 ? [] : TerminatedAnsi(text);
        uint length = (uint)terminated.Length;
        Transfer(ref length);
        if (!Reading)
        {
            WriteBytes(terminated, length);
            return;
        }
        string? read = null;
        ReadTerminatedAnsi(ref read, length);
        text = read ?? "";
    }

    protected void Transfer(ref float value)
    {
        if (Reading)
        {
            ReadSingle(ref value);
        }
        else
        {
            WriteSingle(value);
        }
    }

    protected void Transfer<T>(ref T id) where T : struct, IGameId<T>
    {
        if (Reading)
        {
            ReadId(ref id);
        }
        else
        {
            WriteId(id);
        }
    }

    protected void TransferEnum<T>(ref T value) where T : unmanaged, Enum
    {
        switch (Unsafe.SizeOf<T>())
        {
            case 1:
                Transfer(ref Unsafe.As<T, byte>(ref value));
                break;
            case 2:
                Transfer(ref Unsafe.As<T, ushort>(ref value));
                break;
            default:
                Transfer(ref Unsafe.As<T, uint>(ref value));
                break;
        }
    }

    protected void Transfer(ref Vector value)
    {
        Transfer(ref value.X);
        Transfer(ref value.Y);
        Transfer(ref value.Z);
    }

    protected void Transfer(ref Quaternion value)
    {
        Transfer(ref value.W);
        Transfer(ref value.X);
        Transfer(ref value.Y);
        Transfer(ref value.Z);
    }

    protected void TransferSmall(ref ArchetypeId id)
    {
        ushort small = Archetype.LargeIdToSmallId(id);
        Transfer(ref small);
        if (Reading)
        {
            id = Archetype.SmallIdToLargeId(small);
        }
    }

    protected void TransferPacked(ref Quaternion value)
    {
        TransferPacked(ref value.X);
        TransferPacked(ref value.Y);
        TransferPacked(ref value.Z);
        TransferPacked(ref value.W);
    }

    private void TransferPacked(ref float value)
    {
        byte packed = (byte)PackUnit(value);
        Transfer(ref packed);
        if (Reading)
        {
            value = UnpackUnit((sbyte)packed);
        }
    }

    protected void SetType(PacketType packetType)
    {
        Type = packetType;
    }

    protected bool WriteByte(byte value)
    {
        if (!Take(1, PacketResult.WriteFailed, out Span<byte> bytes))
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
        if (!Take(sizeof(ushort), PacketResult.WriteFailed, out Span<byte> bytes))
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
        if (!Take(sizeof(uint), PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return true;
    }

    protected bool WriteId<T>(T id) where T : struct, IGameId<T>
    {
        return WriteUInt32(id.Value);
    }

    protected bool WriteInt32(int value)
    {
        return WriteUInt32((uint)value);
    }

    protected bool WriteSingle(float value)
    {
        return WriteUInt32(BitConverter.SingleToUInt32Bits(value));
    }

    protected bool WriteVector(PacketVector value)
    {
        if (!Take(3 * sizeof(float), PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteSingleLittleEndian(bytes, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(4), value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(8), value.Z);
        return true;
    }

    protected bool WriteVector(Vector value)
    {
        return WriteVector(new PacketVector(value.X, value.Y, value.Z));
    }

    protected bool WriteQuaternion(PacketQuaternion value)
    {
        if (!Take(4 * sizeof(float), PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        BinaryPrimitives.WriteSingleLittleEndian(bytes, value.W);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(4), value.X);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(8), value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.Slice(12), value.Z);
        return true;
    }

    protected bool WriteUInt32s(ReadOnlySpan<uint> values, uint count)
    {
        if (!Take((ulong)count * sizeof(uint), PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.Slice(valueIndex * sizeof(uint)), values[valueIndex]);
        }
        return true;
    }

    protected bool WriteChars(ReadOnlySpan<char> text, uint count)
    {
        if (!Take((ulong)count * sizeof(char), PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(characterIndex * sizeof(char)), text[characterIndex]);
        }
        return true;
    }

    protected bool ReadByte(ref byte value)
    {
        if (!Take(1, PacketResult.ReadFailed, out Span<byte> bytes))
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
        if (!Take(sizeof(ushort), PacketResult.ReadFailed, out Span<byte> bytes))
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
        if (!Take(sizeof(uint), PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return true;
    }

    protected bool ReadId<T>(ref T id) where T : struct, IGameId<T>
    {
        uint raw = 0;
        if (!ReadUInt32(ref raw))
        {
            return false;
        }
        id = T.Create(raw);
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

    protected bool ReadEnum<T>(ref T value) where T : unmanaged, Enum
    {
        uint raw = 0;
        if (!ReadUInt32(ref raw))
        {
            return false;
        }
        value = Unsafe.BitCast<uint, T>(raw);
        return true;
    }

    protected bool ReadSingle(ref float value)
    {
        uint raw = 0;
        if (!ReadUInt32(ref raw))
        {
            return false;
        }
        value = BitConverter.UInt32BitsToSingle(raw);
        return true;
    }

    protected bool ReadVector(ref PacketVector value)
    {
        if (!Take(3 * sizeof(float), PacketResult.ReadFailed, out Span<byte> bytes))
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
        value = new Vector(raw.X, raw.Y, raw.Z);
        return true;
    }

    protected bool ReadQuaternion(ref PacketQuaternion value)
    {
        if (!Take(4 * sizeof(float), PacketResult.ReadFailed, out Span<byte> bytes))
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

    protected bool ReadUInt32s(Span<uint> values, uint count)
    {
        if (!Take((ulong)count * sizeof(uint), PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            values[valueIndex] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(valueIndex * sizeof(uint)));
        }
        return true;
    }

    protected bool ReadUInt32Array(ref uint[] array, uint count)
    {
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
        if (!Take((ulong)count * sizeof(char), PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        text = Text.FromUtf16(bytes);
        return true;
    }

    protected const uint MaxTextLength = 0x4000;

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
            !Take(length, PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        text = Encoding.Latin1.GetString(bytes);
        return true;
    }

    private bool ReadTextLength(ref uint length)
    {
        if (!ReadUInt32(ref length))
        {
            return false;
        }
        if (length >= MaxTextLength)
        {
            Cursor.Error = PacketResult.TooLong;
            return false;
        }
        return true;
    }

    public class BufferCursor
    {
        public uint Size = 0;
        public uint MaxSize = 0;
        public Memory<byte> Buffer;
        public int Position = 0;
        public PacketResult Error = PacketResult.Ok;
    }

    protected Packet.BufferCursor Cursor = new();

    public virtual PacketResult Serialize(Memory<byte> buffer, uint maxSize, ref uint written)
    {
        Reading = false;
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }
        Transfer();
        return Cursor.Error != PacketResult.Ok ? PacketResult.WriteFailed : EndWrite(ref written);
    }

    public virtual PacketResult Deserialize(Memory<byte> buffer, uint maxSize, ref uint read)
    {
        Reading = true;
        BeginRead(buffer, maxSize);
        Transfer();
        return Cursor.Error != PacketResult.Ok ? Cursor.Error : EndRead(ref read);
    }

    private bool Claim(ulong count, PacketResult errorCode)
    {
        if (Cursor.Error != PacketResult.Ok)
        {
            return false;
        }
        if ((ulong)Cursor.Size + count > Cursor.MaxSize)
        {
            Cursor.Error = errorCode;
            return false;
        }
        Cursor.Size += (uint)count;
        return true;
    }

    private bool Take(ulong count, PacketResult errorCode, out Span<byte> bytes)
    {
        if (!Claim(count, errorCode))
        {
            bytes = default;
            return false;
        }
        bytes = Cursor.Buffer.Span.Slice(Cursor.Position, (int)count);
        Cursor.Position += (int)count;
        return true;
    }

    internal const int DirectionShift = 16;

    private const uint MessageMask = 0xFFF;

    protected bool BeginWrite(Memory<byte> buffer, uint maxSize)
    {
        Cursor = new Packet.BufferCursor();
        Cursor.Buffer = buffer;
        Cursor.Position = 0;
        Cursor.MaxSize = maxSize;

        ushort message = (ushort)((uint)Type & MessageMask);
        ushort direction = (ushort)(((uint)Type >> DirectionShift) & 0xFF);
        return WriteUInt16((ushort)(message | (direction << 8)));
    }

    protected PacketResult EndWrite(ref uint written)
    {
        written = Cursor.Size;
        return PacketResult.Ok;
    }

    protected bool WriteBytes(ReadOnlySpan<byte> data, uint count)
    {
        if (!Take(count, PacketResult.WriteFailed, out Span<byte> bytes))
        {
            return false;
        }
        data.Slice(0, (int)count).CopyTo(bytes);
        return true;
    }

    protected void WriteSizeAt(int offset)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(Cursor.Buffer.Span.Slice(offset), (uint)(Cursor.Position - offset) - sizeof(uint));
    }

    protected bool WriteString(string text)
    {
        ushort length = (ushort)text.Length;
        return WriteUInt16(length) && WriteChars(text, length);
    }

    protected void BeginRead(Memory<byte> buffer, uint maxSize)
    {
        Cursor = new Packet.BufferCursor();
        Cursor.Buffer = buffer;
        Cursor.Position = 0;
        Cursor.MaxSize = maxSize;
    }

    protected PacketResult EndRead(ref uint read)
    {
        read = Cursor.Size;
        return PacketResult.Ok;
    }

    protected bool ReadBytes(Span<byte> data, uint count)
    {
        if (!Take(count, PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        bytes.CopyTo(data);
        return true;
    }

    protected bool Skip(uint count, PacketResult errorCode)
    {
        return Take(count, errorCode, out _);
    }

    protected bool CanRead(ulong bytes)
    {
        if (Cursor.Error != PacketResult.Ok)
        {
            return false;
        }
        if (Cursor.Size + bytes > Cursor.MaxSize)
        {
            Cursor.Error = PacketResult.ReadFailed;
            return false;
        }
        return true;
    }

    protected bool ReadString(ref string? text)
    {
        text = null;

        ushort length = 0;
        if (!ReadUInt16(ref length))
        {
            return false;
        }

        if (length == 0)
        {
            Cursor.Position -= sizeof(ushort);
            return true;
        }
        string read = "";
        if (!ReadChars(ref read, length))
        {
            return false;
        }
        text = read;
        return true;
    }

    protected bool SkipFormattedText(int depth = 0)
    {
        ushort count = 0;
        if (!Skip(sizeof(uint), PacketResult.ReadFailed) ||
            !ReadUInt16(ref count))
        {
            return false;
        }
        for (int valueIndex = 0; valueIndex < count; valueIndex++)
        {
            ushort type = 0;
            if (!ReadUInt16(ref type) ||
                !Skip(1, PacketResult.ReadFailed))
            {
                return false;
            }
            if (type == '!')
            {
                if (depth == FormattedText.MaxNesting)
                {
                    Cursor.Error = PacketResult.TooLong;
                    return false;
                }
                if (!SkipFormattedText(depth + 1))
                {
                    return false;
                }
            }
            else if (!Skip(type == 'N' ? (uint)FormattedText.NavigationMarker.Size : sizeof(uint), PacketResult.ReadFailed))
            {
                return false;
            }
        }
        return true;
    }

    protected bool WriteFormattedText(FormattedText text)
    {
        int offset = Cursor.Position;
        uint bytes = text.GetFlattenedSize();
        if (!Skip(bytes, PacketResult.WriteFailed))
        {
            return false;
        }
        text.Flatten(Cursor.Buffer.Span.Slice(offset), bytes);
        return true;
    }

    protected bool ReadFormattedText(FormattedText text)
    {
        int offset = Cursor.Position;
        uint start = Cursor.Size;
        if (!SkipFormattedText())
        {
            return false;
        }
        text.Unflatten(Cursor.Buffer.Span.Slice(offset), Cursor.Size - start);
        return true;
    }

    public static string AnsiText(string text)
    {
        return Text.BeforeNul(Encoding.Latin1.GetString(AnsiBytes(text)));
    }

    protected static byte[] TerminatedAnsi(string? text)
    {
        if (text == null)
        {
            return [];
        }
        byte[] bytes = new byte[text.Length + 1];
        AnsiBytes(text).CopyTo(bytes, 0);
        return bytes;
    }

    protected bool ReadTerminatedAnsi(ref string? text, uint length)
    {
        if (length == 0)
        {
            text = null;
            return true;
        }
        if (!Take(length, PacketResult.ReadFailed, out Span<byte> bytes))
        {
            return false;
        }
        int end = MemoryExtensions.IndexOf(bytes, (byte)0);
        text = Encoding.Latin1.GetString(end >= 0 ? bytes.Slice(0, end) : bytes);
        return true;
    }

    protected static byte[] AnsiBytes(string text)
    {
        byte[] bytes = new byte[text.Length];
        for (int characterIndex = 0; characterIndex < text.Length; characterIndex++)
        {
            bytes[characterIndex] = text[characterIndex] <= byte.MaxValue ? (byte)text[characterIndex] : (byte)'?';
        }
        return bytes;
    }

    public static PacketType MakeType(PacketDirection direction, uint message)
    {
        return (PacketType)(((uint)direction << DirectionShift) | message);
    }

    public static long Truncate(double value)
    {
        if (!(value > -9223372036854775808.0 && value < 9223372036854775808.0))
        {
            return long.MinValue;
        }
        return (long)value;
    }

    public static sbyte PackUnit(float value)
    {
        return (sbyte)Truncate(value * 127.0);
    }

    public static float UnpackUnit(sbyte value)
    {
        return (float)(value * (1.0 / 127.0));
    }

    protected bool WriteEquipItem(PacketEquipItem item)
    {
        byte[] hardpoint = TerminatedAnsi(item.Hardpoint);
        return WriteInt32(item.Count) &&
            WriteSingle(item.Status) &&
            WriteId(item.ArchetypeId) &&
            WriteUInt16(item.SubObjectId) &&
            WriteBool(item.Equipped) &&
            WriteBool(item.Temporary) &&
            WriteUInt16((ushort)hardpoint.Length) &&
            WriteBytes(hardpoint, (uint)hardpoint.Length);
    }

    protected bool ReadEquipItem(PacketEquipItem item)
    {
        ushort hardpointLength = 0;
        return ReadInt32(ref item.Count) &&
            ReadSingle(ref item.Status) &&
            ReadId(ref item.ArchetypeId) &&
            ReadUInt16(ref item.SubObjectId) &&
            ReadBool(ref item.Equipped) &&
            ReadBool(ref item.Temporary) &&
            ReadUInt16(ref hardpointLength) &&
            ReadTerminatedAnsi(ref item.Hardpoint, hardpointLength);
    }
}
