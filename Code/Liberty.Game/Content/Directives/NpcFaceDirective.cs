using System;

namespace Liberty.Game.Content.Directives;

public class NpcFaceDirective : NpcDirective
{
    private const int FaceObject = 1;
    private const int FacePoint = 2;

    public override int GetDirectiveType()
    {
        return NpcDirectiveType.Face;
    }

    public ShipAi.FaceDirective Operation = new();
    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives? npc)
    {
        if (Operation.FaceType == FaceObject && NpcDirective.IsNamedObjectMissing(npc, TargetName, ref Operation.Target))
        {
            npc!.NextDirective();
            return true;
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        return npc!.SubmitDirective(Operation);
    }

    public override void Read(IniFileReader ini)
    {
        if (string.Equals(ini.GetValueString(0), "OBJECT", StringComparison.OrdinalIgnoreCase))
        {
            Operation.FaceType = FaceObject;
        }
        else if (string.Equals(ini.GetValueString(0), "POINT", StringComparison.OrdinalIgnoreCase))
        {
            Operation.FaceType = FacePoint;
        }

        if (Operation.FaceType == FaceObject)
        {
            TargetName = ini.GetValueString(1);
            if (!ini.IsValueEmpty(2))
            {
                Operation.EngineKill = ini.GetValueBool(2);
            }
        }
        else if (Operation.FaceType == FacePoint)
        {
            float z = ini.GetValueFloat(3);
            float y = ini.GetValueFloat(2);
            float x = ini.GetValueFloat(1);
            Operation.Position = new Vector(x, y, z);
            if (!ini.IsValueEmpty(4))
            {
                Operation.EngineKill = ini.GetValueBool(4);
            }
        }
    }
}
