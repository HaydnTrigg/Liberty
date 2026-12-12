namespace Liberty.Game.Network;

public class ClientRequestCreateShipPacket : Packet
{
    public ClientRequestCreateShipPacket()
    {
        SetType(ClientPacketType.RequestCreateShip);
    }
}
