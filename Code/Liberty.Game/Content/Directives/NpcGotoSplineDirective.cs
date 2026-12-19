using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcGotoSplineDirective : NpcGotoDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.GotoSpline;
    }

    public string PaceName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        return NpcDirective.ExecuteGotoPosition(npc, PaceName, Operation);
    }

    public override void Read(IniReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        NpcDirective.ReadGotoKind(ini.GetString(0), Operation);

        Operation.GotoType = GotoType.Spline;
        {
            float z = ini.GetFloat(3);
            float y = ini.GetFloat(2);
            float x = ini.GetFloat(1);
            Operation.Spline.Points[2] = new Vector(x, y, z);
        }
        {
            float z = ini.GetFloat(6);
            float y = ini.GetFloat(5);
            float x = ini.GetFloat(4);
            Operation.Spline.Points[0] = new Vector(x, y, z);
        }
        {
            float z = ini.GetFloat(9);
            float y = ini.GetFloat(8);
            float x = ini.GetFloat(7);
            Operation.Spline.Points[1] = new Vector(x, y, z);
        }
        {
            float z = ini.GetFloat(12);
            float y = ini.GetFloat(11);
            float x = ini.GetFloat(10);
            Operation.Spline.Points[3] = new Vector(x, y, z);
        }
        Operation.Range = ini.GetFloat(13);
        Operation.KeepMoving = ini.GetBool(14);
        if (!ini.IsEmpty(15))
        {
            Operation.Thrust = (float)ini.GetInt(15);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 16, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
