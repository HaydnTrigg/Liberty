namespace Liberty.Game.Network;

public class ServerSetCashPacket : ValuePacket
{
    public ServerSetCashPacket()
    {
        SetType(ServerPacketType.SetCash);
    }
}
