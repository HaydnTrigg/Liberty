using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.Directives;

public class NpcCancelObjectiveDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.CancelObjective;
    }

    public override bool Execute(NpcDirectives npc)
    {
        if (npc.Leader == -1)
        {
            npc.CancelDirectives();
        }
        else
        {
            NpcGroups.BreakFormation(npc);
        }
        npc.NextDirective();
        return true;
    }
}
