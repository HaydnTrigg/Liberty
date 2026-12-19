using System;
using Liberty.Game.Common.Ai;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcFaceDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Face;
    }

    public ShipAi.FaceDirective Operation = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        if (Operation.FaceType == FaceType.Object && NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target))
        {
            npc.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc.SubmitDirective(Operation);
    }

    public override void Read(IniReader ini)
    {
        if (string.Equals(ini.GetString(0), "OBJECT", StringComparison.OrdinalIgnoreCase))
        {
            Operation.FaceType = FaceType.Object;
        }
        else if (string.Equals(ini.GetString(0), "POINT", StringComparison.OrdinalIgnoreCase))
        {
            Operation.FaceType = FaceType.Position;
        }

        if (Operation.FaceType == FaceType.Object)
        {
            TargetName = ini.GetString(1);
            if (!ini.IsEmpty(2))
            {
                Operation.EngineKill = ini.GetBool(2);
            }
        }
        else if (Operation.FaceType == FaceType.Position)
        {
            float z = ini.GetFloat(3);
            float y = ini.GetFloat(2);
            float x = ini.GetFloat(1);
            Operation.Position = new Vector(x, y, z);
            if (!ini.IsEmpty(4))
            {
                Operation.EngineKill = ini.GetBool(4);
            }
        }
    }
}
