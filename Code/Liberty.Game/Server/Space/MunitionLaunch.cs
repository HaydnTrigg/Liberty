namespace Liberty.Game.Server.Space;

public class MunitionLaunch
{
    public MunitionLaunch()
    {
        OwnerId = 0;
        LauncherId = SubObjectIds.None;
        Munition = null;
        TargetId = 0;
        TargetSubObject = SubObjectIds.None;
    }

    public uint OwnerId;
    public ushort LauncherId;
    public Archetype.Munition? Munition;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
    public uint TargetId;
    public ushort TargetSubObject;
}
