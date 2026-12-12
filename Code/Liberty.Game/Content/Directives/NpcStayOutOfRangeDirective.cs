namespace Liberty.Game.Content.Directives;

public class NpcStayOutOfRangeDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.StayOutOfRange;
    }

    public ShipAi.SetZoneBehaviorParameters Parameters = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives? npc)
    {
        return NpcDirective.ExecuteZone(npc, Parameters, TargetName);
    }

    public override void Read(IniFileReader ini)
    {
        string name = TargetName;
        NpcDirective.ReadZone(ini, 1, Parameters, ref name);
        TargetName = name;
    }
}
