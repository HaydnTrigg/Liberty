using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission07 : MissionBase
{
    public const string Name = "Mission_07";

    public Mission07(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = 23, SaveTextId = 32700, ScriptFile = "Missions\\M07\\m07.ini" });
    }
}
