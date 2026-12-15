using System;

namespace Liberty.Files.FileSystems;

public static class DataFolder
{
    public static FileSystem? Files { get; private set; }

    public static FileSystem RequiredFiles => Files ?? throw new System.InvalidOperationException("The data folder is not open.");

    public static void Open(string path)
    {
        FileSystemFactory.Create(new OpenDescription(path, "DOS"), out FileSystem? fileSystem);
        Files = fileSystem;
    }

    public static void Close()
    {
        Files?.Release();
        Files = null;
    }
}
