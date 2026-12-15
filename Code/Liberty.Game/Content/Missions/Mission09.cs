using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission09 : MissionBase
{
    public const string Name = "Mission_09";

    public Mission09(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission09Accepted, SaveTextId = (StringId)32900, ScriptFile = "Missions\\M09\\m09.ini" });
    }
}
