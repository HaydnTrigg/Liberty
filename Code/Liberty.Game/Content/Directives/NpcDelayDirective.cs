using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcDelayDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Delay;
    }

    public ShipAi.DelayDirective Operation = new();

    public override bool Execute(NpcDirectives npc)
    {
        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public void SetDelay(float delay)
    {
        Operation.Time = delay;
    }

    public override void Read(IniReader ini)
    {
        Operation.Time = ini.GetFloat(0);
    }
}
