using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission10 : MissionBase
{
    public const string Name = "Mission_10";

    public Mission10(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = 32, SaveTextId = 33000, ScriptFile = "Missions\\M10\\m10.ini" });
    }
}
