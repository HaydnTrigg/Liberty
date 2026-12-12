using System;
using System.IO;

namespace Liberty.Game.Common;

public static class GamePaths
{
    public static string GetFullFileName(string? fileName)
    {
        return Path.GetFullPath(Path.Join(global::Liberty.Files.FileSystems.DataFolder.Files!.GetFileName(), fileName));
    }

    public static void GetUserDataPath(ref string path)
    {
        GetUserFolder((int)global::Liberty.Platform.UserFolder.Data, ref path);
    }

    public static bool GetUserLocalDataPath(ref string path)
    {
        return GetUserFolder((int)global::Liberty.Platform.UserFolder.LocalData, ref path);
    }

    public static bool GetScreenShotPath(ref string path)
    {
        return GetUserFolder((int)global::Liberty.Platform.UserFolder.ScreenShots, ref path);
    }

    public static void CreateDirectory(string? path)
    {
        try
        {
            Directory.CreateDirectory(path!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    internal static bool GetUserFolder(int folder, ref string path)
    {
        string? found = global::Liberty.Platform.UserFolders.Get((global::Liberty.Platform.UserFolder)folder);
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
