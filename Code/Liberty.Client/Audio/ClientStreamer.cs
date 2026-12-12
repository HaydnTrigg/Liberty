namespace Liberty.Client.Audio;

public static class ClientStreamer
{
    internal static bool Started { get; set; }

    private const uint NormalSequentialScan = 0x00000080 | 0x08000000;

    private const uint PlayFlag = 1;

    private const uint LoopingFlag = 2;

    private static byte[] ReadFile(string filename, global::Liberty.Files.FileSystems.FileSystem? parent)
    {
        byte[] contents = global::System.Array.Empty<byte>();
        global::Liberty.Files.FileSystems.OpenDescription descriptor = new(filename, null,
            global::Liberty.Files.FileSystems.OpenDescription.GenericRead, global::Liberty.Files.FileSystems.OpenDescription.FileShareRead,
            global::Liberty.Files.FileSystems.OpenDescription.OpenExisting, NormalSequentialScan);
        global::Liberty.Files.FileSystems.FileSystem? file = parent;
        nint handle = 0;
        if (parent != null)
        {
            handle = parent.OpenChild(descriptor);
            if (handle == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
            {
                return contents;
            }
        }
        else if (global::Liberty.Files.FileSystems.FileSystemFactory.Create(descriptor, out file) != global::Liberty.Files.FileSystems.GeneralResult.Ok || file == null)
        {
            return contents;
        }

        uint size = file.GetSize(handle, out _);
        if (size != 0 && size != global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            contents = new byte[size];
            if (!file.Read(handle, contents, out uint read) || read != size)
            {
                contents = global::System.Array.Empty<byte>();
            }
        }

        if (parent != null)
        {
            parent.CloseHandle(handle);
        }
        else
        {
            file.Release();
        }
        return contents;
    }

    public static int Open(string filename, global::Liberty.Files.FileSystems.FileSystem? parent, uint flags = PlayFlag)
    {
        if (!ClientStreamer.Started || filename == null)
        {
            return 0;
        }
        if (parent != null)
        {
            uint attributes = parent.GetAttributes(filename);
            if (attributes == global::Liberty.Files.FileSystems.FileSystem.InvalidValue || (attributes & global::Liberty.Files.FileSystems.FileAttribute.Directory) != 0)
            {
                return -1;
            }
        }
        byte[] contents = ReadFile(filename, parent);
        if (contents.Length == 0)
        {
            return 0;
        }
        return global::Liberty.Audio.Streamer.Open(contents, (flags & PlayFlag) != 0, (flags & LoopingFlag) != 0, filename);
    }
}
