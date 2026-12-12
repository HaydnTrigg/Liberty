using System;

namespace Liberty.Graphics;

internal static class Fnv
{
    public const ulong Start = 0xCBF29CE484222325;

    public static ulong Append(ulong hash, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            hash = (hash ^ value) * 0x100000001B3;
        }
        return hash;
    }
}
