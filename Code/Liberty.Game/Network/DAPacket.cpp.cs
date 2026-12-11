using System.Buffers.Binary;
using System.Text;

namespace Liberty.Game.Network;

public partial class CDAPacket
{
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

    private bool Claim(ulong count, int code)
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
        stream.size += (uint)count;
        return true;
    }

    private bool Take(ulong count, int code, out global::System.Span<byte> bytes)
    {
        if (!Claim(count, code))
        {
            bytes = default;
            return false;
        }
        bytes = stream.buffer.Span.Slice(stream.pos, (int)count);
        stream.pos += (int)count;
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
        return WriteUInt16((ushort)(message | (direction << 8)));
    }

    protected int EndWrite(ref uint written)
    {
        written = stream.size;
        return PACKET_OK;
    }

    protected bool WriteBytes(global::System.ReadOnlySpan<byte> data, uint count)
    {
        if (!Take(count, PACKET_E_WRITE, out global::System.Span<byte> bytes))
        {
            return false;
        }
        data.Slice(0, (int)count).CopyTo(bytes);
        return true;
    }

    protected void WriteSizeAt(int at)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(stream.buffer.Span.Slice(at), (uint)(stream.pos - at) - sizeof(uint));
    }

    protected bool WriteString(string text)
    {
        ushort length = (ushort)text.Length;
        return WriteUInt16(length) && WriteChars(text, length);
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
        return PACKET_OK;
    }

    protected bool ReadBytes(global::System.Span<byte> data, uint count)
    {
        if (!Take(count, PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        bytes.CopyTo(data);
        return true;
    }

    protected bool Skip(uint count, int code)
    {
        return Take(count, code, out _);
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
            stream.pos -= sizeof(ushort);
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

    protected bool SkipText(int depth = 0)
    {
        ushort count = 0;
        if (!Skip(sizeof(uint), PACKET_E_READ) ||
            !ReadUInt16(ref count))
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            ushort type = 0;
            if (!ReadUInt16(ref type) ||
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
        if (!Take(length, PACKET_E_READ, out global::System.Span<byte> bytes))
        {
            return false;
        }
        int end = global::System.MemoryExtensions.IndexOf(bytes, (byte)0);
        text = Encoding.Latin1.GetString(end >= 0 ? bytes.Slice(0, end) : bytes);
        return true;
    }

    protected static byte[] AnsiBytes(string text)
    {
        byte[] bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            bytes[i] = text[i] <= 0xFF ? (byte)text[i] : (byte)'?';
        }
        return bytes;
    }
}
