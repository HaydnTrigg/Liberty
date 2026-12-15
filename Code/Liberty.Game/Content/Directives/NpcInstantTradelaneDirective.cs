namespace Liberty.Game.Content.Directives;

public class NpcInstantTradelaneDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Dock;
    }

    public ShipAi.InstantTradelaneDirective Operation = new();

    public override bool Execute(NpcDirectives npc)
    {
        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public void SetTarget(ObjectId target, ObjectId nextRing)
    {
        Operation.Target = target;
        Operation.NextRing = nextRing;
    }

    public override void Read(IniFileReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetValueString(0));

        if (!ini.IsValueEmpty(1))
        {
            Operation.NextRing = ObjectId.FromNickname(ini.GetValueString(1));
        }
        else
        {
            Operation.NextRing = ObjectId.None;
        }
    }
}
