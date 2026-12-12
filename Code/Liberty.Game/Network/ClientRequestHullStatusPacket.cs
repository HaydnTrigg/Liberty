namespace Liberty.Game.Network;

public class ClientRequestHullStatusPacket : FloatPacket
{
    public ClientRequestHullStatusPacket()
    {
        SetType(ClientPacketType.RequestHullStatus);
    }
}
