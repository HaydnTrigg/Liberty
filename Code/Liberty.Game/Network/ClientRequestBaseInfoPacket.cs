namespace Liberty.Game.Network;

public class ClientRequestBaseInfoPacket : InfoRequestPacket
{
    public ClientRequestBaseInfoPacket()
    {
        SetType(ClientPacketType.RequestBaseInfo);
    }
}
