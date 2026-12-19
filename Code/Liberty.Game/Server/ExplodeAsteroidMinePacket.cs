namespace Liberty.Game.Server;

public class ExplodeAsteroidMinePacket() : Packet(PacketType.ExplodeAsteroidMine)
{
    public ObjectId AsteroidId;
    public Vector Position;

    protected override void Transfer()
    {
        Transfer(ref AsteroidId);
        Transfer(ref Position);
    }
}
