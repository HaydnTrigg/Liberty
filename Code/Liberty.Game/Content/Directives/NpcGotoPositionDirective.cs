using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        NpcDirective.ReadGotoKind(ini.GetString(0), Operation);

        Operation.GotoType = GotoType.Position;
        Operation.Position.X = (float)ini.GetInt(1);
        Operation.Position.Y = (float)ini.GetInt(2);
        Operation.Position.Z = (float)ini.GetInt(3);
        Operation.Range = (float)ini.GetInt(4);
        Operation.KeepMoving = ini.GetBool(5);
        if (!ini.IsEmpty(6))
        {
            Operation.Thrust = (float)ini.GetInt(6);
        }
        string pace = PaceName;
        NpcDirective.ReadGotoPace(ini, 7, ref pace, Operation, ref Report);
        PaceName = pace;
    }
}
