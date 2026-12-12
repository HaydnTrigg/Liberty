namespace Liberty.Game.Network;

public class ServerSendNeuroNetMessagePacket : ValuePacket
{
    public ServerSendNeuroNetMessagePacket()
    {
        SetType(ServerPacketType.SendNeuroNetMessage);
    }
}
