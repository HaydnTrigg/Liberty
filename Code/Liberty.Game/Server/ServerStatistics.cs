namespace Liberty.Game.Server;

public class ServerStatistics
{
    public uint PlayerCount;

    public void CopyFrom(ServerStatistics other)
    {
        PlayerCount = other.PlayerCount;
    }

    public void Zero()
    {
        PlayerCount = 0;
    }
}
