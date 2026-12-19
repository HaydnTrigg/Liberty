using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetString(0));

        if (!ini.IsEmpty(1))
        {
            Operation.NextRing = ObjectId.FromNickname(ini.GetString(1));
        }
        else
        {
            Operation.NextRing = ObjectId.None;
        }
    }
}
