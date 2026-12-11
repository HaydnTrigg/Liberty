using System.Collections.Generic;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static bool ReadDataFile(string? name, ref string content)
    {
        global::Liberty.Files.FileSystems.FileSystem? data = global::Liberty.Files.FileSystems.DataFolder.Files;
        content = "";
        if (data == null)
        {
            return false;
        }
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(name);
        nint file = data.OpenChild(desc);
        if (file == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            return false;
        }
        uint size = data.GetSize(file, out _);
        uint read = 0;
        bool result = size != 0xFFFFFFFF;
        if (result && size > 0)
        {
            byte[] bytes = new byte[size];
            result = data.Read(file, new global::System.Span<byte>(bytes, 0, (int)size), out read) && read == size;
            content = global::System.Text.Encoding.Latin1.GetString(bytes);
        }
        data.CloseHandle(file);
        return result;
    }

    public static List<string> ReadTextLines(string content, int size)
    {
        const char CR = (char)0x0D;
        const char LF = (char)0x0A;
        const char END_OF_TEXT = (char)0x1A;

        global::System.Text.StringBuilder text = new global::System.Text.StringBuilder(content.Length);
        for (int index = 0; index < content.Length; index++)
        {
            char c = content[index];
            if (c == END_OF_TEXT)
            {
                break;
            }
            if (c == CR && index + 1 < content.Length && content[index + 1] == LF)
            {
                continue;
            }
            text.Append(c);
        }

        List<string> lines = [];
        string all = text.ToString();
        int start = 0;
        while (start < all.Length)
        {
            int end = all.IndexOf(LF, start);
            end = end == -1 ? all.Length : end + 1;
            if (end - start > size - 1)
            {
                end = start + size - 1;
            }
            lines.Add(all.Substring(start, end - start));
            start = end;
        }
        return lines;
    }
}
