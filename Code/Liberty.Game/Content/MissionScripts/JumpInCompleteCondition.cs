using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class JumpInCompleteCondition : TriggerCondition
{
    public JumpInCompleteCondition(MissionBase mission) : base(mission)
    {
    }

    public SystemId System;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadSystem(ini.GetString(0), ref System);
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is JumpInCompleteMessage jump && TriggerCondition.Matches(jump.System, System) &&
            ContentPlayer.Find(Mission.OwnerClient) != null && jump.Ship == Mission.RequiredOwnerPlayer.GetShipId();
    }
}
