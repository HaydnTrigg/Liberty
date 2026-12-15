using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SystemExitCondition : TriggerCondition
{
    public SystemExitCondition(MissionBase mission) : base(mission)
    {
        System = SystemId.None;
        ToSystem = SystemId.None;
    }

    public SystemId System;

    public SystemId ToSystem;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);

        if (!ini.IsValueEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetValueString(1), ref ToSystem);
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not SystemExitMessage exit)
        {
            return false;
        }

        return TriggerCondition.Matches(exit.System, System) && TriggerCondition.Matches(exit.ToSystem, ToSystem);
    }
}
