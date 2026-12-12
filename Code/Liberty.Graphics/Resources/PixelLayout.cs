namespace Liberty.Graphics.Resources;

internal readonly record struct PixelLayout(int Bits, uint RedMask, uint GreenMask, uint BlueMask, uint AlphaMask, bool Indexed = false)
{
    public int Bytes => (Bits + 7) / 8;

    public uint Pack(byte red, byte green, byte blue, byte alpha)
    {
        if (Indexed)
        {
            return 0xFFFFFFFF;
        }
        return PackChannel(red, RedMask) | PackChannel(green, GreenMask) | PackChannel(blue, BlueMask) | PackChannel(alpha, AlphaMask);
    }

    private static uint PackChannel(byte value, uint mask)
    {
        if (mask == 0)
        {
            return 0;
        }
        int low = System.Numerics.BitOperations.TrailingZeroCount(mask);
        int width = System.Numerics.BitOperations.PopCount(mask);
        return width >= 8 ? (uint)value << (low + width - 8) & mask : ((uint)value >> (8 - width)) << low;
    }
}
