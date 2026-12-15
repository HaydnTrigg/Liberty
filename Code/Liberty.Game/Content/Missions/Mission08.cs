using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission08 : MissionBase
{
    public const string Name = "Mission_08";

    public Mission08(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission08Accepted, SaveTextId = (StringId)32800, ScriptFile = "Missions\\M08\\m08.ini" });
    }
}
