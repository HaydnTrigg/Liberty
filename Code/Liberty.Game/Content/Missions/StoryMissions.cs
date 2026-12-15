using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

internal static class StoryMissions
{
    internal static void StartStoryMission(MissionBase mission, StoryMissionInfo info)
    {
        mission.StoryState = info.StoryState;
        mission.SaveTextId = info.SaveTextId;

        IniFileReader ini = new();
        ContentData.OpenIni(info.ScriptFile, ini);
        mission.ReadIni(ini);
        ini.Close();
    }

    internal const StringId IdsStoryComplete = (StringId)24490;
}
