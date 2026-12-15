namespace Liberty.Game.Server;

public struct GroupPosition
{
    public GroupPosition()
    {
    }

    public Vector Position = new Vector(0.0f, 0.0f, 0.0f);
    public BaseId Base = BaseId.None;
    public SystemId System = SystemId.None;
    public int Reputation = 0;
}
