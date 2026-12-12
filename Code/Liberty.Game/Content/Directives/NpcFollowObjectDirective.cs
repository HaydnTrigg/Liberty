namespace Liberty.Game.Content.Directives;

public class NpcFollowObjectDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.Follow;
    }

    public int Report = 0;
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public ShipAi.FollowDirective Operation = new();

    public override bool Execute(NpcDirectives? npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target))
        {
            npc!.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        NpcDirective.DelayShipEvents(npc);
        return npc!.SubmitDirective(Operation);
    }

    public override void Read(IniFileReader ini)
    {
        Report = 1;
        TargetName = ini.GetValueString(0);
        Operation.Distance = (float)ini.GetValueInt(1);
        if (Operation.Distance == -1.0f)
        {
            Operation.Distance = NpcDirective.DefaultFollowDistance;
        }

        if (!ini.IsValueEmpty(2))
        {
            Operation.Offset.X = (float)ini.GetValueInt(2);
            Operation.Offset.Y = (float)ini.GetValueInt(3);
            Operation.Offset.Z = (float)ini.GetValueInt(4);
        }
        if (!ini.IsValueEmpty(5))
        {
            Operation.MaxRange = (float)ini.GetValueInt(5);
        }
    }
}
