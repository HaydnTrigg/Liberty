using System;

namespace Liberty.Video.Interop;

[Flags]
internal enum ReaderFlags : uint
{
    None = 0,
    Error = 0x1,
    EndOfStream = 0x2,
    CurrentMediaTypeChanged = 0x20,
}
