using Liberty.Game.Content.MissionScripts;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Missions;

public class Mission13 : MissionBase
{
    public const string Name = "Mission_13";

    public Mission13(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryMissions.StartStoryMission(this, new StoryMissionInfo { StoryState = StoryState.Mission13Accepted, SaveTextId = (StringId)33300, ScriptFile = "Missions\\M13\\m13.ini" });
    }

    public override void Succeed()
    {
        ClientId client = OwnerClient;

        base.Succeed();

        FormattedText text = new();
        text.BeginMadLib(StoryMissions.IdsStoryComplete);
        Player.DisplayMissionMessage(client, text, MissionMessageType.ObjectiveHistory, true);
    }
}
