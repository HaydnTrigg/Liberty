namespace Liberty.Game.Server;

public class UseItemPacket() : Packet(PacketType.UseItem)
{
    public ObjectId Ship;
    public ushort Id;
    public ushort Count;

    protected override void Transfer()
    {
        Transfer(ref Ship);
        Transfer(ref Id);
        Transfer(ref Count);
    }
}
