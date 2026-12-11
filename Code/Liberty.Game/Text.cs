namespace Liberty.Game;

public static class Text
{
    public static string FromUtf16(System.ReadOnlySpan<byte> bytes)
    {
        char[] chars = new char[bytes.Length / sizeof(char)];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(i * sizeof(char)));
        }
        return new string(chars);
    }

    public static byte[] ToUtf16(string text)
    {
        byte[] bytes = new byte[text.Length * sizeof(char)];
        for (int i = 0; i < text.Length; i++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(System.MemoryExtensions.AsSpan(bytes, i * sizeof(char)), text[i]);
        }
        return bytes;
    }

    public static string BeforeNul(System.ReadOnlySpan<char> text)
    {
        int length = System.MemoryExtensions.IndexOf(text, (char)0);
        return new string(length < 0 ? text : text[..length]);
    }
}
