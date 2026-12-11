
namespace Liberty.Game.Common;
using static Liberty.Game.Common.GoodDescList_cpp;

public static partial class Globals
{
    public static ushort MakeId(string? name)
    {
        ushort id = 0xFFFF;
        foreach (byte c in global::System.Text.Encoding.Latin1.GetBytes(name!))
        {
            if (c == 0)
            {
                break;
            }
            id = (ushort)(CRC16_TABLE.entry[(id & 0xFF) ^ (c is >= (byte)'A' and <= (byte)'Z' ? c + 32 : c)] ^ (id >> 8));
        }
        return id;
    }
}

public partial class Heap
{
    public void Shrink()
    {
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
