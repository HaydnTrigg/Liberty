namespace Liberty.Game.Network;

public class ClientRequestRemoveItemPacket : ValuePairPacket
{
    public ClientRequestRemoveItemPacket()
    {
        SetType(PacketType.RequestRemoveItem);
        Second = 0xFFFFFFFF;
    }
}
