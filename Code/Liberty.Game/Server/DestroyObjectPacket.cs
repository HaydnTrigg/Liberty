namespace Liberty.Game.Server;

public class DestroyObjectPacket
{
    public DestroyObjectPacket()
    {
        Id = 0;
        Type = 0;
    }

    public uint Id;
    public uint Type;
}
