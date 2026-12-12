namespace Liberty.Game.Network;

public class ServerSetRemoveItemPacket : ValueTripletPacket
{
    public ServerSetRemoveItemPacket()
    {
        SetType(ServerPacketType.SetRemoveItem);
        Second = 0xFFFFFFFF;
        Third = 0xFFFFFFFF;
    }
}
