using System;

namespace Liberty.Game.Content.Directives;

public class NpcAvoidanceDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Avoidance;
    }

    public ShipAi.SetFlagParameters Parameters = new();

    public override bool Execute(NpcDirectives npc)
    {
        ShipAi.SubmitState(npc.GetId(), Parameters);
        NpcDirective.SubmitToGroup(npc, Parameters);

        npc.NextDirective();
        return true;
    }

    public override void Read(IniFileReader ini)
    {
        Parameters.Flag = AiFlag.PathFinder;
        Parameters.Value = string.Equals(ini.GetValueString(0), "true", StringComparison.OrdinalIgnoreCase);
    }

    public void Set(bool enabled)
    {
        Parameters.Flag = AiFlag.PathFinder;
        Parameters.Value = enabled;
    }
}
