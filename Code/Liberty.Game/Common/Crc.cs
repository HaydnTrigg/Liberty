namespace Liberty.Game.Common;

public class Crc
{
    public Crc()
    {
        for (uint index = 0; index < 256; index++)
        {
            uint value = Reflect(index, 8) << (Width - 8);
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & (1u << (Width - 1))) != 0 ? (value << 1) ^ Polynomial : value << 1;
            }
            _table[index] = Reflect(value, Width) & Mask;
        }
    }

    public uint Compute(string? text)
    {
        uint register = 0;
        foreach (byte textByte in global::System.Text.Encoding.Latin1.GetBytes(text!))
        {
            register = (register >> 8) ^ _table[(register & 0xFF) ^ (uint)(textByte is >= (byte)'A' and <= (byte)'Z' ? textByte + 32 : textByte)];
        }
        return global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(register & Mask);
    }

    private uint[] _table = new uint[256];

    internal const int Width = 30;

    internal const uint Polynomial = 0x8005;

    internal const uint Mask = (1u << Crc.Width) - 1;

    internal static uint Reflect(uint value, int bitCount)
    {
        uint bits = value;
        for (int position = 0; position < bitCount; position++)
        {
            uint bit = 1u << (bitCount - 1 - position);
            if ((bits & 1) != 0)
            {
                value |= bit;
            }
            else
            {
                value &= ~bit;
            }
            bits >>= 1;
        }
        return value;
    }
}
