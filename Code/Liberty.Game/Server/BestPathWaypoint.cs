namespace Liberty.Game.Server;

public struct BestPathWaypoint
{
    public BestPathWaypoint()
    {
    }

    public Vector Position = new Vector(0.0f, 0.0f, 0.0f);
    public ObjectId Object = ObjectId.None;
    public SystemId System = SystemId.None;
}
