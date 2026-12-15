using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission12 : MissionBase
{
    public const string Name = "Mission_12";

    public Mission12(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission12Accepted, SaveTextId = (StringId)33200, ScriptFile = "Missions\\M12\\m12.ini" });
    }
}
