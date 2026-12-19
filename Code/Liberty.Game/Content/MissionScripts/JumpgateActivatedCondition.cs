using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class JumpgateActivatedCondition : TriggerCondition
{
    public JumpgateActivatedCondition(MissionBase mission) : base(mission)
    {
        Gate = "";
        GateId = ObjectId.None;
    }

    public string Gate { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId GateId;

    public override void Read(IniReader ini)
    {
        Gate = ini.GetString(0);
        GateId = ObjectId.FromNickname(Gate);
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is JumpgateActivatedMessage activated && activated.Gate == GateId;
    }
}
