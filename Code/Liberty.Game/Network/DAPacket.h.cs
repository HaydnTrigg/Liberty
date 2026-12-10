global using static Liberty.Game.Network.DAPacket_h;

namespace Liberty.Game.Network;

public partial class CDARefCount
{
    public CDARefCount()
    {
        refCount = 1;
    }

    public uint refCount;
}

public partial class PacketStats
{
    public uint outCount = 0;
    public uint inCount = 0;
    public uint outAvgSize = 0;
    public uint inAvgSize = 0;
    public uint outMaxSize = 0;
    public uint inMaxSize = 0;
    public uint outTotalBytes = 0;
    public uint inTotalBytes = 0;
    public double execTimeTotal = 0.0;
    public double execTimeAvg = 0.0;
}

public delegate int PACKET_CREATE_PROC(ref CDAPacket? packet);

public partial class CDAPacket : CDARefCount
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

    protected bool Write<T>(T value) where T : unmanaged
    {
        return WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.ReadOnlySpan<T>(in value)),
            (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
    }

    protected bool Read<T>(ref T value) where T : unmanaged
    {
        if (typeof(T) == typeof(bool))
        {
            byte raw = 0;
            if (!ReadBytes(new global::System.Span<byte>(ref raw), 1))
            {
                return false;
            }
            bool truth = raw != 0;
            value = global::System.Runtime.CompilerServices.Unsafe.As<bool, T>(ref truth);
        }
        else
        {
            T raw = default;
            if (!ReadBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<T>(ref raw)),
                (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()))
            {
                return false;
            }
            value = raw;
        }
        return true;
    }

    protected bool Read<T, V>(ref V value)
        where T : unmanaged, global::System.Numerics.INumberBase<T>
        where V : global::System.Numerics.INumberBase<V>
    {
        T raw = default;
        if (!ReadBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<T>(ref raw)),
            (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()))
        {
            return false;
        }
        value = V.CreateTruncating(raw);
        return true;
    }

    protected bool ReadArray<T>(ref T[]? array, uint count) where T : unmanaged
    {
        array = null;
        if (!CanRead((ulong)count * (ulong)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()))
        {
            return false;
        }
        T[] fresh = new T[count + 1];
        if (!ReadBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<T>(fresh)),
            count * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()))
        {
            return false;
        }
        array = fresh;
        return true;
    }

    protected const uint MAX_TEXT_LENGTH = 0x4000;

    protected bool WriteText<T>(string text) where T : unmanaged
    {
        uint length = (uint)text.Length;
        return Write<uint>(length) && WriteBytes(TextBytes<T>(text), length * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
    }

    protected bool ReadText<T>(ref string text) where T : unmanaged
    {
        uint length = 0;
        if (!Read<uint>(ref length))
        {
            return false;
        }
        if (length >= MAX_TEXT_LENGTH)
        {
            stream.error = PACKET_E_TOO_LONG;
            return false;
        }
        if (!CanRead(length * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()))
        {
            return false;
        }
        byte[] data = new byte[length * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()];
        bool result = ReadBytes(data, (uint)data.Length);
        text = TextOf<T>(data);
        return result;
    }

    protected static uint WideBytes(uint length)
    {
        return length * sizeof(ushort);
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

    public static int CreatePacketOf<T>(ref CDAPacket? packet) where T : CDAPacket, new()
    {
        packet = new T();
        return packet != null ? PACKET_OK : PACKET_E_OUT_OF_MEMORY;
    }
}

public static partial class DAPacket_h
{
    public const int PACKET_OK = 0;
    public const int PACKET_E_INVALID_ARG = 4;
    public const int PACKET_E_OUT_OF_MEMORY = 5;
    public const int PACKET_E_WRITE = 22;
    public const int PACKET_E_READ = 23;
    public const int PACKET_E_UNKNOWN_TYPE = 25;
    public const int PACKET_E_ALREADY_REGISTERED = 66;
    public const int PACKET_E_TOO_LONG = 74;
}
