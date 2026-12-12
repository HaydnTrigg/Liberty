using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerObjectIdleAction : TriggerAction
{
    public override void Read(IniFileReader ini)
    {
    }

    public PlayerObjectIdleAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null && Mission.OwnerPlayer.GetShipId() != 0)
        {
            ShipAi.IdleDirective idle = new();
            ShipAi.SubmitDirective(Mission.OwnerPlayer.GetShipId(), idle);
        }
    }
}
