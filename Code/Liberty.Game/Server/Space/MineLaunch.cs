namespace Liberty.Game.Server.Space;

public class MineLaunch
{
    public MineLaunch()
    {
        OwnerId = ObjectId.None;
        LauncherId = SubObjectIds.None;
    }

    public ObjectId OwnerId;
    public ushort LauncherId;
    public required Archetype.Mine Mine;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
