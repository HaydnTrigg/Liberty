using System;

namespace Liberty.Files.Utf;

internal interface IFileSource
{
    int ReadAt(long offset, Span<byte> buffer);
}
