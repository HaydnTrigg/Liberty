using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene;

public static class SceneFiles
{
    private const uint FileAttributeNormal = 0x00000080;
    private const uint FileFlagSequentialScan = 0x08000000;
    private const uint DefaultFlags = FileAttributeNormal | FileFlagSequentialScan;

    public static OpenDescription Describe(string name, nint findHandle = FileSystem.InvalidHandle, string? implementation = null) =>
        new(name, implementation, OpenDescription.GenericRead, OpenDescription.FileShareRead, OpenDescription.OpenExisting,
            DefaultFlags, findHandle);

    public static string? ReadString(FileSystem files, string key, int maximum)
    {
        nint handle = files.OpenChild(Describe(key));
        string? result = null;
        if (handle != FileSystem.InvalidHandle)
        {
            uint size = files.GetSize(handle, out _);
            int count = (int)Math.Min(size, (uint)maximum - 1);
            byte[] bytes = new byte[count];
            if (files.Read(handle, bytes, out uint read) && read == count)
            {
                result = CString(bytes);
            }
        }
        files.CloseHandle(handle);
        return result;
    }

    public static bool ReadValue<T>(FileSystem files, string key, ref T value) where T : unmanaged
    {
        nint handle = files.OpenChild(Describe(key));
        if (handle != FileSystem.InvalidHandle)
        {
            T read = default;
            Span<byte> bytes = MemoryMarshal.AsBytes(new Span<T>(ref read));
            if (files.Read(handle, bytes, out uint count) && count == bytes.Length)
            {
                files.CloseHandle(handle);
                value = read;
                return true;
            }
        }
        files.CloseHandle(handle);
        return false;
    }

    public static bool ReadArray<T>(FileSystem files, string name, out T[] values) where T : unmanaged
    {
        values = [];
        nint handle = files.OpenChild(Describe(name));
        if (handle == FileSystem.InvalidHandle)
        {
            return false;
        }

        bool result = true;
        uint count = files.GetSize(handle, out _) / (uint)Unsafe.SizeOf<T>();
        if (count != 0)
        {
            values = new T[count];
            Span<byte> bytes = MemoryMarshal.AsBytes(values.AsSpan());
            if (!files.Read(handle, bytes, out uint read) || read != bytes.Length)
            {
                values = [];
                result = false;
            }
        }

        files.CloseHandle(handle);
        return result;
    }

    public static string CString(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
