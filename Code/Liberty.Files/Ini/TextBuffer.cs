using System;

namespace Liberty.Files.Ini;

internal sealed class TextBuffer
{
    private byte[] bytes;

    public TextBuffer(int capacity)
    {
        bytes = new byte[capacity];
    }

    public ReadOnlySpan<byte> Bytes => bytes.AsSpan(0, Length);

    public CText Text => new(bytes, 0);

    public int Length { get; private set; }

    public void Set(ReadOnlySpan<byte> text)
    {
        if (text.Length + 1 > bytes.Length)
        {
            bytes = new byte[Math.Max(text.Length + 1, bytes.Length * 2)];
        }
        text.CopyTo(bytes);
        bytes[text.Length] = 0;
        Length = text.Length;
    }

    public void Clear() => Set([]);
}

internal readonly struct CText(byte[] array, int offset)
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
