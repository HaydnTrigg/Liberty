using System;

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

    public override void Read(IniFileReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        NpcDirective.ReadGotoKind(ini.GetValueString(0), Operation);

        Operation.GotoType = GotoType.Object;
        TargetName = ini.GetValueString(1);
        Operation.Range = ini.GetValueFloat(2);
        Operation.KeepMoving = string.Equals(ini.GetValueString(3), "true", StringComparison.OrdinalIgnoreCase);
        if (!ini.IsValueEmpty(4))
        {
            Operation.Thrust = (float)ini.GetValueInt(4);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 5, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
