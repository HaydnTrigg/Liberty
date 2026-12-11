namespace Liberty.Files.FileSystems;

public static class DataFolder
{
    public static FileSystem? Files { get; private set; }

    public static void Open(string path)
    {
        FileSystemFactory.Create(new OpenDescription(path, "DOS"), out FileSystem? file_system);
        Files = file_system;
    }

    public static void Close()
    {
        Files?.Release();
        Files = null;
    }
}
