namespace Liberty.Game.Server;

public class LandPacket() : Packet(PacketType.Land)
{
    public ObjectId Ship;
    public ObjectId DockObject;
    public BaseId Base;

    protected override void Transfer()
    {
        Transfer(ref Ship);
        Transfer(ref DockObject);
        Transfer(ref Base);
    }
}
