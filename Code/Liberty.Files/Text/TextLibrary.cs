using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Files.Text;

public static class TextLibrary
{
    private static readonly Lock Sync = new();
    private static readonly List<TextModule> Modules = [];

    public static uint AddModule(string path)
    {
        TextModule module;
        try
        {
            module = TextModule.Read(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
        {
            Log.Error($"Text: {path} could not be read: {exception.Message}");
            module = TextModule.Empty;
        }
        lock (Sync)
        {
            Modules.Add(module);
            return (uint)(Modules.Count - 1) << 16;
        }
    }

    public static bool FindString(uint ids, out string text, out uint length)
    {
        text = "";
        bool found = Module(ids) is TextModule module && module.FindString((ushort)ids, out text);
        length = (uint)text.Length;
        return found;
    }

    public static bool FindInfocard(uint ids, out string text, out uint length)
    {
        text = "";
        bool found = Module(ids) is TextModule module && module.FindInfocard((ushort)ids, out text);
        length = (uint)text.Length;
        return found;
    }

    public static string? GetString(uint ids) => Module(ids)?.GetString((ushort)ids);

    public static string? GetInfocard(uint ids) => Module(ids)?.GetInfocard((ushort)ids);

    private static TextModule? Module(uint ids)
    {
        int index = (int)(ids >> 16);
        lock (Sync)
        {
            return index < Modules.Count ? Modules[index] : null;
        }
    }
}
