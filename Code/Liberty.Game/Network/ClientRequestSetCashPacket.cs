namespace Liberty.Game.Network;

public class ClientRequestSetCashPacket : ValuePacket
{
    public ClientRequestSetCashPacket()
    {
        SetType(ClientPacketType.RequestSetCash);
    }
}
