using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class RevertCameraAction : TriggerAction
{
    public override void Read(IniFileReader ini)
    {
    }

    public RevertCameraAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Execute()
    {
        if (Player.RevertCamera(Mission.OwnerClient))
        {
            Mission.ReleasePlayer();
        }
    }
}
