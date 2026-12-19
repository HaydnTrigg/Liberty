using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class CommCompleteCondition : TriggerCondition
{
    public CommCompleteCondition(MissionBase mission) : base(mission)
    {
        Sender = "";
        CommLineId = 0;
        SenderId = ObjectId.None;
    }

    public string Sender { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint CommLineId;

    public ObjectId SenderId;

    public override void Read(IniReader ini)
    {
        CommLineId = GameApi.GetNicknameId(ini.GetString(0));
        if (!ini.IsEmpty(1))
        {
            Sender = ini.GetString(1);
        }
    }

    public override void Activate()
    {
        if (Sender.Length != 0)
        {
            SenderId = Mission.FindShipId(Sender);
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not CommCompleteMessage done)
        {
            return false;
        }

        if (Sender.Length == 0)
        {
            return done.Line == CommLineId;
        }

        SenderId = Mission.FindShipId(Sender);
        return SenderId.IsValid && done.Line == CommLineId && done.Sender == SenderId;
    }
}
