namespace Liberty.Game.Content.MissionScripts;

public class CommCompleteCondition : TriggerCondition
{
    public CommCompleteCondition(MissionBase? mission) : base(mission)
    {
        Sender = "";
        CommLineId = 0;
        SenderId = 0;
    }

    public string Sender { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint CommLineId;

    public uint SenderId;

    public override void Read(IniFileReader ini)
    {
        CommLineId = GameApi.GetNicknameId(ini.GetValueString(0));
        if (!ini.IsValueEmpty(1))
        {
            Sender = ini.GetValueString(1);
        }
    }

    public override void Activate()
    {
        if (Sender.Length != 0)
        {
            SenderId = Mission.FindShipId(Sender);
        }
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        CommCompleteMessage done = (CommCompleteMessage)data;

        if (Sender.Length == 0)
        {
            return done.Line == CommLineId;
        }

        SenderId = Mission.FindShipId(Sender);
        return !NicknameId.IsNull(SenderId) && done.Line == CommLineId && done.Sender == SenderId;
    }
}
