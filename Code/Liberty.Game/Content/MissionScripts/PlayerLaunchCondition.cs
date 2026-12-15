namespace Liberty.Game.Content.MissionScripts;

public class PlayerLaunchCondition : TriggerCondition
{
    public PlayerLaunchCondition(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is PlayerLaunchMessage launch && launch.Client == Mission.OwnerClient;
    }
}
