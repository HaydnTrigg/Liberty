namespace Liberty.Game.Content.MissionScripts;

public class LocationEnterCondition : TriggerCondition
{
    public LocationEnterCondition(MissionBase? mission) : base(mission)
    {
        Location = 0;
        Base = 0;
    }

    public uint Location;

    public uint Base;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadRoom(ini, ref Base, ref Location);
    }

    public override bool Test(int @event, object? data)
    {
        return TriggerCondition.IsInRoom(Mission, data, Base, Location);
    }
}
