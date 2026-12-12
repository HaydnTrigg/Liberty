using System;

namespace Liberty.Files.Ini;

internal readonly struct Text(byte[] array, int offset)
{
    public ReadOnlySpan<byte> Span
    {
        get
        {
            ReadOnlySpan<byte> rest = array.AsSpan(Math.Min(offset, array.Length));
            int end = rest.IndexOf((byte)0);
            return end < 0 ? rest : rest[..end];
        }
    }
}
