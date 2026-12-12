namespace Liberty.Game.Content.Directives;

public class NpcTractorBeamDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.TractorBeam;
    }

    public ShipAi.TractorBeamDirective Operation = new();

    public override bool Execute(NpcDirectives? npc)
    {
        return npc!.SubmitDirective(Operation);
    }

    public void SetTarget(uint target)
    {
        Operation.Target = target;
    }
}
