namespace Liberty.Game.Server.Space;

public class ProjectileLaunch
{
    public ObjectId OwnerId;
    public required Archetype.Munition Munition;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
