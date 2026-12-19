using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SpaceEnterCondition : TriggerCondition
{
    public SpaceEnterCondition(MissionBase mission) : base(mission)
    {
    }

    public SystemId System;

    public override void Read(IniReader ini)
    {
        string name = NameLimits.Cut(ini.GetString(0), NameLimits.LongName);

        if (!ini.IsEmpty(0) && name != "no_params")
        {
            GameApi.GetSystemId(ref System, ini.GetString(0));
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is PlayerLaunchedMessage launched && TriggerCondition.Matches(launched.System, System);
    }
}
