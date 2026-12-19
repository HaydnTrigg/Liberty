namespace Liberty.Game.Server;

public class ActivateObjectPacket() : Packet(PacketType.ActivateObject)
{
    public ObjectId Id;
    public bool Active;
    public uint DockPointOrShip;

    protected override void Transfer()
    {
        Transfer(ref Id);
        Transfer(ref Active);
        Transfer(ref DockPointOrShip);
    }
}
