using System;
using Liberty.Files.Utf;

namespace Liberty.Engine.Meshes;

public static class MeshFile
{
    public const int MaterialNameLength = 64;

    public static UtfEntry? Directory(UtfEntry directory, string name) =>
        directory.Archive.Find(name, directory) is UtfEntry entry && entry.IsDirectory ? entry : null;

    public static byte[]? Read(UtfEntry directory, string name)
    {
        if (directory.Archive.Find(name, directory) is not UtfEntry file || file.IsDirectory)
        {
            return null;
        }
        byte[] data = GC.AllocateUninitializedArray<byte>((int)file.Size);
        return directory.Archive.Read(file, data, 0) == data.Length ? data : null;
    }
}
