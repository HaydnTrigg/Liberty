using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcGotoShipDirective : NpcGotoDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.GotoShip;
    }

    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public string PaceName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target) || NpcDirective.IsNamedObjectMissing(npc, PaceName, ref Operation.PaceObject))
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
        NpcDirective.ReadGotoKind(ini.GetString(0), Operation);

        Operation.GotoType = GotoType.Object;
        TargetName = ini.GetString(1);
        Operation.Range = ini.GetFloat(2);
        Operation.KeepMoving = string.Equals(ini.GetString(3), "true", StringComparison.OrdinalIgnoreCase);
        if (!ini.IsEmpty(4))
        {
            Operation.Thrust = (float)ini.GetInt(4);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 5, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
