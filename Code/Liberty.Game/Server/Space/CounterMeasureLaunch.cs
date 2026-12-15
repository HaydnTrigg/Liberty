namespace Liberty.Game.Server.Space;

public class CounterMeasureLaunch
{
    public CounterMeasureLaunch()
    {
        OwnerId = ObjectId.None;
        LauncherId = SubObjectIds.None;
    }

    public ObjectId OwnerId;
    public ushort LauncherId;
    public required Archetype.CounterMeasure CounterMeasure;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
