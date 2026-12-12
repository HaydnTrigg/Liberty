namespace Liberty.Game.Network;

public class ClientRequestLaunchPacket : ValuePacket
{
    public ClientRequestLaunchPacket()
    {
        SetType(ClientPacketType.RequestLaunch);
    }
}
