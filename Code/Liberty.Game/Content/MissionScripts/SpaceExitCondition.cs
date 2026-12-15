namespace Liberty.Game.Content.MissionScripts;

public class SpaceExitCondition : TriggerCondition
{
    public SpaceExitCondition(MissionBase mission) : base(mission)
    {
        System = SystemId.None;
    }

    public SystemId System;

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);

        if (!ini.IsValueEmpty(0) && name != "no_params")
        {
            GameApi.GetSystemId(ref System, ini.GetValueString(0));
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is ShipDestroyedMessage destroyed && TriggerCondition.Matches(destroyed.System, System);
    }
}
