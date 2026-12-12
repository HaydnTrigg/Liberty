using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SystemEnterCondition : TriggerCondition
{
    public SystemEnterCondition(MissionBase? mission) : base(mission)
    {
        FromSystem = 0;
        System = 0;
    }

    public uint FromSystem;

    public uint System;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);

        if (!ini.IsValueEmpty(1))
        {
            TriggerCondition.ReadSystem(ini.GetValueString(1), ref FromSystem);
        }
    }

    public override bool Test(int @event, object? data)
    {
        if (data != null)
        {
            SystemEnterMessage enter = (SystemEnterMessage)data;

            return TriggerCondition.Matches(enter.System, System) && TriggerCondition.Matches(enter.FromSystem, FromSystem);
        }
        return Mission.OwnerPlayer.GetSystemId() == System;
    }
}
