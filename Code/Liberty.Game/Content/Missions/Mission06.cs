using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission06 : MissionBase
{
    public const string Name = "Mission_06";

    public Mission06(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission06Accepted, SaveTextId = (StringId)32600, ScriptFile = "Missions\\M06\\m06.ini" });
    }
}
