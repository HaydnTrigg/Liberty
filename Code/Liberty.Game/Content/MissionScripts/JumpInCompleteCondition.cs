using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class JumpInCompleteCondition : TriggerCondition
{
    public JumpInCompleteCondition(MissionBase mission) : base(mission)
    {
        System = SystemId.None;
    }

    public SystemId System;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetValueString(0), ref System);
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is JumpInCompleteMessage jump && TriggerCondition.Matches(jump.System, System) &&
            ContentPlayer.Find(Mission.OwnerClient) != null && jump.Ship == Mission.RequiredOwnerPlayer.GetShipId();
    }
}
