using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RevertCameraAction : TriggerAction
{
    public override void Read(IniReader ini)
    {
    }

    public RevertCameraAction(MissionBase mission) : base(mission)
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
