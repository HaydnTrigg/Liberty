using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcSetPriorityDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.SetPriority;
    }

    public ShipAi.DirectivePriority Priority = ShipAi.DirectivePriority.HoldFire;

    public override bool Execute(NpcDirectives npc)
    {
        npc.SetPriority(Priority);
        npc.NextDirective();
        return true;
    }

    public override void Read(IniReader ini)
    {
        if (string.Equals(ini.GetString(0), "NORMAL", StringComparison.OrdinalIgnoreCase))
        {
            Priority = ShipAi.DirectivePriority.MayFight;
        }
        else if (string.Equals(ini.GetString(0), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
        {
            Priority = ShipAi.DirectivePriority.HoldFire;
        }
    }
}
