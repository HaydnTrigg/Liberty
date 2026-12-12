namespace Liberty.Game.Content.Directives;

public class NpcInstantTradelaneDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.Dock;
    }

    public ShipAi.InstantTradelaneDirective Operation = new();

    public override bool Execute(NpcDirectives? npc)
    {
        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc!.SubmitDirective(Operation);
    }

    public void SetTarget(uint target, uint nextRing)
    {
        Operation.Target = target;
        Operation.NextRing = nextRing;
    }

    public override void Read(IniFileReader ini)
    {
        Operation.Target = GameApi.GetNicknameId(ini.GetValueString(0));

        if (!ini.IsValueEmpty(1))
        {
            Operation.NextRing = GameApi.GetNicknameId(ini.GetValueString(1));
        }
        else
        {
            Operation.NextRing = 0;
        }
    }
}
