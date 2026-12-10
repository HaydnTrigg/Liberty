using System;
using System.IO;

namespace Liberty.Platform;

public static class UserFolders
{
    public const string DataVariable = "LIBERTY_USER_DATA";

    public static string? Data
    {
        get
        {
            string? folder = Environment.GetEnvironmentVariable(DataVariable);
            if (string.IsNullOrEmpty(folder))
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,
                    Environment.SpecialFolderOption.Create);
                folder = documents.Length == 0 ? null : Path.Combine(documents, "My Games", "Freelancer");
            }
            return Make(folder);
        }
    }

    public static string? LocalData => Make(Under(Environment.SpecialFolder.LocalApplicationData, "Liberty"));

    public static string? Logs =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DataVariable)) ? LocalData : Data;

    public static string? ScreenShots => Make(Under(Environment.SpecialFolder.MyPictures, "LibertyShots"));

    public static string? Get(UserFolder folder) => folder switch
    {
        UserFolder.Data => Data,
        UserFolder.LocalData => LocalData,
        UserFolder.ScreenShots => ScreenShots,
        UserFolder.Logs => Logs,
        _ => null,
    };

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

public enum UserFolder
{
    Data = 0,

    LocalData = 1,

    ScreenShots = 2,

    Logs = 3,
}
