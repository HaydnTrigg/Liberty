namespace Liberty.Client.Screens;

public class PlayerWaypoint
{
    public Vector Position;
    public uint SystemId;
    public uint ObjectId;
    public int Number;

    public void CopyFrom(PlayerWaypoint other)
    {
        Position = other.Position;
        SystemId = other.SystemId;
        ObjectId = other.ObjectId;
        Number = other.Number;
    }
}
