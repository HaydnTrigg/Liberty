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

public static class MeshElements
{
    public const uint Points = 1 << 0;

    public const uint Uv0 = 1 << 1;

    public const uint Uv1 = 1 << 2;

    public const uint Normals = 1 << 3;

    public const uint Color0 = 1 << 4;

    public const uint Color1 = 1 << 5;

    public const uint FaceNormals = 1 << 6;

    public const uint Edges = 1 << 7;

    public const uint EdgeAngles = 1 << 8;
}
