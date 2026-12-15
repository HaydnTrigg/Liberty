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

    public override void Read(IniFileReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        NpcDirective.ReadGotoKind(ini.GetValueString(0), Operation);

        Operation.GotoType = GotoType.Spline;
        {
            float z = ini.GetValueFloat(3);
            float y = ini.GetValueFloat(2);
            float x = ini.GetValueFloat(1);
            Operation.Spline.Points[2] = new Vector(x, y, z);
        }
        {
            float z = ini.GetValueFloat(6);
            float y = ini.GetValueFloat(5);
            float x = ini.GetValueFloat(4);
            Operation.Spline.Points[0] = new Vector(x, y, z);
        }
        {
            float z = ini.GetValueFloat(9);
            float y = ini.GetValueFloat(8);
            float x = ini.GetValueFloat(7);
            Operation.Spline.Points[1] = new Vector(x, y, z);
        }
        {
            float z = ini.GetValueFloat(12);
            float y = ini.GetValueFloat(11);
            float x = ini.GetValueFloat(10);
            Operation.Spline.Points[3] = new Vector(x, y, z);
        }
        Operation.Range = ini.GetValueFloat(13);
        Operation.KeepMoving = ini.GetValueBool(14);
        if (!ini.IsValueEmpty(15))
        {
            Operation.Thrust = (float)ini.GetValueInt(15);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 16, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
