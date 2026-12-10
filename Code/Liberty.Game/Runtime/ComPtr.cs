using System;
using Liberty.Files.FileSystems;

namespace Liberty.Game.Runtime;

public interface IRefCounted
{
    int AddRef();

    int Release();
}

public sealed class ComPtr<T> : IDisposable where T : class
{
    public T? ptr;

    public ComPtr()
    {
    }

    public ComPtr(T? pointer)
    {
        ptr = pointer;
        AddRef(ptr);
    }

    public ComPtr(ComPtr<T> other)
        : this(other.ptr)
    {
    }

    public void free()
    {
        if (ptr != null)
        {
            Release(ptr);
            ptr = null;
        }
    }

    public void Dispose() => free();

    public T? Assign(T? pointer)
    {
        if (!ReferenceEquals(ptr, pointer))
        {
            free();
            ptr = pointer;
            AddRef(ptr);
        }
        return ptr;
    }

    public void CopyFrom(ComPtr<T> other)
    {
        free();
        ptr = other.ptr;
        AddRef(ptr);
    }

    public ref T? Out()
    {
        free();
        return ref ptr;
    }

    public bool IsTrue() => ptr != null;

    private static void AddRef(T? pointer)
    {
        switch (pointer)
        {
            case IRefCounted counted:
                counted.AddRef();
                break;
            case FileSystem files:
                files.AddReference();
                break;
        }
    }

    private static void Release(T pointer)
    {
        switch (pointer)
        {
            case IRefCounted counted:
                counted.Release();
                break;
            case FileSystem files:
                files.Release();
                break;
        }
    }
}
