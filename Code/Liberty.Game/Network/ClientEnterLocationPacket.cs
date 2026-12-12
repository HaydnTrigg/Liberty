namespace Liberty.Game.Network;

public class ClientEnterLocationPacket : ValuePacket
{
    public ClientEnterLocationPacket()
    {
        SetType(ClientPacketType.EnterLocation);
    }
}
