namespace Liberty.Game.Server.Space;

public class MunitionLaunch
{
    public MunitionLaunch()
    {
        OwnerId = ObjectId.None;
        LauncherId = SubObjectIds.None;
        TargetId = ObjectId.None;
        TargetSubObject = SubObjectIds.None;
    }

    public ObjectId OwnerId;
    public ushort LauncherId;
    public required Archetype.Munition Munition;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
    public ObjectId TargetId;
    public ushort TargetSubObject;
}
