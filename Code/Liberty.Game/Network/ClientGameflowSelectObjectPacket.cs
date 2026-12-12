namespace Liberty.Game.Network;

public class ClientGameflowSelectObjectPacket : ValuePacket
{
    public ClientGameflowSelectObjectPacket()
    {
        SetType(ClientPacketType.GameflowSelectObject);
    }
}
