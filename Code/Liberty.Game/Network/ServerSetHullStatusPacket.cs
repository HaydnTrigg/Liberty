namespace Liberty.Game.Network;

public class ServerSetHullStatusPacket : FloatPacket
{
    public ServerSetHullStatusPacket()
    {
        SetType(ServerPacketType.SetHullStatus);
    }
}
