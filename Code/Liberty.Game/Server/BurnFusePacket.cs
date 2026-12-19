namespace Liberty.Game.Server;

public class BurnFusePacket() : Packet(PacketType.BurnFuse)
{
    public ObjectId Inflictor;
    public ObjectId Object;
    public uint FuseId;
    public ushort SubObject = SubObjectIds.None;
    public float Time;
    public float Lifetime = -1.0f;
    public bool Ignite = true;

    protected override void Transfer()
    {
        Transfer(ref Inflictor);
        Transfer(ref Object);
        Transfer(ref FuseId);
        Transfer(ref SubObject);
        Transfer(ref Time);
        Transfer(ref Lifetime);
        Transfer(ref Ignite);
    }
}
