using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class StaticCameraAction : TriggerAction
{
    public Transform Transform = Transform.Identity;

    public StaticCameraAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Transform.Translation.X = ini.GetValueFloat(0);
        Transform.Translation.Y = ini.GetValueFloat(1);
        Transform.Translation.Z = ini.GetValueFloat(2);

        float z = ini.GetValueFloat(6);
        float y = ini.GetValueFloat(5);
        float x = ini.GetValueFloat(4);
        float w = ini.GetValueFloat(3);
        Quaternion orientation = new(w, x, y, z);
        orientation.Normalize();
        Transform.Orientation = new Matrix3(orientation);
    }

    public override void Execute()
    {
        if (Player.SetCamera(Mission.OwnerClient, Transform))
        {
            Mission.HoldPlayer();
        }
    }
}
