using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission03 : MissionBase
{
    public const string Name = "Mission_03";

    public Mission03(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission03Accepted, SaveTextId = (StringId)32300, ScriptFile = "Missions\\M03\\m03.ini" });
    }
}
