using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SystemEnterCondition : TriggerCondition
{
    public SystemEnterCondition(MissionBase mission) : base(mission)
    {
    }

    public SystemId FromSystem;

    public SystemId System;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetString(0), ref System);

        if (!ini.IsEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetString(1), ref FromSystem);
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is SystemEnterMessage enter)
        {
            return TriggerCondition.Matches(enter.System, System) && TriggerCondition.Matches(enter.FromSystem, FromSystem);
        }
        return Mission.RequiredOwnerPlayer.GetSystemId() == System;
    }
}
