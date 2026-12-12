namespace Liberty.Game.Network;

public class ClientRequestLocationInfoPacket : InfoRequestPacket
{
    public ClientRequestLocationInfoPacket()
    {
        SetType(ClientPacketType.RequestLocationInfo);
    }
}
