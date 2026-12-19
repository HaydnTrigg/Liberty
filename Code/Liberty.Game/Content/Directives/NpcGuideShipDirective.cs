using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcGuideShipDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.GuideShip;
    }

    public ShipAi.GuideDirective Operation = new();
    public StringId Report = StringId.None;
    public string ObjectName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public string GuidedName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        Operation.Goto.PaceObject = NpcDirective.FindDirectiveObject(npc, GuidedName);
        if (!Operation.Goto.PaceObject.IsValid || !(Operation.Goto.Target = NpcDirective.FindDirectiveObject(npc, ObjectName)).IsValid)
        {
            npc.NextDirective();
            return true;
        }

        Operation.Follow.Target = Operation.Goto.PaceObject;
        NpcDirective.SetDefaultPriority(Operation, npc);
        NpcDirective.DelayShipEvents(npc);
        return npc.SubmitDirective(Operation);
    }

    public override void Read(IniReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        GuidedName = ini.GetString(0);
        Operation.Follow.Offset.X = (float)ini.GetInt(1);
        Operation.Follow.Offset.Y = (float)ini.GetInt(2);
        Operation.Follow.Offset.Z = (float)ini.GetInt(3);
        Operation.Goto.GotoType = GotoType.Object;
        NpcDirective.ReadGotoKind(ini.GetString(4), Operation.Goto);

        ObjectName = ini.GetString(5);
        Operation.Goto.Range = (float)ini.GetInt(6);
        Operation.Goto.KeepMoving = ini.GetBool(7);
        Operation.Goto.Thrust = (float)ini.GetInt(8);
        Operation.Goto.PaceNearDistance = (float)ini.GetInt(9);
        Operation.Goto.PaceFarDistance = (float)ini.GetInt(10);
        NpcDirective.ReadGuideOptions(ini, 11, Operation, ref Report);
    }
}
