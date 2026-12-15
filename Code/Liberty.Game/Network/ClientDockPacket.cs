namespace Liberty.Game.Network;

public class ClientDockPacket : ValuePacket
{
    public ClientDockPacket()
    {
        SetType(PacketType.Dock);
    }
}
