namespace Liberty.Client.Screens;

public class PlayerWaypoint
{
    public Vector Position;
    public SystemId SystemId;
    public ObjectId ObjectId;
    public int Number;

    public void CopyFrom(PlayerWaypoint other)
    {
        Position = other.Position;
        SystemId = other.SystemId;
        ObjectId = other.ObjectId;
        Number = other.Number;
    }
}
