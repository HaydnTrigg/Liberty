namespace Liberty.Game.Content.MissionScripts;

public class SpaceEnterCondition : TriggerCondition
{
    public SpaceEnterCondition(MissionBase? mission) : base(mission)
    {
        System = 0;
    }

    public uint System;

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);

        if (!ini.IsValueEmpty(0) && name != "no_params")
        {
            GameApi.GetSystemId(ref System, ini.GetValueString(0));
        }
    }

    public override bool Test(int @event, object? data)
    {
        return data != null && TriggerCondition.Matches(((PlayerLaunchedMessage)data).System, System);
    }
}
