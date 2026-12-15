namespace Liberty.Game.Network;

public class ClientEnterBasePacket : ValuePacket
{
    public ClientEnterBasePacket()
    {
        SetType(PacketType.EnterBase);
    }
}
