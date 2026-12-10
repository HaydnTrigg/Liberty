using static Liberty.Game.Network.DAPacket_cpp;

namespace Liberty.Game.Network;

public partial class CDARefCount
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint AddRef()
    {
        return refCount++;
    }

    public uint Release()
    {
        if (refCount > 0)
        {
            refCount--;
            if (refCount == 0)
            {
                Delete();
                return 0;
            }
        }
        return refCount;
    }
}

public partial class CDAPacket
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public virtual int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public virtual int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        return EndRead(ref read);
    }

    private static StdMap<uint, PacketStats> GetPacketStats_packetStats = new(() => new PacketStats());

    public static PacketStats GetPacketStats(uint type)
    {
        return GetPacketStats_packetStats[type];
    }

    private bool Claim(uint count, int code)
    {
        if (stream.error != PACKET_OK)
        {
            return false;
        }
        if ((ulong)stream.size + count > stream.maxSize)
        {
            stream.error = code;
            return false;
        }
        stream.size += count;
        return true;
    }

    protected bool BeginWrite(global::System.Memory<byte> buffer, uint maxSize)
    {
        stream = new CDAPacket.Stream();
        stream.buffer = buffer;
        stream.pos = 0;
        stream.maxSize = maxSize;

        ushort message = (ushort)(type & 0xFFF);
        ushort direction = (ushort)((type >> 16) & 0xFF);
        return Write<ushort>((ushort)(message | (direction << 8)));
    }

    protected int EndWrite(ref uint written)
    {
        written = stream.size;

        PacketStats stats = GetPacketStats(type);
        stats.outCount++;
        stats.outTotalBytes += stream.size;
        if (stream.size > stats.outMaxSize)
        {
            stats.outMaxSize = stream.size;
        }
        stats.outAvgSize = stats.outTotalBytes / stats.outCount;
        return PACKET_OK;
    }

    protected bool WriteBytes(global::System.ReadOnlySpan<byte> data, uint count)
    {
        if (!Claim(count, PACKET_E_WRITE))
        {
            return false;
        }
        if (count != 0)
        {
            data.Slice(0, (int)count).CopyTo(stream.buffer.Span.Slice(stream.pos));
            stream.pos += (int)count;
        }
        return true;
    }

    protected bool WriteBytes<T>(global::System.ReadOnlySpan<T> data, uint count) where T : unmanaged
    {
        return WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(data), count);
    }

    protected bool WriteString(ushort[]? @string)
    {
        ushort length = (ushort)TextLength<ushort>(@string);
        return Write<ushort>(length) && WriteBytes<ushort>(@string, WideBytes(length));
    }

    protected void BeginRead(global::System.Memory<byte> buffer, uint maxSize)
    {
        stream = new CDAPacket.Stream();
        stream.buffer = buffer;
        stream.pos = 0;
        stream.maxSize = maxSize;
    }

    protected int EndRead(ref uint read)
    {
        read = stream.size;

        PacketStats stats = GetPacketStats(type);
        stats.inCount++;
        stats.inTotalBytes += stream.size + PACKET_HEADER_SIZE;
        if (stream.size > stats.inMaxSize + PACKET_HEADER_SIZE)
        {
            stats.inMaxSize = stream.size + PACKET_HEADER_SIZE;
        }
        stats.inAvgSize = stats.inTotalBytes / stats.inCount;
        return PACKET_OK;
    }

    protected bool ReadBytes(global::System.Span<byte> data, uint count)
    {
        if (!Claim(count, PACKET_E_READ))
        {
            return false;
        }
        if (count != 0)
        {
            stream.buffer.Span.Slice(stream.pos, (int)count).CopyTo(data);
            stream.pos += (int)count;
        }
        return true;
    }

    protected bool ReadBytes<T>(global::System.Span<T> data, uint count) where T : unmanaged
    {
        return ReadBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(data), count);
    }

    protected bool Skip(uint count, int code)
    {
        if (!Claim(count, code))
        {
            return false;
        }
        stream.pos += (int)count;
        return true;
    }

    protected bool CanRead(ulong bytes)
    {
        if (stream.error != PACKET_OK)
        {
            return false;
        }
        if (stream.size + bytes > stream.maxSize)
        {
            stream.error = PACKET_E_READ;
            return false;
        }
        return true;
    }

    protected bool ReadString(ref ushort[]? @string)
    {
        @string = null;

        ushort length = 0;
        if (!Read<ushort>(ref length))
        {
            return false;
        }

        if (length == 0)
        {
            stream.pos -= sizeof(ushort);
            return true;
        }
        return ReadArray(ref @string, length);
    }

    protected bool SkipText(int depth = 0)
    {
        ushort count = 0;
        if (!Skip(sizeof(uint), PACKET_E_READ) ||
            !Read<ushort>(ref count))
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            ushort type = 0;
            if (!Read<ushort>(ref type) ||
                !Skip(1, PACKET_E_READ))
            {
                return false;
            }
            if (type == '!')
            {
                if (depth == FmtStr.MAX_NESTING)
                {
                    stream.error = PACKET_E_TOO_LONG;
                    return false;
                }
                if (!SkipText(depth + 1))
                {
                    return false;
                }
            }
            else if (!Skip(type == 'N' ? (uint)FmtStr.NavMarker.Size : sizeof(uint), PACKET_E_READ))
            {
                return false;
            }
        }
        return true;
    }

    protected bool WriteFmtStr(FmtStr text)
    {
        int at = stream.pos;
        uint bytes = text.get_flattened_size();
        if (!Skip(bytes, PACKET_E_WRITE))
        {
            return false;
        }
        text.flatten(stream.buffer.Span.Slice(at), bytes);
        return true;
    }

    protected bool ReadFmtStr(FmtStr text)
    {
        int at = stream.pos;
        uint start = stream.size;
        if (!SkipText())
        {
            return false;
        }
        text.unflatten(stream.buffer.Span.Slice(at), stream.size - start);
        return true;
    }

    protected static int TextLength<T>(global::System.ReadOnlySpan<T> text) where T : unmanaged, global::System.IEquatable<T>
    {
        int length = global::System.MemoryExtensions.IndexOf(text, default(T));
        return length >= 0 ? length : text.Length;
    }

    protected static void CopyAnsi(string text, global::System.Span<byte> destination)
    {
        byte[] bytes = CRuntime.Ansi(text);
        int count = global::System.Math.Min(bytes.Length, destination.Length);
        new global::System.ReadOnlySpan<byte>(bytes, 0, count).CopyTo(destination);
    }

    protected static global::System.ReadOnlySpan<byte> TextBytes<T>(string text) where T : unmanaged
    {
        if (typeof(T) == typeof(char))
        {
            return global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)text);
        }
        byte[] bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            bytes[i] = CRuntime.AnsiByte(text[i]);
        }
        return bytes;
    }

    protected static string TextOf<T>(global::System.ReadOnlySpan<byte> data) where T : unmanaged
    {
        if (typeof(T) == typeof(char))
        {
            return new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(data));
        }
        char[] characters = new char[data.Length];
        for (int i = 0; i < data.Length; i++)
        {
            characters[i] = CRuntime.FromAnsiByte(data[i]);
        }
        return new string(characters);
    }
}

internal static partial class DAPacket_cpp
{
    internal const uint PACKET_HEADER_SIZE = 2;
}
