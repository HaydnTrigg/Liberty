using System.IO;
using Liberty.Files.Ini;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.RandomMissions;

public static class MissionBoard
{
    public static bool CreateMissionCreator(MissionCreateInfo info)
    {
        info.Creator = new DestroyMissionCreator();
        return true;
    }

    public static void LoadPendingSystem(SystemId system)
    {
        foreach (SystemId loaded in ContentModule.Current._loadedSystems)
        {
            if (loaded == system)
            {
                return;
            }
        }

        ContentModule.Current._loadedSystems.Add(system);
        SystemInfo.Require(system).Load(false);
    }

    public static void UnloadPendingSystems()
    {
        while (ContentModule.Current._loadedSystems.Count != 0)
        {
            SystemInfo.Require(ContentModule.Current._loadedSystems[0]).Unload();
            ContentModule.Current._loadedSystems.RemoveAt(0);
        }
    }

    internal const float RandomMissionTime = 360.0f;

    internal static void WriteFloat(TextWriter file, string? name, float value)
    {
        file.WriteLine($"{name} = {Numbers.FormatG(value)}");
    }
}
