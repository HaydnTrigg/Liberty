namespace Liberty.Client.Interface;

public class MappedFile : global::System.IDisposable
{
    public MappedFile(global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        this.FileSystem = fileSystem;
        fileSystem?.AddReference();
    }

    protected virtual void Destruct()
    {
        Close();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public global::Liberty.Files.FileSystems.GeneralResult Open(string? name)
    {
        global::Liberty.Files.FileSystems.OpenDescription fileDescription = new(name);
        if ((File = FileSystem!.OpenChild(fileDescription)) == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            return DataNotFound;
        }
        FileSystem.GetSize(File, out _);
        if (File == 0)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.FileError;
        }
        if ((View = FileSystem.MapView(File, 0, 0)) == null)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.Generic;
        }
        return global::Liberty.Files.FileSystems.GeneralResult.Ok;
    }

    public void Close()
    {
        if (File != global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            View = null;
            FileSystem!.CloseHandle(File);
            File = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;
        }
        FileSystem?.Release();
        FileSystem = null;
    }

    public nint File = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;

    public byte[]? View;

    public global::Liberty.Files.FileSystems.FileSystem? FileSystem;

    private const global::Liberty.Files.FileSystems.GeneralResult DataNotFound = (global::Liberty.Files.FileSystems.GeneralResult)(-8);
}
