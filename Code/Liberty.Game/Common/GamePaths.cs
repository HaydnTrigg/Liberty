using System;
using System.IO;
using Liberty.Platform;

namespace Liberty.Game.Common;

public static class GamePaths
{
    public static void GetUserDataPath(ref string path)
    {
        GetUserFolder(UserFolder.Data, ref path);
    }

    public static bool GetUserLocalDataPath(ref string path)
    {
        return GetUserFolder(UserFolder.LocalData, ref path);
    }

    public static bool GetScreenShotPath(ref string path)
    {
        return GetUserFolder(UserFolder.ScreenShots, ref path);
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

    internal static bool GetUserFolder(UserFolder folder, ref string path)
    {
        string? found = UserFolders.Get(folder);
        path = found ?? "";
        return found != null;
    }
}
