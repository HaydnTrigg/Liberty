namespace Liberty.Game.Server;

public struct GroupPosition
{
    public GroupPosition()
    {
    }

    public Vector Position = new Vector(0.0f, 0.0f, 0.0f);
    public uint Base = 0;
    public uint System = 0;
    public int Reputation = 0;
}
