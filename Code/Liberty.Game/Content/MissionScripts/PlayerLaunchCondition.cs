using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerLaunchCondition : TriggerCondition
{
    public PlayerLaunchCondition(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is PlayerLaunchMessage launch && launch.Client == Mission.OwnerClient;
    }
}
