namespace Liberty.Game.Network;

public class ClientExitBasePacket : ValuePacket
{
    public ClientExitBasePacket()
    {
        SetType(PacketType.ExitBase);
    }
}
