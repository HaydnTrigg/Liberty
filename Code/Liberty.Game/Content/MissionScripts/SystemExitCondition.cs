using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SystemExitCondition : TriggerCondition
{
    public SystemExitCondition(MissionBase? mission) : base(mission)
    {
        System = 0;
        ToSystem = 0;
    }

    public uint System;

    public uint ToSystem;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);

        if (!ini.IsValueEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetValueString(1), ref ToSystem);
        }
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        SystemExitMessage exit = (SystemExitMessage)data;

        return TriggerCondition.Matches(exit.System, System) && TriggerCondition.Matches(exit.ToSystem, ToSystem);
    }
}
