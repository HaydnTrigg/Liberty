using System;
using Liberty.Files.Utf;

namespace Liberty.Files.FileSystems;

public static class FileSystemFactory
{
    public static GeneralResult Create(OpenDescription description, out FileSystem? created) =>
        Create(description, null, 0, out created);

    internal static GeneralResult Create(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        GeneralResult result = CreateArchive(description, parent, parentHandle, out created);
        return result == GeneralResult.Ok ? result : DiskFileSystem.Create(description, parent, parentHandle, out created);
    }

    private static GeneralResult CreateArchive(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        created = null;
        if (description.Implementation == null ? description.CreationDistribution != OpenDescription.OpenExisting :
            description.Implementation != "UTF")
        {
            return GeneralResult.Generic;
        }
        if (description.DesiredAccess != OpenDescription.GenericRead ||
            (description.ShareMode & ~OpenDescription.FileShareRead) != 0)
        {
            return GeneralResult.Generic;
        }

        string name = description.FileName ?? "\\";
        if (parent != null)
        {
            created = UtfFileSystem.Open(name, parent, parentHandle);
            return created != null ? GeneralResult.Ok : GeneralResult.FileError;
        }

        if (DiskFileSystem.Create(description.WithImplementation("DOS"), null, 0, out FileSystem? file) != GeneralResult.Ok || file == null)
        {
            return GeneralResult.FileError;
        }
        created = UtfFileSystem.Open(name, file, 0);
        file.Release();
        return created != null ? GeneralResult.Ok : GeneralResult.FileError;
    }
}
