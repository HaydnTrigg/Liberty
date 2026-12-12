using Liberty.Game.Content.MissionScripts;

namespace Liberty.Game.Content.Missions;

public class Mission02 : MissionBase
{
    public const string Name = "Mission_02";

    public Mission02(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = 8, SaveTextId = 32200, ScriptFile = "Missions\\M02\\m02.ini" });
    }
}
