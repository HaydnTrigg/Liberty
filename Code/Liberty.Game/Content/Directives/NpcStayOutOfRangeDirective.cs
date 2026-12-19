using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcStayOutOfRangeDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.StayOutOfRange;
    }

    public ShipAi.SetZoneBehaviorParameters Parameters = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        return NpcDirective.ExecuteZone(npc, Parameters, TargetName);
    }

    public override void Read(IniReader ini)
    {
        string name = TargetName;
        NpcDirective.ReadZone(ini, ZoneMode.KeepOut, Parameters, ref name);
        TargetName = name;
    }
}
