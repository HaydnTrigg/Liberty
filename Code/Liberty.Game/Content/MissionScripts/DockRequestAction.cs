using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DockRequestAction : TriggerAction
{
    public ObjectId Target;

    public DockRequestAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Target = ObjectId.FromNickname(ini.GetString(0));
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
