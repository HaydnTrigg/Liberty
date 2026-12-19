using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcTrailDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Trail;
    }

    public ShipAi.TrailDirective Operation = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target))
        {
            npc.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public void SetTarget(ObjectId target, float distance)
    {
        Operation.Target = target;
        Operation.Distance = distance;
    }

    public override void Read(IniReader ini)
    {
        TargetName = ini.GetString(0);
        Operation.Distance = (float)ini.GetInt(1);
    }
}
