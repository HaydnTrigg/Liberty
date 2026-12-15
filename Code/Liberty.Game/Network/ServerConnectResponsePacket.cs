namespace Liberty.Game.Network;

public class ServerConnectResponsePacket : ValuePacket
{
    public ServerConnectResponsePacket()
    {
        SetType(PacketType.ConnectResponse);
    }
}
