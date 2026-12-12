namespace Liberty.Game.Common;

internal static class Crc16
{
    internal class Table
    {
        public ushort[] Entry = new ushort[256];
    }

    internal static Crc16.Table MakeTable()
    {
        Crc16.Table table = new();
        for (uint index = 0; index < 256; index++)
        {
            uint value = index << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 0x8000) != 0 ? (value << 1) ^ 0x1021 : value << 1;
            }
            table.Entry[index] = (ushort)value;
        }
        return table;
    }

    internal static readonly Crc16.Table s_table = Crc16.MakeTable();

    public static ushort MakeId(string? name)
    {
        ushort id = 0xFFFF;
        foreach (byte character in global::System.Text.Encoding.Latin1.GetBytes(name!))
        {
            if (character == 0)
            {
                break;
            }
            id = (ushort)(Crc16.s_table.Entry[(id & 0xFF) ^ (character is >= (byte)'A' and <= (byte)'Z' ? character + 32 : character)] ^ (id >> 8));
        }
        return id;
    }
}
