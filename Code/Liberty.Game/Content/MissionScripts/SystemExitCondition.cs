using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SystemExitCondition : TriggerCondition
{
    public SystemExitCondition(MissionBase mission) : base(mission)
    {
    }

    public SystemId System;

    public SystemId ToSystem;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetString(0), ref System);

        if (!ini.IsEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetString(1), ref ToSystem);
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
