using System;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[Flags]
public enum ClassContext : uint
{
    InprocServer = 0x1,
    InprocHandler = 0x2,
    LocalServer = 0x4,
    RemoteServer = 0x10,
    All = InprocServer | InprocHandler | LocalServer | RemoteServer,
}

public static unsafe partial class Ole32
{
    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(Guid* classId, void* outer, ClassContext context, Guid* iid, void** result);

    [LibraryImport("ole32.dll")]
    public static partial void CoTaskMemFree(void* memory);
}
