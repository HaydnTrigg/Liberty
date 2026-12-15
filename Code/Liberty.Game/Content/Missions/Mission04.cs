using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission04 : MissionBase
{
    public const string Name = "Mission_04";

    public Mission04(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission04Accepted, SaveTextId = (StringId)32400, ScriptFile = "Missions\\M04\\m04.ini" });
    }
}
