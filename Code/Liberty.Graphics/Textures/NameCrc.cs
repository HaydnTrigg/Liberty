namespace Liberty.Graphics.Textures;

public static class NameCrc
{
    private const int Polynomial = unchecked((int)0xEDB88320);

    private static readonly uint[] s_table = MakeTable();

    public static uint Compute(string name)
    {
        uint result = uint.MaxValue;
        foreach (char character in name)
        {
            byte value = character <= 0xFF ? (byte)character : (byte)'?';
            if (value is >= (byte)'A' and <= (byte)'Z')
            {
                value += 'a' - 'A';
            }
            result = s_table[(byte)result ^ value] ^ (result >> 8);
        }
        return ~result;
    }

    private static uint[] MakeTable()
    {
        uint[] table = new uint[256];
        for (int index = 0; index < table.Length; index++)
        {
            int value = index;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? (value >> 1) ^ Polynomial : value >> 1;
            }
            table[index] = (uint)value;
        }
        return table;
    }
}
