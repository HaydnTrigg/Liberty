namespace Liberty.Game.Server;

public class ItemTractoredPacket() : Packet(PacketType.ItemTractored)
{
    public ObjectId Loot;
    public ObjectId Ship;
    public ushort Tractor;
    public ushort Count;

    protected override void Transfer()
    {
        Transfer(ref Loot);
        Transfer(ref Ship);
        Transfer(ref Tractor);
        Transfer(ref Count);
    }
}
