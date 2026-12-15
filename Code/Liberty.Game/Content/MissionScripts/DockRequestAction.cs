using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DockRequestAction : TriggerAction
{
    public ObjectId Target;

    public DockRequestAction(MissionBase mission) : base(mission)
    {
        Target = ObjectId.None;
    }

    public override void Read(IniFileReader ini)
    {
        Target = ObjectId.FromNickname(ini.GetValueString(0));
    }

    public override void Execute()
    {
        ContentPlayer? player = ContentPlayer.GetFirst();
        if (player == null)
        {
            return;
        }

        ObjectId ship = player.GetShipId();
        if (ship != ObjectId.None)
        {
            SpaceObjects.DockRequest(ship, Target);
        }
    }
}
