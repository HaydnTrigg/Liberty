namespace Liberty.Game.Network;

public class ClientRequestChangeCashPacket : ValuePacket
{
    public ClientRequestChangeCashPacket()
    {
        SetType(PacketType.RequestChangeCash);
    }
}
