using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerObjectIdleAction : TriggerAction
{
    public override void Read(IniReader ini)
    {
    }

    public PlayerObjectIdleAction(MissionBase mission) : base(mission)
    {
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null && Mission.RequiredOwnerPlayer.GetShipId() != ObjectId.None)
        {
            ShipAi.IdleDirective idle = new();
            ShipAi.SubmitDirective(Mission.RequiredOwnerPlayer.GetShipId(), idle);
        }
    }
}
