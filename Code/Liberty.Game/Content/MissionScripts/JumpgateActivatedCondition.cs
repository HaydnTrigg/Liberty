namespace Liberty.Game.Content.MissionScripts;

public class JumpgateActivatedCondition : TriggerCondition
{
    public JumpgateActivatedCondition(MissionBase? mission) : base(mission)
    {
        Gate = "";
        GateId = 0;
    }

    public string Gate { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint GateId;

    public override void Read(IniFileReader ini)
    {
        Gate = ini.GetValueString(0);
        GateId = GameApi.GetNicknameId(Gate);
    }

    public override bool Test(int @event, object? data)
    {
        return data != null && (uint)data == GateId;
    }
}
