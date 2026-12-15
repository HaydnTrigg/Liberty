using System;
using System.IO;

namespace Liberty.Game.Common;

public static class GamePaths
{
    public static global::Liberty.Files.FileSystems.FileSystem? CreateDataFileSystem(global::Liberty.Files.FileSystems.OpenDescription description)
    {
        if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(description, out global::Liberty.Files.FileSystems.FileSystem? fileSystem) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
        {
            return null;
        }
        return fileSystem ?? throw new InvalidOperationException("The file system was not made.");
    }

    public static string GetFullFileName(string? fileName)
    {
        return Path.GetFullPath(Path.Join(global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.GetFileName(), fileName));
    }

    public static void GetUserDataPath(ref string path)
    {
        GetUserFolder(global::Liberty.Platform.UserFolder.Data, ref path);
    }

    public static bool GetUserLocalDataPath(ref string path)
    {
        return GetUserFolder(global::Liberty.Platform.UserFolder.LocalData, ref path);
    }

    public static bool GetScreenShotPath(ref string path)
    {
        return GetUserFolder(global::Liberty.Platform.UserFolder.ScreenShots, ref path);
    }

    public static void CreateDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    internal static bool GetUserFolder(global::Liberty.Platform.UserFolder folder, ref string path)
    {
        string? found = global::Liberty.Platform.UserFolders.Get(folder);
        path = found ?? "";
        return found != null;
    }

    public static void GetFileSystemPath(ref string path, string? fileName, global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        if (fileName == null)
        {
            path = "";
            return;
        }
        bool absolute = fileName.StartsWith('\\') || (fileName.Length > 1 && fileName[1] == ':');
        if (absolute)
        {
            path = fileName;
            return;
        }
        if (fileSystem == null && (fileSystem = global::Liberty.Files.FileSystems.DataFolder.Files) == null)
        {
            path = "";
            return;
        }
        path = Path.Join(fileSystem.GetFileName(), fileName);
    }
}
