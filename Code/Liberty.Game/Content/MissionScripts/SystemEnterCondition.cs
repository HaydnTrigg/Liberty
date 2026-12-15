using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SystemEnterCondition : TriggerCondition
{
    public SystemEnterCondition(MissionBase mission) : base(mission)
    {
        FromSystem = SystemId.None;
        System = SystemId.None;
    }

    public SystemId FromSystem;

    public SystemId System;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);

        if (!ini.IsValueEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetValueString(1), ref FromSystem);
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
