using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Files.Text;

public static class TextLibrary
{
    private static readonly Lock s_sync = new();
    private static readonly List<TextModule> s_modules = [];

    public static void AddModule(string path)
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
        lock (s_sync)
        {
            s_modules.Add(module);
        }
    }

    public static bool TryFindString(uint ids, out string text)
    {
        text = "";
        return Module(ids) is TextModule module && module.FindString((ushort)ids, out text);
    }

    public static bool TryFindInfocard(uint ids, out string text)
    {
        text = "";
        return Module(ids) is TextModule module && module.FindInfocard((ushort)ids, out text);
    }

    private static TextModule? Module(uint ids)
    {
        int index = (int)(ids >> 16);
        lock (s_sync)
        {
            return index < s_modules.Count ? s_modules[index] : null;
        }
    }
}
