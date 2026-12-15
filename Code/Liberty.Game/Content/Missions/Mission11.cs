using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission11 : MissionBase
{
    public const string Name = "Mission_11";

    public Mission11(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission11Accepted, SaveTextId = (StringId)33100, ScriptFile = "Missions\\M11\\m11.ini" });
    }
}
