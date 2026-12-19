using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcGuideDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Guide;
    }

    public ShipAi.GuideDirective Operation = new();
    public StringId Report = StringId.None;
    public string ObjectName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public override bool Execute(NpcDirectives npc)
    {
        if (NpcDirective.IsNamedObjectMissing(npc, ObjectName, ref Operation.Goto.PaceObject))
        {
            npc.NextDirective();
            return true;
        }

        Operation.Follow.Target = Operation.Goto.PaceObject;
        NpcDirective.SetDefaultPriority(Operation, npc);
        NpcDirective.DelayShipEvents(npc);
        return npc.SubmitDirective(Operation);
    }

    public void Setup(ObjectId guidedObject, in Vector offset, in Vector position, float range, bool lead, bool keepMoving)
    {
        Operation.Goto.GotoType = GotoType.Position;
        Operation.Goto.Position = position;
        Operation.Goto.Range = range;
        Operation.Goto.KeepMoving = keepMoving;
        Operation.Goto.PaceObject = guidedObject;
        Operation.Goto.PaceNearDistance = 200.0f;
        Operation.Goto.PaceFarDistance = 500.0f;
        Operation.Follow.Target = guidedObject;
        Operation.Follow.Offset = offset;
        Operation.Lead = lead;
    }

    public override void Read(IniReader ini)
    {
        Report = FormattedStringIds.IdsSpace;
        ObjectName = ini.GetString(0);
        Operation.Follow.Offset.X = (float)ini.GetInt(1);
        Operation.Follow.Offset.Y = (float)ini.GetInt(2);
        Operation.Follow.Offset.Z = (float)ini.GetInt(3);
        Operation.Goto.GotoType = GotoType.Position;
        NpcDirective.ReadGotoKind(ini.GetString(4), Operation.Goto);

        Operation.Goto.Position.X = (float)ini.GetInt(5);
        Operation.Goto.Position.Y = (float)ini.GetInt(6);
        Operation.Goto.Position.Z = (float)ini.GetInt(7);
        Operation.Goto.Range = (float)ini.GetInt(8);
        Operation.Goto.KeepMoving = ini.GetBool(9);
        Operation.Goto.Thrust = (float)ini.GetInt(10);
        Operation.Goto.PaceNearDistance = (float)ini.GetInt(11);
        Operation.Goto.PaceFarDistance = (float)ini.GetInt(12);
        NpcDirective.ReadGuideOptions(ini, 13, Operation, ref Report);
    }
}
