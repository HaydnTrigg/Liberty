namespace Liberty.Game.Network;

public class ClientExitLocationPacket : ValuePacket
{
    public ClientExitLocationPacket()
    {
        SetType(ClientPacketType.ExitLocation);
    }
}
