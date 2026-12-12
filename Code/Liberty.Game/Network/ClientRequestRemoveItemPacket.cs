namespace Liberty.Game.Network;

public class ClientRequestRemoveItemPacket : ValuePairPacket
{
    public ClientRequestRemoveItemPacket()
    {
        SetType(ClientPacketType.RequestRemoveItem);
        Second = 0xFFFFFFFF;
    }
}
