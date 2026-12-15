namespace Liberty.Client.Interface;

public class MappedFile : global::System.IDisposable
{
    public MappedFile(global::Liberty.Files.FileSystems.FileSystem fileSystem)
    {
        this.FileSystem = fileSystem;
        fileSystem.AddReference();
    }

    private global::Liberty.Files.FileSystems.FileSystem RequiredFileSystem =>
        FileSystem ?? throw new global::System.InvalidOperationException("The mapped file has been closed.");

    protected virtual void Destruct()
    {
        Close();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public global::Liberty.Files.FileSystems.GeneralResult Open(string? name)
    {
        global::Liberty.Files.FileSystems.OpenDescription fileDescription = new(name);
        if ((File = RequiredFileSystem.OpenChild(fileDescription)) == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            return DataNotFound;
        }
        RequiredFileSystem.GetSize(File, out _);
        if (File == 0)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.FileError;
        }
        if ((View = RequiredFileSystem.MapView(File, 0, 0)) == null)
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
            RequiredFileSystem.CloseHandle(File);
            File = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;
        }
        FileSystem?.Release();
        FileSystem = null;
    }

    public nint File = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;

    public byte[]? View;

    public byte[] RequiredView => View ?? throw new global::System.InvalidOperationException("No file is mapped.");

    public global::Liberty.Files.FileSystems.FileSystem? FileSystem;

    private const global::Liberty.Files.FileSystems.GeneralResult DataNotFound = (global::Liberty.Files.FileSystems.GeneralResult)(-8);
}
