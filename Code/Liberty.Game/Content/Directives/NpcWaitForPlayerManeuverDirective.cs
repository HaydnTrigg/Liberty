using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcWaitForPlayerManeuverDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.WaitForPlayerManeuver;
    }

    public ShipAi.WaitForPlayerManeuverDirective Operation = new();
    public string Maneuver { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        ObjectId playerShipId = NpcDirective.FindDirectiveObject(npc, PlayerShip.ScriptNickname);
        if (playerShipId == ObjectId.None)
        {
            return true;
        }

        if (ShipAi.GetBehaviorId(playerShipId) == BehaviorType.Formation)
        {
            PlayerShip? ship = ContentPlayer.RequireByShip(playerShipId).GetShip();
            if (ship != null && npc.Leader == ship.Leader)
            {
                npc.NextDirective();
                return true;
            }
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public override void Read(IniReader ini)
    {
        Maneuver = ini.GetString(0);
        Operation.Maneuver = Maneuver;
    }
}
