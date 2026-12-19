using System;
using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetString(0));

        if (ini.IsEmpty(1))
        {
            Operation.DirectionRing = ObjectId.None;
            return;
        }

        if (string.Equals(ini.GetString(1), "NONE", StringComparison.OrdinalIgnoreCase))
        {
            Operation.DirectionRing = ObjectId.None;
        }
        else
        {
            Operation.DirectionRing = ObjectId.FromNickname(ini.GetString(1));
        }

        if (!ini.IsEmpty(2))
        {
            PaceName = ini.GetString(2);
            Operation.PaceNearDistance = (float)ini.GetInt(3);
            Operation.PaceFarDistance = (float)ini.GetInt(4);
        }
    }
}
