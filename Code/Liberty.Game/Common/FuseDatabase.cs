using System.Collections.Generic;

namespace Liberty.Game.Common;

public class FuseDatabase
{
    protected internal static List<string> FuseIniFiles = [];

    public static void AddFuseIniFile(string? file)
    {
        FuseIniFiles.Add(file ?? "");
    }

    public static void Shutdown()
    {
        FuseIniFiles.Clear();
    }
}
