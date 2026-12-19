namespace Liberty.Game.Common;

public class ProjectileLaunchInfo
{
    public ProjectileLaunchInfo()
    {
        TargetSubObjectId = SubObjectIds.None;
    }

    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
    public SimpleObject? Target;
    public ushort TargetSubObjectId;
}
