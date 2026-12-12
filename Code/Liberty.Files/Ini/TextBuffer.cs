using System;

namespace Liberty.Files.Ini;

internal sealed class TextBuffer
{
    private byte[] _bytes;

    public TextBuffer(int capacity)
    {
        _bytes = new byte[capacity];
    }

    public Text Text => new(_bytes, 0);

    public void Set(ReadOnlySpan<byte> text)
    {
        if (text.Length + 1 > _bytes.Length)
        {
            _bytes = new byte[Math.Max(text.Length + 1, _bytes.Length * 2)];
        }
        text.CopyTo(_bytes);
        _bytes[text.Length] = 0;
    }

    public void Clear() => Set([]);
}
