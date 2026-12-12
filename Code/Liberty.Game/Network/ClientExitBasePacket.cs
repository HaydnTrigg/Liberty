namespace Liberty.Game.Network;

public class ClientExitBasePacket : ValuePacket
{
    public ClientExitBasePacket()
    {
        SetType(ClientPacketType.ExitBase);
    }
}
