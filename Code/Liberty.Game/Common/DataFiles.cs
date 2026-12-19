using System.Collections.Generic;
using System.Text;
using Liberty.Files;
using Liberty.Files.Utf;

namespace Liberty.Game.Common;

public static class DataFiles
{
    public static bool Read(string? name, ref string content)
    {
        byte[]? bytes = DataFolder.ReadAllBytes(name);
        content = bytes != null ? Encoding.Latin1.GetString(bytes) : "";
        return bytes != null;
    }

    public static List<string> ReadTextLines(string content, int size)
    {
        const char CarriageReturn = (char)0x0D;
        const char LineFeed = (char)0x0A;
        const char EndOfText = (char)0x1A;

        StringBuilder text = new StringBuilder(content.Length);
        for (int index = 0; index < content.Length; index++)
        {
            char character = content[index];
            if (character == EndOfText)
            {
                break;
            }
            if (character == CarriageReturn && index + 1 < content.Length && content[index + 1] == LineFeed)
            {
                continue;
            }
            text.Append(character);
        }

        List<string> lines = [];
        string all = text.ToString();
        int start = 0;
        while (start < all.Length)
        {
            int end = all.IndexOf(LineFeed, start);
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

    public static UtfArchive? OpenArchive(string? path)
    {
        UtfArchive? archive = DataFolder.OpenArchive(path);
        if (archive == null && !string.IsNullOrEmpty(path))
        {
            Log.Error($"Could not load file {path}");
        }
        return archive;
    }
}
