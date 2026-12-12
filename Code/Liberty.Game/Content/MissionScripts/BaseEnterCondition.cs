namespace Liberty.Game.Content.MissionScripts;

public class BaseEnterCondition : TriggerCondition
{
    public BaseEnterCondition(MissionBase? mission) : base(mission)
    {
        Base = 0;
    }

    public uint Base;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadBase(ini, ref Base);
    }

    public override bool Test(int @event, object? data)
    {
        return TriggerCondition.MatchesData(data, Base);
    }
}
