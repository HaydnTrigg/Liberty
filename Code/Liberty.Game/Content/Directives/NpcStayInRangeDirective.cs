namespace Liberty.Game.Content.Directives;

public class NpcStayInRangeDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.StayInRange;
    }

    public ShipAi.SetZoneBehaviorParameters Parameters = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives? npc)
    {
        return NpcDirective.ExecuteZone(npc, Parameters, TargetName);
    }

    public void SetTarget(in Vector position, float range)
    {
        Parameters.Position = position;
        Parameters.Radius = range;
        Parameters.ZoneType = 0;
        Parameters.Mode = 0;
    }

    public override void Read(IniFileReader ini)
    {
        string name = TargetName;
        NpcDirective.ReadZone(ini, 0, Parameters, ref name);
        TargetName = name;
    }
}
