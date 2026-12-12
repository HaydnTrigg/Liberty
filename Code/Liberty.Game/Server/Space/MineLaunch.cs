namespace Liberty.Game.Server.Space;

public class MineLaunch
{
    public MineLaunch()
    {
        OwnerId = 0;
        LauncherId = SubObjectIds.None;
        Mine = null;
    }

    public uint OwnerId;
    public ushort LauncherId;
    public Archetype.Mine? Mine;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
