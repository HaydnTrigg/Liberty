namespace Liberty.Game.Network;

public class ClientRequestLocationInfoPacket : InfoRequestPacket
{
    public ClientRequestLocationInfoPacket()
    {
        SetType(PacketType.RequestLocationInfo);
    }
}
