using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetInitialPlayerPositionAction : TriggerAction
{
    public Transform Transform = Transform.Identity;

    public SetInitialPlayerPositionAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        float z = ini.GetFloat(2);
        float y = ini.GetFloat(1);
        float x = ini.GetFloat(0);
        Transform.Translation = new Vector(x, y, z);
        float orientationZ = ini.GetFloat(6);
        float orientationY = ini.GetFloat(5);
        float orientationX = ini.GetFloat(4);
        float orientationW = ini.GetFloat(3);
        Transform.Orientation = new Matrix3(new Quaternion(orientationW, orientationX, orientationY, orientationZ));
    }

    public override void Execute()
    {
        if (Player.SetInitialPosition(Mission.OwnerClient, Transform.Translation))
        {
            Player.SetInitialOrientation(Mission.OwnerClient, Transform.Orientation);
        }
    }
}
