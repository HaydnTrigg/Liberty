namespace Liberty.Game.Common;

public class ProjectileLaunchInfo
{
    public ProjectileLaunchInfo()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
        Target = null;
        TargetSubObjectId = SubObjectIds.None;
    }

    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
    public SimpleObject? Target;
    public ushort TargetSubObjectId;
}
