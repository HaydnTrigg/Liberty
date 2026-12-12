namespace Liberty.Game.Server.Space;

public class ProjectileLaunch
{
    public uint OwnerId;
    public Archetype.Munition? Munition;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector Velocity;
}
