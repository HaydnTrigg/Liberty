using System;
using System.Threading;
using Liberty.Files.FileSystems;

namespace Liberty.Files.Utf;

internal sealed class FileSystemSource(FileSystem parent, nint handle) : IFileSource
{
    public Lock Sync { get; } = new();

    public FileSystem Parent { get; } = parent;

    public nint Handle { get; } = handle;

    public int ReadAt(long offset, Span<byte> buffer)
    {
        lock (Sync)
        {
            if (Parent.SetPosition(Handle, (int)offset, (int)(offset >> 32), MoveMethod.Begin, out _) == FileSystem.InvalidValue)
            {
                return -1;
            }
            return Parent.Read(Handle, buffer, out uint read) ? (int)read : -1;
        }
    }
}
