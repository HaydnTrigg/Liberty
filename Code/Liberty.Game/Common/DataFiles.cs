using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class DataFiles
{
    public static bool Read(string? name, ref string content)
    {
        global::Liberty.Files.FileSystems.FileSystem? data = global::Liberty.Files.FileSystems.DataFolder.Files;
        content = "";
        if (data == null)
        {
            return false;
        }
        var description = new global::Liberty.Files.FileSystems.OpenDescription(name);
        nint file = data.OpenChild(description);
        if (file == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            return false;
        }
        uint size = data.GetSize(file, out _);
        uint read = 0;
        bool result = size != global::Liberty.Files.FileSystems.FileSystem.InvalidValue;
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
        const char CarriageReturn = (char)0x0D;
        const char LineFeed = (char)0x0A;
        const char EndOfText = (char)0x1A;

        global::System.Text.StringBuilder text = new global::System.Text.StringBuilder(content.Length);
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

    public static void CreateFileSystem(string? path, ref global::Liberty.Files.FileSystems.FileSystem? fileSystem, string? implementation)
    {
        fileSystem = null;
        if (!string.IsNullOrEmpty(path))
        {
            var description = new global::Liberty.Files.FileSystems.OpenDescription(path, implementation);
            global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(description, out fileSystem);
            if (fileSystem == null)
            {
                GameLog.Error($"Could not load file {path}");
            }
        }
    }

    public static void ReleaseFileSystem(ref global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        if (fileSystem != null)
        {
            fileSystem.Release();
            fileSystem = null;
        }
    }
}
