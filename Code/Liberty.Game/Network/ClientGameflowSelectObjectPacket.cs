namespace Liberty.Game.Network;

public class ClientGameflowSelectObjectPacket : ValuePacket
{
    public ClientGameflowSelectObjectPacket()
    {
        SetType(PacketType.GameflowSelectObject);
    }
}
