using System;
using System.Buffers.Binary;

namespace Liberty.Game;

public static class Text
{
    public static string FromUtf16(ReadOnlySpan<byte> bytes)
    {
        char[] chars = new char[bytes.Length / sizeof(char)];
        for (int unitIndex = 0; unitIndex < chars.Length; unitIndex++)
        {
            chars[unitIndex] = (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(unitIndex * sizeof(char)));
        }
        return new string(chars);
    }

    public static byte[] ToUtf16(string text)
    {
        byte[] bytes = new byte[text.Length * sizeof(char)];
        for (int unitIndex = 0; unitIndex < text.Length; unitIndex++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(MemoryExtensions.AsSpan(bytes, unitIndex * sizeof(char)), text[unitIndex]);
        }
        return bytes;
    }

    public static string BeforeNul(ReadOnlySpan<char> text)
    {
        int length = MemoryExtensions.IndexOf(text, (char)0);
        return new string(length < 0 ? text : text[..length]);
    }
}
