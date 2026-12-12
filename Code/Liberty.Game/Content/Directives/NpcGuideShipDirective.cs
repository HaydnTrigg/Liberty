namespace Liberty.Game.Content.Directives;

public class NpcGuideShipDirective : NpcDirective
{
    public override int GetDirectiveType()
    {
        return NpcDirectiveType.GuideShip;
    }

    public ShipAi.GuideDirective Operation = new();
    public int Report = 0;
    public string ObjectName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";
    public string GuidedName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives? npc)
    {
        Operation.Goto.PaceObject = NpcDirective.FindDirectiveObject(npc, GuidedName);
        if (NicknameId.IsNull(Operation.Goto.PaceObject) || NicknameId.IsNull(Operation.Goto.Target = NpcDirective.FindDirectiveObject(npc, ObjectName)))
        {
            npc!.NextDirective();
            return true;
        }

        Operation.Follow.Target = Operation.Goto.PaceObject;
        NpcDirective.SetDefaultPriority(Operation, npc);
        NpcDirective.DelayShipEvents(npc);
        return npc!.SubmitDirective(Operation);
    }

    public override void Read(IniFileReader ini)
    {
        Report = 1;
        GuidedName = ini.GetValueString(0);
        Operation.Follow.Offset.X = (float)ini.GetValueInt(1);
        Operation.Follow.Offset.Y = (float)ini.GetValueInt(2);
        Operation.Follow.Offset.Z = (float)ini.GetValueInt(3);
        Operation.Goto.GotoType = 0;
        NpcDirective.ReadGotoKind(ini.GetValueString(4), Operation.Goto);

        ObjectName = ini.GetValueString(5);
        Operation.Goto.Range = (float)ini.GetValueInt(6);
        Operation.Goto.KeepMoving = ini.GetValueBool(7);
        Operation.Goto.Thrust = (float)ini.GetValueInt(8);
        Operation.Goto.PaceNearDistance = (float)ini.GetValueInt(9);
        Operation.Goto.PaceFarDistance = (float)ini.GetValueInt(10);
        NpcDirective.ReadGuideOptions(ini, 11, Operation, ref Report);
    }
}
