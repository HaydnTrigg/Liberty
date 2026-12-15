using System;

namespace Liberty.Game.Content.Directives;

public class NpcDockDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Dock;
    }

    public ShipAi.DockDirective Operation = new();
    public string PaceName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, PaceName, ref Operation.PaceObject))
        {
            npc.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public void SetTarget(ObjectId target, ObjectId directionRing)
    {
        Operation.Target = target;
        Operation.DirectionRing = directionRing;
    }

    public override void Read(IniFileReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetValueString(0));

        if (ini.IsValueEmpty(1))
        {
            Operation.DirectionRing = ObjectId.None;
            return;
        }

        if (string.Equals(ini.GetValueString(1), "NONE", StringComparison.OrdinalIgnoreCase))
        {
            Operation.DirectionRing = ObjectId.None;
        }
        else
        {
            Operation.DirectionRing = ObjectId.FromNickname(ini.GetValueString(1));
        }

        if (!ini.IsValueEmpty(2))
        {
            PaceName = ini.GetValueString(2);
            Operation.PaceNearDistance = (float)ini.GetValueInt(3);
            Operation.PaceFarDistance = (float)ini.GetValueInt(4);
        }
    }
}
