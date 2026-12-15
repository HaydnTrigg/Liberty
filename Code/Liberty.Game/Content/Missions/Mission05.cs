using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission05 : MissionBase
{
    public const string Name = "Mission_05";

    public Mission05(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission05Accepted, SaveTextId = (StringId)32500, ScriptFile = "Missions\\M05\\m05.ini" });
    }
}
