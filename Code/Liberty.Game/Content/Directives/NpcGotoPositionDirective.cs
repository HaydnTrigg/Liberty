namespace Liberty.Game.Content.Directives;

public class NpcGotoPositionDirective : NpcGotoDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.GotoPosition;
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

        Operation.GotoType = GotoType.Position;
        Operation.Position.X = (float)ini.GetValueInt(1);
        Operation.Position.Y = (float)ini.GetValueInt(2);
        Operation.Position.Z = (float)ini.GetValueInt(3);
        Operation.Range = (float)ini.GetValueInt(4);
        Operation.KeepMoving = ini.GetValueBool(5);
        if (!ini.IsValueEmpty(6))
        {
            Operation.Thrust = (float)ini.GetValueInt(6);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 7, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
