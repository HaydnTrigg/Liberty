using System;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static unsafe partial class Ole32
{
    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(Guid* classId, void* outer, ClassContext context, Guid* iid, void** result);

    [LibraryImport("ole32.dll")]
    public static partial void CoTaskMemFree(void* memory);
}
