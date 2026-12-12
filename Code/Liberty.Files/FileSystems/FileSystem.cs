using System;
using System.Threading;

namespace Liberty.Files.FileSystems;

public abstract class FileSystem
{
    public const nint InvalidHandle = -1;

    public const uint InvalidValue = 0xFFFFFFFF;

    internal const int MaxPath = 260;

    private int _references = 1;

    public void AddReference() => Interlocked.Increment(ref _references);

    public void Release()
    {
        if (Interlocked.Decrement(ref _references) == 0)
        {
            Close();
        }
    }

    public abstract GeneralResult CreateInstance(OpenDescription description, out FileSystem? created);

    public abstract nint OpenChild(OpenDescription description);

    public abstract bool CloseHandle(nint handle);

    public abstract bool Read(nint handle, Span<byte> buffer, out uint read);

    public virtual bool Write(nint handle, ReadOnlySpan<byte> buffer, out uint written)
    {
        written = 0;
        return false;
    }

    public abstract uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh);

    public abstract uint GetSize(nint handle, out uint sizeHigh);

    public abstract nint FindFirst(string pattern, out FindData match);

    public abstract bool FindNext(nint find, out FindData match);

    public abstract void FindClose(nint find);

    public abstract uint GetAttributes(string name);

    public abstract bool SetCurrentDirectory(string path);

    public abstract string GetFileName();

    public abstract byte[]? MapView(nint handle, uint offset, uint count);

    protected virtual void Close()
    {
    }

    protected static byte[]? MapCopy(uint count, ReadInto read)
    {
        if (count == 0)
        {
            return null;
        }
        byte[] view = GC.AllocateUninitializedArray<byte>(checked((int)count));
        return read(view) ? view : null;
    }

    protected delegate bool ReadInto(Span<byte> buffer);
}
