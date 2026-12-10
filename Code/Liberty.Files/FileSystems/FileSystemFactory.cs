using Liberty.Files.Utf;

namespace Liberty.Files.FileSystems;

public static class FileSystemFactory
{
    public static GenResult Create(OpenDescription description, out FileSystem? created) =>
        Create(description, null, 0, out created);

    internal static GenResult Create(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        GenResult result = CreateArchive(description, parent, parentHandle, out created);
        return result == GenResult.Ok ? result : DiskFileSystem.Create(description, parent, parentHandle, out created);
    }

    private static GenResult CreateArchive(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        created = null;
        if (description.Implementation == null ? description.CreationDistribution != OpenDescription.OpenExisting :
            description.Implementation != "UTF")
        {
            return GenResult.Generic;
        }
        if (description.DesiredAccess != OpenDescription.GenericRead ||
            (description.ShareMode & ~OpenDescription.FileShareRead) != 0)
        {
            return GenResult.Generic;
        }

        string name = description.FileName ?? "\\";
        if (parent != null)
        {
            created = UtfFileSystem.Open(name, parent, parentHandle);
            return created != null ? GenResult.Ok : GenResult.FileError;
        }

        if (DiskFileSystem.Create(description.WithImplementation("DOS"), null, 0, out FileSystem? file) != GenResult.Ok)
        {
            return GenResult.FileError;
        }
        created = UtfFileSystem.Open(name, file!, 0);
        file!.Release();
        return created != null ? GenResult.Ok : GenResult.FileError;
    }
}
