using System;

namespace Liberty.Graphics.Interop;

[Flags]
public enum CpuAccessFlags : uint
{
    None = 0,
    Write = 0x10000,
    Read = 0x20000,
}
