using System;
using System.IO;

namespace Liberty.Platform;

public enum UserFolder
{
    Data,

    LocalData,

    ScreenShots,

    Logs,
}

public static class UserFolders
{
    public const string DataVariable = "LIBERTY_USER_DATA";

    public static string? Get(UserFolder folder) => Make(folder switch
    {
        UserFolder.Data => Data(),
        UserFolder.LocalData => Under(Environment.SpecialFolder.LocalApplicationData, "Liberty"),
        UserFolder.ScreenShots => Under(Environment.SpecialFolder.MyPictures, "LibertyShots"),
        UserFolder.Logs => string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DataVariable))
            ? Under(Environment.SpecialFolder.LocalApplicationData, "Liberty")
            : Data(),
        _ => null,
    });

    private static string? Data()
    {
        string? folder = Environment.GetEnvironmentVariable(DataVariable);
        return string.IsNullOrEmpty(folder) ? Under(Environment.SpecialFolder.MyDocuments, Path.Combine("My Games", "Freelancer")) : folder;
    }

    private static string? Under(Environment.SpecialFolder parent, string name)
    {
        string folder = Environment.GetFolderPath(parent, Environment.SpecialFolderOption.Create);
        return folder.Length == 0 ? null : Path.Combine(folder, name);
    }

    private static string? Make(string? folder)
    {
        if (folder == null)
        {
            return null;
        }
        try
        {
            Directory.CreateDirectory(folder);
            return folder;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
