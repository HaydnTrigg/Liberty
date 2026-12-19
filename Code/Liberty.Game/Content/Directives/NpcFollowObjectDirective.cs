using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcFollowObjectDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Follow;
    }

    public StringId Report = StringId.None;
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public ShipAi.FollowDirective Operation = new();

    public override bool Execute(NpcDirectives npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target))
        {
            npc.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        NpcDirective.DelayShipEvents(npc);
        return npc.SubmitDirective(Operation);
    }

    public override void Read(IniReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        TargetName = ini.GetString(0);
        Operation.Distance = (float)ini.GetInt(1);
        if (Operation.Distance == -1.0f)
        {
            Operation.Distance = NpcDirective.DefaultFollowDistance;
        }

        if (!ini.IsEmpty(2))
        {
            Operation.Offset.X = (float)ini.GetInt(2);
            Operation.Offset.Y = (float)ini.GetInt(3);
            Operation.Offset.Z = (float)ini.GetInt(4);
        }
        if (!ini.IsEmpty(5))
        {
            Operation.MaxRange = (float)ini.GetInt(5);
        }
    }
}
