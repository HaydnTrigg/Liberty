using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcStayInRangeDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.StayInRange;
    }

    public ShipAi.SetZoneBehaviorParameters Parameters = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        return NpcDirective.ExecuteZone(npc, Parameters, TargetName);
    }

    public void SetTarget(in Vector position, float range)
    {
        Parameters.Position = position;
        Parameters.Radius = range;
        Parameters.ZoneType = UserZoneType.Sphere;
        Parameters.Mode = ZoneMode.KeepIn;
    }

    public override void Read(IniReader ini)
    {
        string name = TargetName;
        NpcDirective.ReadZone(ini, ZoneMode.KeepIn, Parameters, ref name);
        TargetName = name;
    }
}
