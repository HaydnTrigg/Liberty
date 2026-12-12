namespace Liberty.Game.Network;

public class ClientEnterBasePacket : ValuePacket
{
    public ClientEnterBasePacket()
    {
        SetType(ClientPacketType.EnterBase);
    }
}
