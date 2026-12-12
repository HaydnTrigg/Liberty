using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DockRequestAction : TriggerAction
{
    public uint Target;

    public DockRequestAction(MissionBase? mission) : base(mission)
    {
        Target = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Target = GameApi.GetNicknameId(ini.GetValueString(0));
    }

    public override void Execute()
    {
        ContentPlayer? player = ContentPlayer.GetFirst();
        if (player == null)
        {
            return;
        }

        uint ship = player.GetShipId();
        if (ship != 0)
        {
            SpaceObjects.DockRequest(ship, Target);
        }
    }
}
