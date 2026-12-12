namespace Liberty.Game.Server.Space;

public class CounterMeasureLaunch
{
    public CounterMeasureLaunch()
    {
        OwnerId = 0;
        LauncherId = SubObjectIds.None;
        CounterMeasure = null;
    }

    public uint OwnerId;
    public ushort LauncherId;
    public Archetype.CounterMeasure? CounterMeasure;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
