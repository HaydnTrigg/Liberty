namespace Liberty.Game.Content.Directives;

public class NpcIdleDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Idle;
    }

    public ShipAi.IdleDirective Operation = new();

    public override bool Execute(NpcDirectives npc)
    {
        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }
}
