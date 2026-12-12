using System.Collections.Generic;
using System.Threading;
using Liberty.Files.Utf;

namespace Liberty.Files.FileSystems;

internal static class DiskHandles
{
    private const nint FirstHandle = 0x100;
    private const nint HandleStep = 4;

    private static readonly Lock s_sync = new();
    private static readonly Dictionary<nint, object> s_objects = [];
    private static nint s_next = FirstHandle;

    public static nint Add(object value)
    {
        lock (s_sync)
        {
            while (s_objects.ContainsKey(s_next))
            {
                Advance();
            }
            nint handle = s_next;
            s_objects.Add(handle, value);
            Advance();
            return handle;
        }
    }

    public static object? Get(nint handle)
    {
        lock (s_sync)
        {
            return s_objects.GetValueOrDefault(handle);
        }
    }

    public static object? Remove(nint handle)
    {
        lock (s_sync)
        {
            return s_objects.Remove(handle, out object? value) ? value : null;
        }
    }

    private static void Advance() => s_next = s_next + HandleStep < UtfFileSystem.MappingFlag ? s_next + HandleStep : FirstHandle;
}
