
namespace Liberty.Game.Common;
using static Liberty.Game.Common.GoodDescList_cpp;

public partial class GoodDesc
{
}

public static partial class Globals
{
    public static ushort MakeId(string? name)
    {
        ushort id = 0xFFFF;
        for (int p = 0; CRuntime.CharAt(name, p) != 0; p++)
        {
            id = (ushort)(CRC16_TABLE.entry[(id & 0xFF) ^ (byte)CRuntime.tolower(CRuntime.AnsiByte(CRuntime.CharAt(name, p)))] ^
                (id >> 8));
        }
        return id;
    }
}

public partial class Heap
{
    public object? Malloc()
    {
        object? block = free_list;
        if (block != null)
        {
            StdPair<object?, object?> kept = (StdPair<object?, object?>)block;
            free_list = kept.second;
            free_count--;
            return kept.first;
        }
        return new byte[size];
    }

    public void Free(object? block)
    {
        if (max_free > free_count || max_free < 0)
        {
            global::System.Array.Fill((byte[])block, (byte)0xCD);
            free_count++;
            free_list = new StdPair<object?, object?>(block, free_list);
        }
        else
        {
        }
    }

    public void Shrink()
    {
        object? block = free_list;
        while (block != null)
        {
            object? next = ((StdPair<object?, object?>)block).second;
            block = next;
        }
        free_count = 0;
        free_list = null;
    }
}

internal static partial class GoodDescList_cpp
{
    public partial class Crc16Table
    {
        public ushort[] entry = new ushort[256];
    }

    internal static Crc16Table MakeCrc16Table()
    {
        Crc16Table table = new();
        for (uint index = 0; index < 256; index++)
        {
            uint value = index << 8;
            for (int i = 0; i < 8; i++)
            {
                value = (value & 0x8000) != 0 ? (value << 1) ^ 0x1021 : value << 1;
            }
            table.entry[index] = (ushort)value;
        }
        return table;
    }

    internal static readonly Crc16Table CRC16_TABLE = MakeCrc16Table();
}
