using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.Directives;

public class NpcWaitForPlayerManeuverDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.WaitForPlayerManeuver;
    }

    public ShipAi.WaitForPlayerManeuverDirective Operation = new();
    public string Maneuver { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";

    public override bool Execute(NpcDirectives? npc)
    {
        uint playerShipId = NpcDirective.FindDirectiveObject(npc, PlayerShip.ScriptNickname);
        if (playerShipId == 0)
        {
            return true;
        }

        if (ShipAi.GetBehaviorId(playerShipId) == BehaviorTypes.Formation)
        {
            PlayerShip? ship = ContentPlayer.FindByShip(playerShipId)!.GetShip();
            if (ship != null && npc!.Leader == ship.Leader)
            {
                npc.NextDirective();
                return true;
            }
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc!.SubmitDirective(Operation);
    }

    public override void Read(IniFileReader ini)
    {
        Maneuver = ini.GetValueString(0);
        Operation.Maneuver = Maneuver;
    }
}
