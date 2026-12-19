using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class StaticCameraAction : TriggerAction
{
    public Transform Transform = Transform.Identity;

    public StaticCameraAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Transform.Translation.X = ini.GetFloat(0);
        Transform.Translation.Y = ini.GetFloat(1);
        Transform.Translation.Z = ini.GetFloat(2);

        float z = ini.GetFloat(6);
        float y = ini.GetFloat(5);
        float x = ini.GetFloat(4);
        float w = ini.GetFloat(3);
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
