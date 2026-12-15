using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.Directives;

public class NpcBreakFormationDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.BreakFormation;
    }

    public override bool Execute(NpcDirectives npc)
    {
        NpcGroups.BreakFormation(npc);
        npc.NextDirective();
        return true;
    }
}
