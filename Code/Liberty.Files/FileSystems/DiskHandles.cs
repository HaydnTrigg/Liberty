using System.Collections.Generic;
using System.Threading;

namespace Liberty.Files.FileSystems;

internal static class DiskHandles
{
    private const nint FirstHandle = 0x100;
    private const nint HandleStep = 4;

    private static readonly Lock Sync = new();
    private static readonly Dictionary<nint, object> Objects = [];
    private static nint next = FirstHandle;

    public static nint Add(object value)
    {
        lock (Sync)
        {
            while (Objects.ContainsKey(next))
            {
                Advance();
            }
            nint handle = next;
            Objects.Add(handle, value);
            Advance();
            return handle;
        }
    }

    public static object? Get(nint handle)
    {
        lock (Sync)
        {
            return Objects.GetValueOrDefault(handle);
        }
    }

    public static object? Remove(nint handle)
    {
        lock (Sync)
        {
            return Objects.Remove(handle, out object? value) ? value : null;
        }
    }

    private static void Advance() => next = next + HandleStep < 0x40000000 ? next + HandleStep : FirstHandle;
}
