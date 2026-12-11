
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Client;

public partial class WatchedObject : Watcher<Simple>
{
    public WatchedObject(Simple? @object = null) : base(@object)
    {
    }

    public bool Equal(WatchedObject other)
    {
        return get() == other.get();
    }

}

public static partial class Globals
{
    public static List<WatchedObject> watchedObjects = [];

    public static bool interfaceMoving = false;
    public static bool keepStoryObjectives = false;
    public const int neuroNetBufferSize = 4096;
    public static ushort[] neuroNetBuffer = new ushort[4096];
    public static ushort[] neuroNetText = new ushort[4096];

    public static string? NeuroNet_Buffer()
    {
        return NeuroNet_Read(neuroNetBuffer, 0);
    }

    public static string? NeuroNet_Text()
    {
        return NeuroNet_Read(neuroNetText, 0);
    }

    public static string NeuroNet_Read(ushort[] buffer, int offset)
    {
        ReadOnlySpan<char> text = MemoryMarshal.Cast<ushort, char>(buffer.AsSpan(offset));
        int end = text.IndexOf('\0');
        return new string(end < 0 ? text : text[..end]);
    }

    public static void NeuroNet_Write(ushort[] buffer, int offset, int size, string? text)
    {
        text ??= "";
        int length = Math.Min(text.Length, Math.Max(size - 1, 0));
        for (int i = 0; i < length; i++)
        {
            buffer[offset + i] = text[i];
        }
        buffer[offset + length] = 0;
    }
}
