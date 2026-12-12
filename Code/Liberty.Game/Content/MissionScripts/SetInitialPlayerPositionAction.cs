using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class SetInitialPlayerPositionAction : TriggerAction
{
    public Transform Transform = Transform.Identity;

    public SetInitialPlayerPositionAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        float z = ini.GetValueFloat(2);
        float y = ini.GetValueFloat(1);
        float x = ini.GetValueFloat(0);
        Transform.Translation = new Vector(x, y, z);
        float orientationZ = ini.GetValueFloat(6);
        float orientationY = ini.GetValueFloat(5);
        float orientationX = ini.GetValueFloat(4);
        float orientationW = ini.GetValueFloat(3);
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
