using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class JumpInCompleteCondition : TriggerCondition
{
    public JumpInCompleteCondition(MissionBase? mission) : base(mission)
    {
        System = 0;
    }

    public uint System;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);
    }

    public override bool Test(int @event, object? data)
    {
        ShipEventMessage? jump = (ShipEventMessage?)data;

        return jump != null && TriggerCondition.Matches(jump.Parameter, System) && ContentPlayer.Find(Mission.OwnerClient) != null &&
            jump.Ship == Mission.OwnerPlayer.GetShipId();
    }
}
